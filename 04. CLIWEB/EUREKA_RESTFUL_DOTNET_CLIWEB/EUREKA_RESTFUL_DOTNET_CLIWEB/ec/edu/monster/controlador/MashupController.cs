using System.Globalization;
using ec.edu.monster.modelo;
using ec.edu.monster.servicio;
using Microsoft.AspNetCore.Mvc;

namespace ec.edu.monster.controlador;

/// <summary>
/// Mashup del cliente web: pago con código QR a comercios (escaneo con html5-qrcode), historial de pagos
/// y mapa de agencias (Leaflet + OpenStreetMap + rutas OSRM, que se calculan en el navegador).
/// Las reglas (QR válido, clave de la cuenta, saldo) las valida el API REST; aquí solo se pasan los datos.
/// </summary>
[RequiereSesion]
public class MashupController : Controller
{
    private readonly ClienteEureka _cliente;

    public MashupController(ClienteEureka cliente)
    {
        _cliente = cliente;
    }

    // ---------- Pago QR ----------

    /// <summary>
    /// GET /Mashup/PagoQr: escáner. Con ?codigo= (lo leído del QR) identifica al comercio y muestra el formulario del pago.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> PagoQr(string? codigo)
    {
        PrepararVista("PagoQr");
        var modelo = new PagoQrViewModel { Codigo = codigo?.Trim() };
        if (!string.IsNullOrEmpty(modelo.Codigo))
        {
            try
            {
                modelo.Comercio = await _cliente.IdentificarComercioAsync(Token, modelo.Codigo);
                modelo.ClaveIdempotencia = Guid.NewGuid().ToString("N");
                AnotarActividad();
            }
            catch (ErrorServicioException ex)
            {
                modelo.Error = ex.Message;
            }
        }
        return View(modelo);
    }

    /// <summary>POST /Mashup/Pagar: autoriza el pago con la clave de la cuenta y muestra el comprobante.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pagar(PagoQrViewModel entrada)
    {
        PrepararVista("PagoQr");
        var modelo = new PagoQrViewModel
        {
            Codigo = entrada.Codigo?.Trim(),
            Cuenta = entrada.Cuenta?.Trim(),
            Importe = entrada.Importe,
            // Se conserva: si la respuesta no llegó (red lenta), reenviar no vuelve a cobrar.
            ClaveIdempotencia = string.IsNullOrWhiteSpace(entrada.ClaveIdempotencia) ? Guid.NewGuid().ToString("N") : entrada.ClaveIdempotencia
        };
        try
        {
            modelo.Comercio = await _cliente.IdentificarComercioAsync(Token, modelo.Codigo ?? "");
            if (!decimal.TryParse((modelo.Importe ?? "").Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal importe))
            {
                modelo.Error = "Escriba el importe con números (ejemplo: 45.50).";
                return View("PagoQr", modelo);
            }
            modelo.Comprobante = await _cliente.PagarQrAsync(Token, new SolicitudPagoQr
            {
                CodigoQr = modelo.Codigo ?? "",
                Cuenta = modelo.Cuenta ?? "",
                ClaveCuenta = entrada.ClaveCuenta?.Trim() ?? "",
                Importe = importe,
                CodEmpleado = HttpContext.Session.GetString(RequiereSesionAttribute.ClaveEmpleado) ?? "",
                ClaveIdempotencia = modelo.ClaveIdempotencia
            });
            AnotarActividad();
            modelo.Importe = null;
            modelo.ClaveIdempotencia = Guid.NewGuid().ToString("N"); // el siguiente pago es otro intento
        }
        catch (ErrorServicioException ex)
        {
            modelo.Error = ex.Message;
        }
        return View("PagoQr", modelo);
    }

    /// <summary>GET /Mashup/Pagos?cuenta=00100001: historial de pagos QR.</summary>
    [HttpGet]
    public async Task<IActionResult> Pagos(string? cuenta)
    {
        PrepararVista("PagoQr");
        var modelo = new PagosViewModel { Cuenta = cuenta?.Trim() };
        if (!string.IsNullOrEmpty(modelo.Cuenta))
        {
            try
            {
                modelo.Pagos = await _cliente.TraerPagosAsync(Token, modelo.Cuenta);
                AnotarActividad();
            }
            catch (ErrorServicioException ex)
            {
                modelo.Error = ex.Message;
            }
        }
        return View(modelo);
    }

    // ---------- Cobro QR (el comercio genera el QR con importe fijo) ----------

    /// <summary>GET /Mashup/Cobrar: elegir el comercio y el importe del cobro.</summary>
    [HttpGet]
    public async Task<IActionResult> Cobrar()
    {
        PrepararVista("Cobrar");
        var modelo = new CobroQrViewModel();
        await CargarComerciosAsync(modelo);
        return View(modelo);
    }

    /// <summary>POST /Mashup/Cobrar: genera el cobro (PENDIENTE, vence en 10 minutos) y muestra su QR.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cobrar(CobroQrViewModel entrada)
    {
        PrepararVista("Cobrar");
        var modelo = new CobroQrViewModel { Comercio = entrada.Comercio, Importe = entrada.Importe };
        await CargarComerciosAsync(modelo);
        if (!decimal.TryParse((modelo.Importe ?? "").Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal importe))
        {
            modelo.Error = "Escriba el importe con números (ejemplo: 25.00).";
            return View(modelo);
        }
        try
        {
            modelo.Cobro = await _cliente.GenerarCobroQrAsync(Token, modelo.Comercio ?? "", importe,
                HttpContext.Session.GetString(RequiereSesionAttribute.ClaveEmpleado) ?? "");
            AnotarActividad();
        }
        catch (ErrorServicioException ex)
        {
            modelo.Error = ex.Message;
        }
        return View(modelo);
    }

    /// <summary>GET /Mashup/EstadoCobro?token=: la pantalla del comercio pregunta cada pocos segundos si ya le pagaron.</summary>
    [HttpGet]
    public async Task<IActionResult> EstadoCobro(string token)
    {
        try
        {
            return Json(await _cliente.ConsultarCobroQrAsync(Token, token));
        }
        catch (ErrorServicioException ex)
        {
            return StatusCode(409, new { mensaje = ex.Message });
        }
    }

    /// <summary>POST /Mashup/CancelarCobro: cancela un cobro que todavía no se paga.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelarCobro(string token)
    {
        try
        {
            return Json(await _cliente.CancelarCobroQrAsync(Token, token));
        }
        catch (ErrorServicioException ex)
        {
            return StatusCode(409, new { mensaje = ex.Message });
        }
    }

    /// <summary>GET /Mashup/QrCobro?token=: imagen PNG del QR del cobro (la web la pide al API y la entrega).</summary>
    [HttpGet]
    public async Task<IActionResult> QrCobro(string token)
    {
        try
        {
            return File(await _cliente.ImagenQrCobroAsync(token), "image/png");
        }
        catch (ErrorServicioException)
        {
            return NotFound();
        }
    }

    private async Task CargarComerciosAsync(CobroQrViewModel modelo)
    {
        try
        {
            modelo.Comercios = await _cliente.ListarComerciosAsync(Token);
        }
        catch (ErrorServicioException ex)
        {
            modelo.Error = ex.Message;
        }
    }

    // ---------- Divisas (Frankfurter) ----------

    /// <summary>GET /Mashup/Divisas?cantidad=100&amp;moneda=EUR: convierte una cantidad en dólares (informativo).</summary>
    [HttpGet]
    public async Task<IActionResult> Divisas(string? cantidad, string? moneda)
    {
        PrepararVista("Divisas");
        var modelo = new DivisasViewModel { Cantidad = cantidad, Moneda = moneda?.Trim().ToUpperInvariant() };
        try
        {
            modelo.Monedas = await _cliente.MonedasAsync();
            if (!string.IsNullOrWhiteSpace(cantidad))
            {
                if (!decimal.TryParse(cantidad.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal valor))
                {
                    modelo.Error = "Escriba la cantidad con números (ejemplo: 100 o 75.50).";
                }
                else
                {
                    modelo.Resultado = await _cliente.ConvertirMontoAsync(Token, valor, modelo.Moneda ?? "");
                    AnotarActividad();
                }
            }
        }
        catch (ErrorServicioException ex)
        {
            modelo.Error = ex.Message;
        }
        return View(modelo);
    }

    // ---------- Agencias ----------

    /// <summary>GET /Mashup/Agencias: mapa con las agencias; la ubicación y las rutas se resuelven en el navegador.</summary>
    [HttpGet]
    public async Task<IActionResult> Agencias()
    {
        PrepararVista("Agencias");
        var modelo = new AgenciasViewModel();
        try
        {
            modelo.Agencias = await _cliente.ListarAgenciasAsync(Token);
            AnotarActividad();
        }
        catch (ErrorServicioException ex)
        {
            modelo.Error = ex.Message;
        }
        return View(modelo);
    }

    // ---------- Apoyo (igual que en BancoController) ----------

    private string Token => HttpContext.Session.GetString(RequiereSesionAttribute.ClaveToken) ?? "";

    private void AnotarActividad() =>
        HttpContext.Session.SetString(RequiereSesionAttribute.ClaveActividad, DateTime.Now.Ticks.ToString());

    private void PrepararVista(string opcionActiva)
    {
        ViewData["Opcion"] = opcionActiva;
        ViewData["Empleado"] = HttpContext.Session.GetString(RequiereSesionAttribute.ClaveEmpleado);
        ViewData["Nombre"] = HttpContext.Session.GetString(RequiereSesionAttribute.ClaveNombre);
        ViewData["Servidor"] = _cliente.UrlServidor;
    }
}
