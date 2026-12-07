using System;
using System.Collections.Generic;

namespace ec.edu.monster.modelo
{
    public static class Constantes
    {
        /// <summary>Códigos de TipoMovimiento usados por el servicio.</summary>
        public const string TipoDeposito = "003";
        public const string TipoRetiro = "004";
        public const string TipoTransferenciaIngreso = "008";
        public const string TipoTransferenciaSalida = "009";
        public const string TipoPagoQr = "011";
        public const string TipoCobroQr = "012";
    }

    // ---------- Mashup: agencias, pagos QR y conversión de moneda ----------

    /// <summary>Agencia del banco con sus coordenadas (tabla Agencia). El mapa la ubica y OSRM calcula la ruta hacia ella.</summary>
    public class Agencia
    {
        public string Codigo { get; set; }
        public string Nombre { get; set; }
        public string Direccion { get; set; }
        public string Ciudad { get; set; }
        public string Provincia { get; set; }
        public string Telefono { get; set; }
        public string Correo { get; set; }
        public decimal Latitud { get; set; }
        public decimal Longitud { get; set; }
        public string Horario { get; set; }
        public string Servicios { get; set; }
    }

    /// <summary>Comercio identificado por un código QR. No incluye la cuenta receptora: el cliente no la necesita ver.</summary>
    public class Comercio
    {
        public string Codigo { get; set; }
        public string Nombre { get; set; }
        public string Ruc { get; set; }
        public string Direccion { get; set; }
        public string Telefono { get; set; }
        /// <summary>Texto que va dentro del QR: EUREKABANK|PAY|token (QR fijo) o EUREKABANK|COBRO|token (cobro).</summary>
        public string ContenidoQr { get; set; }
        /// <summary>Solo si el QR leído es un cobro: importe fijo que se pagará (lo pone el servidor, no el cliente).</summary>
        public decimal? ImporteCobro { get; set; }
        /// <summary>Solo si el QR leído es un cobro: hasta cuándo se puede pagar.</summary>
        public DateTime? VenceCobro { get; set; }
    }

    /// <summary>
    /// Cobro QR (tabla SolicitudPagoQR): el comercio lo genera con un importe fijo; vence a los 10 minutos y se paga una vez.
    /// Estado: PENDIENTE, CONFIRMADO (pagado), EXPIRADO o CANCELADO.
    /// </summary>
    public class CobroQr
    {
        public string Token { get; set; }
        public string ContenidoQr { get; set; }
        public string CodigoComercio { get; set; }
        public string Comercio { get; set; }
        public decimal Importe { get; set; }
        public string Moneda { get; set; }
        public DateTime Creado { get; set; }
        public DateTime Vence { get; set; }
        public string Estado { get; set; }
        /// <summary>Referencia del pago cuando ya está CONFIRMADO.</summary>
        public string ReferenciaPago { get; set; }
    }

    /// <summary>POST api/eurekabank/cobroqr</summary>
    public class SolicitudCobroQr
    {
        public string Comercio { get; set; }
        public decimal Importe { get; set; }
        public string CodEmpleado { get; set; }
    }

    /// <summary>POST api/eurekabank/cobroqr/cancelar</summary>
    public class SolicitudCancelarCobro
    {
        public string Token { get; set; }
    }

    /// <summary>Respuesta de GET api/eurekabank/divisas: una cantidad en dólares convertida con la tasa de Frankfurter.</summary>
    public class ConversionMonto
    {
        public decimal Cantidad { get; set; }
        public string Origen { get; set; }
        public string Destino { get; set; }
        public decimal Tasa { get; set; }
        public decimal Resultado { get; set; }
        public string FechaTasa { get; set; }
        public string Fuente { get; set; }
    }

    /// <summary>Pago QR registrado (tabla Pago). Es también el comprobante.</summary>
    public class Pago
    {
        public string Referencia { get; set; }
        public DateTime Fecha { get; set; }
        public string Cuenta { get; set; }
        public string Cliente { get; set; }
        public string Comercio { get; set; }
        public string Ruc { get; set; }
        public decimal Importe { get; set; }
        public string Moneda { get; set; }
        public string Estado { get; set; }
        public int Movimiento { get; set; }
        public string Empleado { get; set; }
        /// <summary>Saldo de la cuenta de origen después del pago (solo en la respuesta del pago).</summary>
        public decimal? SaldoCuenta { get; set; }
    }

    /// <summary>POST api/eurekabank/pagoqr</summary>
    public class SolicitudPagoQr
    {
        /// <summary>Lo leído del QR (EUREKABANK|PAY|token) o el token solo.</summary>
        public string CodigoQr { get; set; }
        public string Cuenta { get; set; }
        /// <summary>Clave de 6 dígitos de la cuenta: es la autorización del cliente dueño de la cuenta.</summary>
        public string ClaveCuenta { get; set; }
        public decimal Importe { get; set; }
        public string CodEmpleado { get; set; }
        /// <summary>Identificador único que genera el cliente por cada intento de pago: un reenvío no cobra dos veces.</summary>
        public string ClaveIdempotencia { get; set; }
    }

    /// <summary>Respuesta de GET api/eurekabank/conversion: saldo de la cuenta en otra moneda con la tasa de Frankfurter.</summary>
    public class Conversion
    {
        public string Cuenta { get; set; }
        public decimal SaldoUsd { get; set; }
        public string Moneda { get; set; }
        public decimal Tasa { get; set; }
        public decimal SaldoConvertido { get; set; }
        /// <summary>Fecha de la tasa que publica la fuente (no es cotización en tiempo real).</summary>
        public string FechaTasa { get; set; }
        public string Fuente { get; set; }
    }

    // Objetos que viajan en JSON. Web API los escribe en camelCase (codigo, cliente, saldo...): ver WebApiConfig.

    /// <summary>Empleado que inició sesión (tabla Empleado). Su código queda en cada movimiento.</summary>
    public class Empleado
    {
        public string Codigo { get; set; }
        public string Usuario { get; set; }
        public string Nombre { get; set; }
        /// <summary>Token de la sesión: los clientes lo envían en el header Authorization: Bearer de las demás operaciones.</summary>
        public string Token { get; set; }
    }

    /// <summary>Datos de una cuenta con su cliente, moneda y sucursal (tablas Cuenta, Cliente, Moneda, Sucursal).</summary>
    public class Cuenta
    {
        public string Codigo { get; set; }
        public string Cliente { get; set; }
        public string Moneda { get; set; }
        public string Sucursal { get; set; }
        public decimal Saldo { get; set; }
        public string Estado { get; set; }
        public DateTime FechaCreacion { get; set; }
        public int NumeroMovimientos { get; set; }
    }

    /// <summary>Un movimiento de la cuenta (tabla Movimiento + TipoMovimiento).</summary>
    public class Movimiento
    {
        public int Numero { get; set; }
        public DateTime Fecha { get; set; }
        public string Tipo { get; set; }
        /// <summary>INGRESO o SALIDA.</summary>
        public string Accion { get; set; }
        public decimal Importe { get; set; }
        public string Empleado { get; set; }
        /// <summary>En transferencias, la otra cuenta; vacío en los demás.</summary>
        public string CuentaReferencia { get; set; }
    }

    // ---------- Cuerpos de las peticiones (POST) ----------

    /// <summary>POST api/eurekabank/login</summary>
    public class SolicitudLogin
    {
        public string Usuario { get; set; }
        public string Clave { get; set; }
    }

    /// <summary>POST api/eurekabank/deposito y api/eurekabank/retiro</summary>
    public class SolicitudMovimiento
    {
        public string Cuenta { get; set; }
        public decimal Importe { get; set; }
        public string CodEmpleado { get; set; }
    }

    /// <summary>POST api/eurekabank/transferencia</summary>
    public class SolicitudTransferencia
    {
        public string CuentaOrigen { get; set; }
        public string CuentaDestino { get; set; }
        public decimal Importe { get; set; }
        public string CodEmpleado { get; set; }
    }

    /// <summary>Respuesta de depósito, retiro y transferencia: la cuenta afectada y su nuevo saldo.</summary>
    public class ResultadoOperacion
    {
        public string Cuenta { get; set; }
        public decimal Saldo { get; set; }
    }

    /// <summary>Respuesta de POST api/eurekabank/logout.</summary>
    public class ResultadoCierre
    {
        /// <summary>false si el token ya no existía (venció o se cerró antes).</summary>
        public bool Cerrada { get; set; }
    }

    /// <summary>Respuesta de GET api/eurekabank/estado: métricas del monitor (sin claves, tokens ni montos) y sesiones vigentes.</summary>
    public class EstadoServidor
    {
        public DateTime Inicio { get; set; }
        public long SegundosActivo { get; set; }
        public long TotalPeticiones { get; set; }
        public long TotalExitosas { get; set; }
        public int SesionesActivas { get; set; }
        /// <summary>WEB, MOVIL, ESCRITORIO, CONSOLA, PANEL, OTRO.</summary>
        public List<Conteo> PorCliente { get; set; }
        /// <summary>Deposito, Retiro, Transferencia, Consulta, Movimientos.</summary>
        public List<Conteo> PorOperacion { get; set; }
        /// <summary>Últimos 60 eventos, el más reciente primero.</summary>
        public List<EventoMonitor> Eventos { get; set; }
    }

    public class Conteo
    {
        public string Nombre { get; set; }
        public int Cantidad { get; set; }
    }

    /// <summary>Una petición atendida: hora, cliente (X-Cliente), operación y si salió bien.</summary>
    public class EventoMonitor
    {
        public DateTime Hora { get; set; }
        public string Cliente { get; set; }
        public string Operacion { get; set; }
        public bool Exito { get; set; }
    }

    /// <summary>
    /// Cuerpo de las respuestas de error (400, 401, 409, 423, 500, 503).
    /// Los clientes muestran "mensaje" al usuario.
    /// </summary>
    public class ErrorServicio
    {
        public string Codigo { get; set; }
        public string Mensaje { get; set; }

        public ErrorServicio(string codigo, string mensaje)
        {
            Codigo = codigo;
            Mensaje = mensaje;
        }
    }
}
