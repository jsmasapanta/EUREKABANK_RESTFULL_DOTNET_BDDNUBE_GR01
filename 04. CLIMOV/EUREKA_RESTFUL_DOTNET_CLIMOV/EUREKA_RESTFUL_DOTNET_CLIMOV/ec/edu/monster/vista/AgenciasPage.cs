using System.Globalization;
using System.Text.Json;
using ec.edu.monster.controlador;
using ec.edu.monster.modelo;
using ec.edu.monster.servicio;

namespace ec.edu.monster.vista;

/// <summary>
/// Agencias y rutas (mashup): las agencias vienen del API REST (SQL Server en AWS), el mapa es Leaflet + OpenStreetMap
/// dentro de un WebView (Resources/Raw/mapa.html) y las rutas alternativas las calcula OSRM. La ubicación la da
/// el GPS de la tablet (Geolocation de .NET MAUI) y se pasa al mapa con ponerOrigen(lat, lng).
/// </summary>
public class AgenciasPage : ContentPage
{
    private static readonly Color Verde = Color.FromArgb("#0F766E");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ControladorEureka _controlador = ControladorEureka.Instancia;
    private readonly WebView _mapa = new() { VerticalOptions = LayoutOptions.Fill };
    private readonly Label _lblEstado = new() { FontSize = 12, HorizontalTextAlignment = TextAlignment.Center };
    private bool _cargado;

    public AgenciasPage()
    {
        Title = "Agencias y rutas";
        SetDynamicResource(BackgroundColorProperty, "Fondo");
        _lblEstado.SetDynamicResource(Label.TextColorProperty, "TextoSuave");

        var btnUbicacion = new Button { Text = "📍 Mi ubicación", BackgroundColor = Verde, TextColor = Colors.White, FontAttributes = FontAttributes.Bold, CornerRadius = 10, HeightRequest = 44 };
        btnUbicacion.Clicked += OnUbicacionClicked;
        var btnCercana = new Button { Text = "🏦 Más conveniente", BackgroundColor = Color.FromArgb("#0B4F8A"), TextColor = Colors.White, FontAttributes = FontAttributes.Bold, CornerRadius = 10, HeightRequest = 44 };
        btnCercana.Clicked += async (s, e) => await _mapa.EvaluateJavaScriptAsync("agenciaCercana()");

        var barra = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 8, Padding = new Thickness(12, 10, 12, 4) };
        barra.Add(btnUbicacion, 0, 0);
        barra.Add(btnCercana, 1, 0);

        var raiz = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        raiz.Add(barra, 0, 0);
        raiz.Add(_lblEstado, 0, 1);
        raiz.Add(_mapa, 0, 2);
        Content = raiz;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_cargado) return;
        _cargado = true;
        _lblEstado.Text = "Cargando agencias…";
        try
        {
            Agencia[] agencias = await _controlador.ListarAgenciasAsync();
            using Stream archivo = await FileSystem.OpenAppPackageFileAsync("mapa.html");
            using var lector = new StreamReader(archivo);
            string html = (await lector.ReadToEndAsync())
                .Replace("/*AGENCIAS*/[]", JsonSerializer.Serialize(agencias, Json).Replace("</", "<\\/"));
            // BaseUrl https: así el mapa puede cargar Leaflet, las teselas de OpenStreetMap y llamar a OSRM.
            _mapa.Source = new HtmlWebViewSource { Html = html, BaseUrl = "https://eurekabank.app/" };
            _lblEstado.Text = $"{agencias.Length} agencias · toque una en el mapa o en la lista";
        }
        catch (ErrorServicioException ex)
        {
            _lblEstado.Text = "✖ " + ex.Message;
        }
    }

    /// <summary>Ubicación real con el GPS de la tablet; se la pasa al mapa para calcular las rutas.</summary>
    private async void OnUbicacionClicked(object? sender, EventArgs e)
    {
        try
        {
            if (await Permissions.RequestAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
            {
                _lblEstado.Text = "Sin permiso de ubicación: toque el mapa para marcar desde dónde sale.";
                return;
            }
            _lblEstado.Text = "Buscando su ubicación con el GPS…";
            Location? lugar = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.High, TimeSpan.FromSeconds(15)))
                              ?? await Geolocation.Default.GetLastKnownLocationAsync();
            if (lugar == null)
            {
                _lblEstado.Text = "No se obtuvo la ubicación: active el GPS o toque el mapa.";
                return;
            }
            string precision = lugar.Accuracy is double a ? $" (±{Math.Round(a)} m)" : "";
            string lat = lugar.Latitude.ToString(CultureInfo.InvariantCulture), lng = lugar.Longitude.ToString(CultureInfo.InvariantCulture);
            await _mapa.EvaluateJavaScriptAsync($"ponerOrigen({lat}, {lng}, 'Ubicación del GPS de la tablet{precision}.')");
            _lblEstado.Text = "Ubicación del GPS lista: elija una agencia para ver las rutas.";
        }
        catch (Exception ex) when (ex is FeatureNotEnabledException || ex is FeatureNotSupportedException || ex is PermissionException)
        {
            _lblEstado.Text = "El GPS está apagado o no disponible: toque el mapa para marcar su ubicación.";
        }
    }
}
