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
    /// <summary>Solo en un cobro QR: importe fijo que pone el comercio (el cliente no lo puede cambiar).</summary>
    public decimal? ImporteCobro { get; set; }
    /// <summary>Solo en un cobro QR: hasta cuándo se puede pagar.</summary>
    public DateTime? VenceCobro { get; set; }
}

/// <summary>Cobro QR que genera el comercio: importe fijo, vence a los 10 minutos y se paga una sola vez.</summary>
public class CobroQr
{
    public string Token { get; set; } = "";
    public string ContenidoQr { get; set; } = "";
    public string CodigoComercio { get; set; } = "";
    public string Comercio { get; set; } = "";
    public decimal Importe { get; set; }
    public string Moneda { get; set; } = "USD";
    public DateTime Creado { get; set; }
    public DateTime Vence { get; set; }
    /// <summary>PENDIENTE, CONFIRMADO, EXPIRADO o CANCELADO.</summary>
    public string Estado { get; set; } = "";
    public string ReferenciaPago { get; set; } = "";
}

/// <summary>POST api/eurekabank/cobroqr</summary>
public class SolicitudCobroQr
{
    public string Comercio { get; set; } = "";
    public decimal Importe { get; set; }
    public string CodEmpleado { get; set; } = "";
}

/// <summary>Una cantidad en dólares convertida con la tasa de Frankfurter (pantalla Divisas).</summary>
public class ConversionMonto
{
    public decimal Cantidad { get; set; }
    public string Origen { get; set; } = "USD";
    public string Destino { get; set; } = "";
    public decimal Tasa { get; set; }
    public decimal Resultado { get; set; }
    public string FechaTasa { get; set; } = "";
    public string Fuente { get; set; } = "";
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
