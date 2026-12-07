using System.Globalization;
using ec.edu.monster.controlador;
using ec.edu.monster.modelo;
using ec.edu.monster.servicio;
using Microsoft.Maui.Controls.Shapes;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace ec.edu.monster.vista;

/// <summary>
/// Pagar con QR (mashup): la cámara lee el QR del comercio (o se escribe el código), el API identifica al comercio,
/// se piden cuenta, clave de la cuenta e importe y, tras confirmar, el servidor debita al cliente y acredita al comercio.
/// </summary>
public class PagoQrPage : ContentPage
{
    private static readonly Color Naranja = Color.FromArgb("#D97706");

    private readonly ControladorEureka _controlador = ControladorEureka.Instancia;
    private readonly CameraBarcodeReaderView _lector;
    private readonly Border _marcoCamara;
    private readonly Entry _txtCodigo, _txtCuenta, _txtClave, _txtImporte;
    private readonly VerticalStackLayout _pasoEscaneo, _pasoPago;
    private readonly Label _lblComercio, _lblRuc, _lblError, _lblImporte, _lblCobro;
    private readonly ActivityIndicator _cargando;

    private string? _codigo;
    private string _claveIdempotencia = Guid.NewGuid().ToString("N");
    private bool _leyendo;

    public PagoQrPage()
    {
        Title = "Pagar con QR";
        SetDynamicResource(BackgroundColorProperty, "Fondo");

        _lector = new CameraBarcodeReaderView
        {
            Options = new BarcodeReaderOptions { Formats = BarcodeFormat.QrCode, AutoRotate = true, Multiple = false },
            HeightRequest = 300,
            IsDetecting = false
        };
        _lector.BarcodesDetected += OnCodigoLeido;
        _marcoCamara = new Border { StrokeThickness = 3, Stroke = Naranja, StrokeShape = new RoundRectangle { CornerRadius = 14 }, Content = _lector, IsVisible = false };

        _txtCodigo = Campo("EUREKABANK|PAY|…", Keyboard.Text);
        _txtCuenta = Campo("Ej.: 00100001", Keyboard.Numeric, 8);
        _txtClave = Campo("••••••", Keyboard.Numeric, 6);
        _txtClave.IsPassword = true;
        _txtImporte = Campo("Ej.: 45.50", Keyboard.Numeric);
        _lblComercio = new Label { FontSize = 18, FontAttributes = FontAttributes.Bold };
        _lblComercio.SetDynamicResource(Label.TextColorProperty, "Texto");
        _lblRuc = new Label { FontSize = 12 };
        _lblRuc.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        _lblImporte = Etiqueta("Importe en dólares");
        _lblCobro = new Label { FontSize = 12, TextColor = Naranja, IsVisible = false };
        _lblError = new Label { TextColor = Color.FromArgb("#C0392B"), IsVisible = false };
        _cargando = new ActivityIndicator { Color = Naranja, IsVisible = false };

        var btnCamara = Boton("📷 ESCANEAR CON LA CÁMARA", Naranja, OnCamaraClicked);
        var btnIdentificar = Boton("IDENTIFICAR COMERCIO", Color.FromArgb("#0B4F8A"), async (s, e) => await IdentificarAsync(_txtCodigo.Text));
        var btnPagar = Boton("PAGAR", Naranja, OnPagarClicked);
        var btnOtro = Boton("← Escanear otro código", Colors.Gray, (s, e) => MostrarEscaneo());
        var btnHistorial = Boton("🧾 Historial de pagos", Color.FromArgb("#0B4F8A"), async (s, e) => await Navigation.PushAsync(new PagosPage()));

        _pasoEscaneo = new VerticalStackLayout
        {
            Spacing = 10,
            Children = { Titulo("1. Escanear el código del comercio"), _marcoCamara, btnCamara, Etiqueta("O escriba el código del QR"), _txtCodigo, btnIdentificar }
        };
        _pasoPago = new VerticalStackLayout
        {
            Spacing = 10,
            IsVisible = false,
            Children =
            {
                Titulo("2. Datos del pago"),
                new Border
                {
                    Stroke = Naranja, StrokeDashArray = new DoubleCollection { 4, 3 }, StrokeThickness = 2, StrokeShape = new RoundRectangle { CornerRadius = 12 }, Padding = 12,
                    Content = new HorizontalStackLayout { Spacing = 12, Children = { new Label { Text = "🏪", FontSize = 32 }, new VerticalStackLayout { Children = { _lblComercio, _lblRuc } } } }
                },
                Etiqueta("Cuenta de origen"), _txtCuenta,
                Etiqueta("Clave de la cuenta (6 dígitos)"), _txtClave,
                _lblImporte, _txtImporte, _lblCobro,
                btnPagar, btnOtro
            }
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    Tarjeta(new VerticalStackLayout { Spacing = 10, Children = { _pasoEscaneo, _pasoPago, _cargando, _lblError } }),
                    btnHistorial,
                    Tarjeta(new Label
                    {
                        FontSize = 12,
                        Text = "El QR solo tiene EUREKABANK|PAY| (fijo del comercio) o EUREKABANK|COBRO| (importe fijo, vence en 10 min) y un identificador: ni cuenta, ni saldo, ni claves. El servidor identifica al comercio, "
                             + "valida la clave de la cuenta y el saldo, y en una sola transacción debita al cliente (Pago QR) y acredita al comercio (Cobro QR)."
                    })
                }
            }
        };
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _lector.IsDetecting = false; // apaga la cámara al salir
    }

    // ---------- Paso 1: leer el QR ----------

    private async void OnCamaraClicked(object? sender, EventArgs e)
    {
        PermissionStatus estado = await Permissions.RequestAsync<Permissions.Camera>();
        if (estado != PermissionStatus.Granted)
        {
            MostrarError("Sin permiso de cámara: escriba el código del QR.");
            return;
        }
        _lblError.IsVisible = false;
        _marcoCamara.IsVisible = true;
        _leyendo = true;
        _lector.IsDetecting = true;
    }

    private void OnCodigoLeido(object? sender, BarcodeDetectionEventArgs e)
    {
        string? texto = e.Results.FirstOrDefault()?.Value;
        if (!_leyendo || string.IsNullOrWhiteSpace(texto)) return;
        _leyendo = false; // la cámara entrega el mismo código varias veces por segundo
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            _lector.IsDetecting = false;
            _marcoCamara.IsVisible = false;
            try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); } catch { }
            await IdentificarAsync(texto);
        });
    }

    private async Task IdentificarAsync(string? codigo)
    {
        Ocupado(true);
        try
        {
            Comercio comercio = await _controlador.IdentificarComercioAsync((codigo ?? "").Trim());
            _codigo = codigo!.Trim();
            _claveIdempotencia = Guid.NewGuid().ToString("N");
            _lblComercio.Text = comercio.Nombre;
            _lblRuc.Text = $"RUC {comercio.Ruc} · {comercio.Direccion}";
            // Cobro QR: el importe lo fija el comercio (el servidor usa el suyo); el cliente no lo puede cambiar.
            bool esCobro = comercio.ImporteCobro != null;
            _txtImporte.IsReadOnly = esCobro;
            _txtImporte.Text = esCobro ? comercio.ImporteCobro!.Value.ToString("0.00", CultureInfo.InvariantCulture) : "";
            _lblImporte.Text = esCobro ? "Importe del cobro (fijo)" : "Importe en dólares";
            _lblCobro.Text = esCobro ? $"Cobro QR: vence a las {comercio.VenceCobro:HH:mm:ss} y se paga una sola vez." : "";
            _lblCobro.IsVisible = esCobro;
            _pasoEscaneo.IsVisible = false;
            _pasoPago.IsVisible = true;
            _txtCuenta.Focus();
        }
        catch (ErrorServicioException ex)
        {
            MostrarError(ex.Message);
        }
        finally
        {
            Ocupado(false);
        }
    }

    // ---------- Paso 2: pagar ----------

    private async void OnPagarClicked(object? sender, EventArgs e)
    {
        string texto = (_txtImporte.Text ?? "").Trim().Replace(',', '.');
        if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal importe))
        {
            MostrarError("Escriba el importe con números (ejemplo: 45.50).");
            return;
        }
        string cuenta = (_txtCuenta.Text ?? "").Trim();
        if (!await DisplayAlert("Confirmar pago", $"¿Pagar $ {Formato.Dinero(importe)} a {_lblComercio.Text} desde la cuenta {cuenta}?", "Pagar", "Cancelar"))
        {
            return;
        }
        Ocupado(true);
        try
        {
            Pago pago = await _controlador.PagarQrAsync(_codigo!, cuenta, (_txtClave.Text ?? "").Trim(), importe, _claveIdempotencia);
            _controlador.AnotarOperacion($"{DateTime.Now:HH:mm:ss} · Pago QR · {cuenta} → {pago.Comercio} · {Formato.Dinero(importe)}");
            _txtClave.Text = _txtImporte.Text = "";
            _claveIdempotencia = Guid.NewGuid().ToString("N"); // el próximo pago es otro intento
            await Navigation.PushModalAsync(new ComprobantePage(pago));
            MostrarEscaneo();
        }
        catch (ErrorServicioException ex)
        {
            // Se conserva la clave de idempotencia: si el pago sí llegó al servidor, reintentar no cobra dos veces.
            MostrarError(ex.Message);
        }
        finally
        {
            Ocupado(false);
        }
    }

    private void MostrarEscaneo()
    {
        _pasoPago.IsVisible = false;
        _pasoEscaneo.IsVisible = true;
        _lblError.IsVisible = false;
        _txtCodigo.Text = "";
    }

    // ---------- Apoyo ----------

    private void MostrarError(string mensaje)
    {
        _lblError.Text = "✖ " + mensaje;
        _lblError.IsVisible = true;
    }

    private void Ocupado(bool ocupado)
    {
        _cargando.IsRunning = _cargando.IsVisible = ocupado;
        if (ocupado) _lblError.IsVisible = false;
    }

    private static Entry Campo(string ejemplo, Keyboard teclado, int maximo = 120)
    {
        var e = new Entry { Placeholder = ejemplo, Keyboard = teclado, MaxLength = maximo };
        e.SetDynamicResource(Entry.TextColorProperty, "Texto");
        return e;
    }

    private static Label Etiqueta(string texto)
    {
        var l = new Label { Text = texto, FontAttributes = FontAttributes.Bold };
        l.SetDynamicResource(Label.TextColorProperty, "Texto");
        return l;
    }

    private static Label Titulo(string texto) => new() { Text = texto, FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Naranja };

    private static Button Boton(string texto, Color color, EventHandler accion)
    {
        var b = new Button { Text = texto, BackgroundColor = color, TextColor = Colors.White, FontAttributes = FontAttributes.Bold, HeightRequest = 48, CornerRadius = 10 };
        b.Clicked += accion;
        return b;
    }

    private static Border Tarjeta(View contenido)
    {
        var b = new Border { Padding = 16, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 14 }, Content = contenido };
        b.SetDynamicResource(BackgroundColorProperty, "Tarjeta");
        return b;
    }
}
