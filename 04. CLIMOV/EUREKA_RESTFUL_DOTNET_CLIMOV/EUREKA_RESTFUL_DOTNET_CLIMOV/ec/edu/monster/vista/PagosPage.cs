using ec.edu.monster.controlador;
using ec.edu.monster.modelo;
using ec.edu.monster.servicio;
using Microsoft.Maui.Controls.Shapes;

namespace ec.edu.monster.vista;

/// <summary>Historial de pagos QR de una cuenta (mashup).</summary>
public class PagosPage : ContentPage
{
    private readonly ControladorEureka _controlador = ControladorEureka.Instancia;
    private readonly Entry _txtCuenta;
    private readonly VerticalStackLayout _lista = new() { Spacing = 8 };
    private readonly Label _lblError = new() { TextColor = Color.FromArgb("#C0392B"), IsVisible = false };

    public PagosPage()
    {
        Title = "Historial de pagos QR";
        SetDynamicResource(BackgroundColorProperty, "Fondo");
        _txtCuenta = new Entry { Placeholder = "Ej.: 00100001", Keyboard = Keyboard.Numeric, MaxLength = 8, ReturnType = ReturnType.Search };
        _txtCuenta.SetDynamicResource(Entry.TextColorProperty, "Texto");
        _txtCuenta.Completed += async (s, e) => await ConsultarAsync();
        var boton = new Button { Text = "CONSULTAR", BackgroundColor = Color.FromArgb("#D97706"), TextColor = Colors.White, FontAttributes = FontAttributes.Bold, HeightRequest = 48, CornerRadius = 10 };
        boton.Clicked += async (s, e) => await ConsultarAsync();

        var caja = new Border { Padding = 16, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Content = new VerticalStackLayout { Spacing = 8, Children = { _txtCuenta, boton, _lblError } } };
        caja.SetDynamicResource(BackgroundColorProperty, "Tarjeta");
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 16, Spacing = 12, Children = { caja, _lista } } };
    }

    private async Task ConsultarAsync()
    {
        _txtCuenta.Unfocus();
        _lblError.IsVisible = false;
        _lista.Children.Clear();
        try
        {
            Pago[] pagos = await _controlador.TraerPagosAsync((_txtCuenta.Text ?? "").Trim());
            foreach (Pago p in pagos)
            {
                var fila = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
                var izquierda = new VerticalStackLayout { Spacing = 2 };
                izquierda.Add(new Label { Text = p.Comercio, FontAttributes = FontAttributes.Bold, TextColor = Tema.Recurso("Texto") });
                izquierda.Add(new Label { Text = $"{p.Fecha:dd/MM/yyyy HH:mm} · {p.Referencia} · mov. {p.Movimiento}", FontSize = 12, TextColor = Tema.Recurso("TextoSuave") });
                fila.Add(izquierda, 0, 0);
                fila.Add(new Label { Text = "−" + Formato.Dinero(p.Importe), FontSize = 16, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#C0392B"), VerticalOptions = LayoutOptions.Center }, 1, 0);
                _lista.Add(new Border { Content = fila, Padding = new Thickness(14, 10), BackgroundColor = Tema.Recurso("Tarjeta"), StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 } });
            }
            if (pagos.Length == 0)
            {
                _lista.Add(new Label { Text = "La cuenta no tiene pagos QR.", TextColor = Tema.Recurso("TextoSuave") });
            }
        }
        catch (ErrorServicioException ex)
        {
            _lblError.Text = ex.Message;
            _lblError.IsVisible = true;
        }
    }
}
