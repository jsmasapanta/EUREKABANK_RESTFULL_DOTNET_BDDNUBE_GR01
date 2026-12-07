using System.Globalization;
using ec.edu.monster.controlador;
using ec.edu.monster.modelo;
using ec.edu.monster.servicio;
using Microsoft.Maui.Controls.Shapes;

namespace ec.edu.monster.vista;

/// <summary>
/// Divisas (mashup): convierte una cantidad en dólares a otra moneda con la tasa de Frankfurter (vía el API REST).
/// Es informativo: EurekaBank no hace operaciones cambiarias.
/// </summary>
public class DivisasPage : ContentPage
{
    private static readonly Color Morado = Color.FromArgb("#7C3AED");

    private readonly ControladorEureka _controlador = ControladorEureka.Instancia;
    private readonly Entry _txtCantidad;
    private readonly Picker _pickMoneda;
    private readonly Label _lblResultado, _lblDetalle, _lblError;
    private readonly ActivityIndicator _cargando;

    public DivisasPage()
    {
        Title = "Divisas";
        SetDynamicResource(BackgroundColorProperty, "Fondo");

        _txtCantidad = new Entry { Placeholder = "Ej.: 100", Keyboard = Keyboard.Numeric, MaxLength = 15 };
        _txtCantidad.SetDynamicResource(Entry.TextColorProperty, "Texto");
        _pickMoneda = new Picker { Title = "Moneda de destino" };
        _pickMoneda.SetDynamicResource(Picker.TextColorProperty, "Texto");
        _lblResultado = new Label { FontSize = 30, FontAttributes = FontAttributes.Bold, TextColor = Morado, Text = "—" };
        _lblDetalle = new Label { FontSize = 13 };
        _lblDetalle.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        _lblError = new Label { TextColor = Color.FromArgb("#C0392B"), IsVisible = false };
        _cargando = new ActivityIndicator { Color = Morado, IsVisible = false };

        var btnConvertir = new Button { Text = "CONVERTIR", BackgroundColor = Morado, TextColor = Colors.White, FontAttributes = FontAttributes.Bold, HeightRequest = 48, CornerRadius = 10 };
        btnConvertir.Clicked += OnConvertirClicked;

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    Tarjeta(new VerticalStackLayout
                    {
                        Spacing = 10,
                        Children = { Etiqueta("Cantidad (USD)"), _txtCantidad, Etiqueta("Moneda de destino"), _pickMoneda, btnConvertir, _cargando, _lblError, _lblResultado, _lblDetalle }
                    }),
                    Tarjeta(new Label
                    {
                        FontSize = 12,
                        Text = "La conversión es informativa: las cuentas de EurekaBank están en dólares. La tasa es de referencia "
                             + "(API Frankfurter) y el servidor la guarda 30 minutos."
                    })
                }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_pickMoneda.ItemsSource != null) return;
        try
        {
            var monedas = (await _controlador.MonedasAsync()).ToList();
            _pickMoneda.ItemsSource = monedas;
            _pickMoneda.SelectedIndex = Math.Max(0, monedas.IndexOf("EUR"));
        }
        catch (ErrorServicioException ex)
        {
            MostrarError(ex.Message);
        }
    }

    private async void OnConvertirClicked(object? sender, EventArgs e)
    {
        decimal? cantidad = Formato.LeerImporte(_txtCantidad.Text);
        if (cantidad == null)
        {
            MostrarError("Escriba la cantidad con números (ejemplo: 100 o 75.50).");
            return;
        }
        if (_pickMoneda.SelectedItem is not string moneda)
        {
            MostrarError("Elija la moneda de destino.");
            return;
        }
        _cargando.IsRunning = _cargando.IsVisible = true;
        _lblError.IsVisible = false;
        try
        {
            ConversionMonto r = await _controlador.ConvertirMontoAsync(cantidad.Value, moneda);
            _lblResultado.Text = $"{Formato.Dinero(r.Resultado)} {r.Destino}";
            _lblDetalle.Text = $"$ {Formato.Dinero(r.Cantidad)} USD · 1 USD = {r.Tasa.ToString("0.#####", CultureInfo.InvariantCulture)} {r.Destino} · tasa del {r.FechaTasa}\n{r.Fuente}";
            _controlador.AnotarOperacion($"{DateTime.Now:HH:mm:ss} · Divisas · {Formato.Dinero(r.Cantidad)} USD = {Formato.Dinero(r.Resultado)} {r.Destino}");
        }
        catch (ErrorServicioException ex)
        {
            MostrarError(ex.Message);
        }
        finally
        {
            _cargando.IsRunning = _cargando.IsVisible = false;
        }
    }

    private void MostrarError(string mensaje)
    {
        _lblError.Text = "✖ " + mensaje;
        _lblError.IsVisible = true;
    }

    private static Label Etiqueta(string texto)
    {
        var l = new Label { Text = texto, FontAttributes = FontAttributes.Bold };
        l.SetDynamicResource(Label.TextColorProperty, "Texto");
        return l;
    }

    private static Border Tarjeta(View contenido)
    {
        var b = new Border { Padding = 16, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 14 }, Content = contenido };
        b.SetDynamicResource(BackgroundColorProperty, "Tarjeta");
        return b;
    }
}
