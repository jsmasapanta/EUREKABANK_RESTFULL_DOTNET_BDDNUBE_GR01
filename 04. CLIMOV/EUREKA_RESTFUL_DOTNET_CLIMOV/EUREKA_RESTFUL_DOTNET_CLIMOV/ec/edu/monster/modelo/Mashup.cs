namespace ec.edu.monster.modelo;

// Mashup: datos que devuelve el API REST (agencias, comercios QR, pagos y conversión de moneda). Solo get/set.

/// <summary>Agencia del banco con sus coordenadas: el mapa la ubica y OSRM calcula la ruta.</summary>
public class Agencia
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string Ciudad { get; set; } = "";
    public string Provincia { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string Correo { get; set; } = "";
    public decimal Latitud { get; set; }
    public decimal Longitud { get; set; }
    public string Horario { get; set; } = "";
    public string Servicios { get; set; } = "";
}

/// <summary>Comercio identificado por su código QR.</summary>
public class Comercio
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Ruc { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string ContenidoQr { get; set; } = "";
}

/// <summary>Pago QR (comprobante e historial).</summary>
public class Pago
{
    public string Referencia { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string Cuenta { get; set; } = "";
    public string Cliente { get; set; } = "";
    public string Comercio { get; set; } = "";
    public string Ruc { get; set; } = "";
    public decimal Importe { get; set; }
    public string Moneda { get; set; } = "USD";
    public string Estado { get; set; } = "";
    public int Movimiento { get; set; }
    public string Empleado { get; set; } = "";
    public decimal? SaldoCuenta { get; set; }
}

/// <summary>POST api/eurekabank/pagoqr</summary>
public class SolicitudPagoQr
{
    public string CodigoQr { get; set; } = "";
    public string Cuenta { get; set; } = "";
    public string ClaveCuenta { get; set; } = "";
    public decimal Importe { get; set; }
    public string CodEmpleado { get; set; } = "";
    public string ClaveIdempotencia { get; set; } = "";
}

/// <summary>Saldo convertido a otra moneda con la tasa de la API Frankfurter.</summary>
public class Conversion
{
    public string Cuenta { get; set; } = "";
    public decimal SaldoUsd { get; set; }
    public string Moneda { get; set; } = "";
    public decimal Tasa { get; set; }
    public decimal SaldoConvertido { get; set; }
    public string FechaTasa { get; set; } = "";
    public string Fuente { get; set; } = "";
}
