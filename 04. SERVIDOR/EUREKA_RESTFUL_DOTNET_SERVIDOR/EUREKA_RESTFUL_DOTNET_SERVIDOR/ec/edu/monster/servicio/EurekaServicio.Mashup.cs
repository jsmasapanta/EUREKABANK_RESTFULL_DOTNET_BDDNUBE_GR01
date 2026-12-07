using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using ec.edu.monster.integracion;
using ec.edu.monster.modelo;

namespace ec.edu.monster.servicio
{
    /// <summary>
    /// Mashup de EurekaBank: agencias con coordenadas (para el mapa y las rutas), pagos con código QR
    /// a comercios y conversión del saldo a otra moneda con la API Frankfurter.
    /// Usa la misma transacción, bloqueo UPDLOCK y registro de movimientos que el depósito y la transferencia.
    /// </summary>
    public sealed partial class EurekaServicio
    {
        /// <summary>Prefijo del contenido de los QR de EurekaBank: EUREKABANK|PAY|token.</summary>
        public const string PrefijoQr = "EUREKABANK|PAY|";

        /// <summary>Monedas que se ofrecen para convertir el saldo (todas las publica Frankfurter).</summary>
        public static readonly string[] MonedasConversion = { "EUR", "COP", "PEN", "MXN", "BRL", "CLP", "ARS", "GBP", "JPY", "CNY" };

        // ---------- Agencias ----------

        /// <summary>Agencias activas con sus coordenadas.</summary>
        public List<Agencia> ListarAgencias()
        {
            const string sql = @"
                SELECT chr_agencodigo, vch_agennombre, vch_agendireccion, vch_agenciudad, vch_agenprovincia,
                       vch_agentelefono, vch_agencorreo, dec_agenlatitud, dec_agenlongitud, vch_agenhorario, vch_agenservicios
                FROM Agencia
                WHERE vch_agenestado = 'ACTIVA'
                ORDER BY chr_agencodigo";

            var lista = new List<Agencia>();
            using (SqlConnection cn = _bd.AbrirConexion())
            using (var cmd = new SqlCommand(sql, cn))
            using (SqlDataReader dr = cmd.ExecuteReader())
            {
                while (dr.Read())
                {
                    lista.Add(new Agencia
                    {
                        Codigo = dr.GetString(0),
                        Nombre = dr.GetString(1),
                        Direccion = dr.GetString(2),
                        Ciudad = dr.GetString(3),
                        Provincia = dr.GetString(4),
                        Telefono = dr.IsDBNull(5) ? string.Empty : dr.GetString(5),
                        Correo = dr.IsDBNull(6) ? string.Empty : dr.GetString(6),
                        Latitud = dr.GetDecimal(7),
                        Longitud = dr.GetDecimal(8),
                        Horario = dr.IsDBNull(9) ? string.Empty : dr.GetString(9),
                        Servicios = dr.IsDBNull(10) ? string.Empty : dr.GetString(10)
                    });
                }
            }
            return lista;
        }

        // ---------- Comercios y códigos QR ----------

        /// <summary>Comercios activos con el contenido de su QR (para el panel del servidor).</summary>
        public List<Comercio> ListarComercios()
        {
            const string sql = @"
                SELECT e.chr_estacodigo, e.vch_estanombre, e.chr_estaruc, e.vch_estadireccion, e.vch_estatelefono, q.chr_qrtoken
                FROM Establecimiento e
                JOIN CodigoQR q ON q.chr_estacodigo = e.chr_estacodigo AND q.vch_qrestado = 'ACTIVO'
                WHERE e.vch_estaestado = 'ACTIVO'
                ORDER BY e.chr_estacodigo";

            var lista = new List<Comercio>();
            using (SqlConnection cn = _bd.AbrirConexion())
            using (var cmd = new SqlCommand(sql, cn))
            using (SqlDataReader dr = cmd.ExecuteReader())
            {
                while (dr.Read())
                {
                    lista.Add(LeerComercio(dr));
                }
            }
            return lista;
        }

        /// <summary>Identifica el comercio a partir de lo leído del QR (o del token escrito a mano).</summary>
        public Comercio IdentificarComercio(string codigoQr)
        {
            string token = Validacion.TokenQr(codigoQr);
            using (SqlConnection cn = _bd.AbrirConexion())
            {
                return BuscarQr(cn, null, token).Comercio;
            }
        }

        /// <summary>Contenido del QR de un comercio (EUREKABANK|PAY|token) para dibujar la imagen.</summary>
        public string ContenidoQrComercio(string codigoComercio)
        {
            string codigo = (codigoComercio ?? string.Empty).Trim().ToUpperInvariant();
            return ListarComercios().FirstOrDefault(c => c.Codigo == codigo)?.ContenidoQr
                ?? throw new ReglaNegocioException("El comercio " + codigo + " no existe o no tiene un QR activo.");
        }

        // ---------- Pago QR ----------

        /// <summary>
        /// Paga a un comercio con QR: valida el QR, la clave de la cuenta (autorización del cliente) y el saldo;
        /// debita la cuenta del cliente (011) y acredita la cuenta receptora del comercio (012) en una sola transacción,
        /// y registra el pago. Si llega otra vez la misma clave de idempotencia devuelve el pago ya hecho, sin cobrar de nuevo.
        /// </summary>
        public Pago RegistrarPagoQr(SolicitudPagoQr s)
        {
            if (s == null)
            {
                throw new ArgumentException("Envíe los datos del pago en JSON.");
            }
            string token = Validacion.TokenQr(s.CodigoQr);
            string cuenta = Validacion.Cuenta(s.Cuenta, "cuenta");
            string clave = (s.ClaveCuenta ?? string.Empty).Trim();
            if (clave.Length != 6 || !clave.All(char.IsDigit))
            {
                throw new ArgumentException("La clave de la cuenta debe tener 6 dígitos.");
            }
            Validacion.Importe(s.Importe, ImporteMaximo);
            string codEmpleado = Validacion.Empleado(s.CodEmpleado);
            string idempotencia = (s.ClaveIdempotencia ?? string.Empty).Trim();
            if (idempotencia.Length < 8 || idempotencia.Length > 64)
            {
                throw new ArgumentException("Falta el identificador del pago (claveIdempotencia). Vuelva a intentarlo.");
            }

            try
            {
                return EnTransaccion((cn, tx) =>
                {
                    Pago repetido = BuscarPago(cn, tx, "p.vch_pagoclave = @valor", idempotencia);
                    if (repetido != null)
                    {
                        return repetido;
                    }

                    ValidarEmpleado(cn, tx, codEmpleado);
                    QrEncontrado qr = BuscarQr(cn, tx, token);
                    if (qr.CuentaReceptora == cuenta)
                    {
                        throw new ReglaNegocioException("La cuenta de origen es la cuenta receptora del comercio.");
                    }
                    ValidarClaveCuenta(cn, tx, cuenta, clave);

                    // Mismo orden de bloqueo que la transferencia para evitar bloqueos mutuos.
                    string primera = string.CompareOrdinal(cuenta, qr.CuentaReceptora) < 0 ? cuenta : qr.CuentaReceptora;
                    string segunda = primera == cuenta ? qr.CuentaReceptora : cuenta;
                    EstadoCuenta a = LeerCuentaBloqueada(cn, tx, primera);
                    EstadoCuenta b = LeerCuentaBloqueada(cn, tx, segunda);
                    EstadoCuenta origen = a.Codigo == cuenta ? a : b;
                    EstadoCuenta comercio = a.Codigo == cuenta ? b : a;

                    decimal saldo = Aplicar(cn, tx, origen, -s.Importe, Constantes.TipoPagoQr, codEmpleado, qr.CuentaReceptora);
                    Aplicar(cn, tx, comercio, s.Importe, Constantes.TipoCobroQr, codEmpleado, cuenta);

                    string referencia = "QR" + DateTime.Now.ToString("yyyyMMddHHmmssfff");
                    const string sql = @"
                        INSERT INTO Pago (vch_pagoreferencia, chr_cuencodigo, chr_estacodigo, int_qrcodigo, chr_emplcodigo,
                                          dec_pagoimporte, chr_pagomoneda, vch_pagoestado, vch_pagoclave, int_movinumero, dtt_pagofecha)
                        VALUES (@referencia, @cuenta, @comercio, @qr, @empleado, @importe, 'USD', 'APROBADO', @clave, @movimiento, @fecha)";
                    using (var cmd = new SqlCommand(sql, cn, tx))
                    {
                        cmd.Parameters.Add("@referencia", SqlDbType.VarChar, 20).Value = referencia;
                        cmd.Parameters.Add("@cuenta", SqlDbType.Char, 8).Value = cuenta;
                        cmd.Parameters.Add("@comercio", SqlDbType.Char, 4).Value = qr.Comercio.Codigo;
                        cmd.Parameters.Add("@qr", SqlDbType.Int).Value = qr.IdQr;
                        cmd.Parameters.Add("@empleado", SqlDbType.Char, 4).Value = codEmpleado;
                        cmd.Parameters.Add("@importe", SqlDbType.Money).Value = s.Importe;
                        cmd.Parameters.Add("@clave", SqlDbType.VarChar, 64).Value = idempotencia;
                        cmd.Parameters.Add("@movimiento", SqlDbType.Int).Value = origen.ContadorMovimientos;
                        cmd.Parameters.Add("@fecha", SqlDbType.DateTime).Value = DateTime.Now; // RDS en UTC: hora local del servidor
                        cmd.ExecuteNonQuery();
                    }

                    Pago pago = BuscarPago(cn, tx, "p.vch_pagoreferencia = @valor", referencia);
                    pago.SaldoCuenta = saldo;
                    return pago;
                });
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                // Dos envíos simultáneos del mismo pago: el segundo choca con la clave única y devuelve el primero.
                using (SqlConnection cn = _bd.AbrirConexion())
                {
                    return BuscarPago(cn, null, "p.vch_pagoclave = @valor", idempotencia) ?? throw new ReglaNegocioException("El pago ya fue registrado.");
                }
            }
        }

        /// <summary>Pagos QR hechos desde una cuenta, el más reciente primero (máximo 50).</summary>
        public List<Pago> TraerPagos(string cuenta)
        {
            cuenta = Validacion.Cuenta(cuenta, "cuenta");
            using (SqlConnection cn = _bd.AbrirConexion())
            {
                if (!ExisteCuenta(cn, cuenta))
                {
                    throw new ReglaNegocioException("La cuenta " + cuenta + " no existe.");
                }
                using (var cmd = new SqlCommand(SqlPago("TOP 50", "p.chr_cuencodigo = @valor") + " ORDER BY p.dtt_pagofecha DESC, p.int_pagocodigo DESC", cn))
                {
                    cmd.Parameters.Add("@valor", SqlDbType.VarChar, 64).Value = cuenta;
                    var lista = new List<Pago>();
                    using (SqlDataReader dr = cmd.ExecuteReader())
                    {
                        while (dr.Read())
                        {
                            lista.Add(LeerPago(dr));
                        }
                    }
                    return lista;
                }
            }
        }

        // ---------- Conversión de moneda (Frankfurter) ----------

        /// <summary>Saldo de la cuenta (en dólares) convertido a otra moneda con la tasa de referencia de Frankfurter.</summary>
        public Conversion ConvertirSaldo(string cuenta, string moneda)
        {
            string destino = (moneda ?? string.Empty).Trim().ToUpperInvariant();
            if (!MonedasConversion.Contains(destino))
            {
                throw new ArgumentException("Moneda no disponible. Use una de: " + string.Join(", ", MonedasConversion) + ".");
            }
            Cuenta datos = ConsultarCuenta(cuenta);
            TasaCambio tasa = FrankfurterCliente.Instancia.Tasa("USD", destino);
            return new Conversion
            {
                Cuenta = datos.Codigo,
                SaldoUsd = datos.Saldo,
                Moneda = destino,
                Tasa = tasa.Valor,
                SaldoConvertido = decimal.Round(datos.Saldo * tasa.Valor, 2),
                FechaTasa = tasa.Fecha,
                Fuente = "Frankfurter (api.frankfurter.dev)"
            };
        }

        // ---------- Apoyo del mashup ----------

        private class QrEncontrado
        {
            public int IdQr;
            public string CuentaReceptora;
            public Comercio Comercio;
        }

        private static QrEncontrado BuscarQr(SqlConnection cn, SqlTransaction tx, string token)
        {
            const string sql = @"
                SELECT e.chr_estacodigo, e.vch_estanombre, e.chr_estaruc, e.vch_estadireccion, e.vch_estatelefono, q.chr_qrtoken,
                       q.int_qrcodigo, e.chr_cuencodigo, q.vch_qrestado, e.vch_estaestado, q.dtt_qrfechaexpiracion
                FROM CodigoQR q
                JOIN Establecimiento e ON e.chr_estacodigo = q.chr_estacodigo
                WHERE q.chr_qrtoken = @token";
            using (var cmd = new SqlCommand(sql, cn, tx))
            {
                cmd.Parameters.Add("@token", SqlDbType.Char, 36).Value = token;
                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    if (!dr.Read())
                    {
                        throw new ReglaNegocioException("El código QR no pertenece a ningún comercio de EurekaBank.");
                    }
                    if (dr.GetString(8) != "ACTIVO" || dr.GetString(9) != "ACTIVO"
                        || (!dr.IsDBNull(10) && dr.GetDateTime(10) < DateTime.Now))
                    {
                        throw new ReglaNegocioException("El código QR o el comercio no están activos.");
                    }
                    return new QrEncontrado { Comercio = LeerComercio(dr), IdQr = dr.GetInt32(6), CuentaReceptora = dr.GetString(7) };
                }
            }
        }

        private static Comercio LeerComercio(SqlDataReader dr) => new Comercio
        {
            Codigo = dr.GetString(0),
            Nombre = dr.GetString(1),
            Ruc = dr.GetString(2),
            Direccion = dr.IsDBNull(3) ? string.Empty : dr.GetString(3),
            Telefono = dr.IsDBNull(4) ? string.Empty : dr.GetString(4),
            ContenidoQr = PrefijoQr + dr.GetString(5)
        };

        /// <summary>La clave de 6 dígitos de la cuenta (Cuenta.chr_cuenclave) autoriza el pago.</summary>
        private static void ValidarClaveCuenta(SqlConnection cn, SqlTransaction tx, string cuenta, string clave)
        {
            using (var cmd = new SqlCommand("SELECT chr_cuenclave FROM Cuenta WHERE chr_cuencodigo = @cuenta", cn, tx))
            {
                cmd.Parameters.Add("@cuenta", SqlDbType.Char, 8).Value = cuenta;
                object valor = cmd.ExecuteScalar();
                if (valor == null)
                {
                    throw new ReglaNegocioException("La cuenta " + cuenta + " no existe.");
                }
                if (((string)valor).Trim() != clave)
                {
                    throw new ReglaNegocioException("La clave de la cuenta no es correcta. El pago no se realizó.");
                }
            }
        }

        private static string SqlPago(string top, string condicion) => @"
            SELECT " + top + @" p.vch_pagoreferencia, p.dtt_pagofecha, p.chr_cuencodigo,
                   cl.vch_clienombre + ' ' + cl.vch_cliepaterno + ' ' + cl.vch_cliematerno,
                   e.vch_estanombre, e.chr_estaruc, p.dec_pagoimporte, p.chr_pagomoneda, p.vch_pagoestado,
                   p.int_movinumero, p.chr_emplcodigo
            FROM Pago p
            JOIN Establecimiento e ON e.chr_estacodigo = p.chr_estacodigo
            JOIN Cuenta c ON c.chr_cuencodigo = p.chr_cuencodigo
            JOIN Cliente cl ON cl.chr_cliecodigo = c.chr_cliecodigo
            WHERE " + condicion;

        private static Pago BuscarPago(SqlConnection cn, SqlTransaction tx, string condicion, string valor)
        {
            using (var cmd = new SqlCommand(SqlPago("", condicion), cn, tx))
            {
                cmd.Parameters.Add("@valor", SqlDbType.VarChar, 64).Value = valor;
                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    return dr.Read() ? LeerPago(dr) : null;
                }
            }
        }

        private static Pago LeerPago(SqlDataReader dr) => new Pago
        {
            Referencia = dr.GetString(0),
            Fecha = dr.GetDateTime(1),
            Cuenta = dr.GetString(2),
            Cliente = dr.GetString(3),
            Comercio = dr.GetString(4),
            Ruc = dr.GetString(5),
            Importe = dr.GetDecimal(6),
            Moneda = dr.GetString(7),
            Estado = dr.GetString(8),
            Movimiento = dr.GetInt32(9),
            Empleado = dr.GetString(10)
        };
    }

    internal static partial class Validacion
    {
        /// <summary>Acepta "EUREKABANK|PAY|token" (lo que trae el QR) o el token solo (escrito a mano).</summary>
        public static string TokenQr(string codigoQr)
        {
            string texto = (codigoQr ?? string.Empty).Trim();
            if (texto.StartsWith(EurekaServicio.PrefijoQr, StringComparison.OrdinalIgnoreCase))
            {
                texto = texto.Substring(EurekaServicio.PrefijoQr.Length).Trim();
            }
            if (!Guid.TryParseExact(texto, "D", out Guid token))
            {
                throw new ArgumentException("El código QR no es de EurekaBank (se espera EUREKABANK|PAY| y un identificador).");
            }
            return token.ToString("D");
        }
    }
}
