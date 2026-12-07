using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http;
using ec.edu.monster.servicio;
using Newtonsoft.Json.Linq;

namespace ec.edu.monster.integracion
{
    /// <summary>Tasa de cambio de referencia: 1 unidad de la moneda base = Valor unidades de la otra.</summary>
    public class TasaCambio
    {
        public decimal Valor { get; set; }
        public string Fecha { get; set; }
    }

    /// <summary>
    /// Cliente de la API REST externa Frankfurter (https://api.frankfurter.dev): tasas de referencia sin clave de API.
    /// GET /v2/rate/usd/eur  →  { "date": "2026-12-07", "base": "USD", "quote": "EUR", "rate": 0.92426 }
    /// Guarda cada tasa 30 minutos para no llamar a la API en cada consulta (las tasas se publican una vez al día).
    /// Patrón Singleton: un solo HttpClient para todo el servidor.
    /// </summary>
    public sealed class FrankfurterCliente
    {
        private const string UrlBase = "https://api.frankfurter.dev/v2/rate/";
        private static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(30);

        private static readonly Lazy<FrankfurterCliente> _instancia = new Lazy<FrankfurterCliente>(() => new FrankfurterCliente());
        public static FrankfurterCliente Instancia => _instancia.Value;

        private readonly HttpClient _http;
        private readonly ConcurrentDictionary<string, Tuple<TasaCambio, DateTime>> _cache = new ConcurrentDictionary<string, Tuple<TasaCambio, DateTime>>();

        private FrankfurterCliente()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // la API solo acepta TLS 1.2 o superior
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("EurekaBank-REST-ESPE/1.0");
        }

        public TasaCambio Tasa(string monedaBase, string monedaDestino)
        {
            string clave = (monedaBase + "/" + monedaDestino).ToLowerInvariant();
            if (_cache.TryGetValue(clave, out var guardada) && guardada.Item2 > DateTime.Now)
            {
                return guardada.Item1;
            }
            try
            {
                HttpResponseMessage respuesta = _http.GetAsync(UrlBase + clave).GetAwaiter().GetResult();
                string texto = respuesta.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!respuesta.IsSuccessStatusCode)
                {
                    throw new ReglaNegocioException("La API de tasas de cambio respondió " + (int)respuesta.StatusCode + " para " + monedaDestino + ".", "SERVICIO_EXTERNO");
                }
                JObject json = JObject.Parse(texto);
                var tasa = new TasaCambio
                {
                    Valor = decimal.Parse((string)json["rate"], NumberStyles.Float, CultureInfo.InvariantCulture),
                    Fecha = (string)json["date"]
                };
                _cache[clave] = Tuple.Create(tasa, DateTime.Now.Add(Vigencia));
                return tasa;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is System.Threading.Tasks.TaskCanceledException || ex is Newtonsoft.Json.JsonException || ex is FormatException)
            {
                throw new ReglaNegocioException("No se pudo consultar la tasa de cambio en Frankfurter. Verifique la conexión a internet del servidor.", "SERVICIO_EXTERNO");
            }
        }
    }
}
