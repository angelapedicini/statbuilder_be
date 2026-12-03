using Microsoft.AspNetCore.Mvc;
using StatBuilder_be.Report.Mapping;
using StatBuilder_be.Report.Services;

namespace StatBuilder_be.Controllers
{
    /// <summary>
    /// Espone i campi "lookup" (quelli con un insieme di valori da cui scegliere, come il paese di spedizione)
    /// e permette di cercarne i valori, per esempio per l'autocompletamento nei filtri.
    /// Usa sempre i nomi logici di tabelle e campi, mai quelli del database.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class LookupController : ControllerBase
    {
        private readonly SchemaMap _map;
        private readonly LookupService _lookups;

        /// <summary>Crea il controller con la mappa dello schema e il service che cerca i valori.</summary>
        public LookupController(SchemaMap map, LookupService lookups)
        {
            _map = map;
            _lookups = lookups;
        }

        /// <summary>Elenco dei campi lookuppabili (nomi logici): utile anche per il prompt dell'LLM.</summary>
        [HttpGet]
        public IActionResult List()
        {
            var fields =
                from t in _map.Tables.Values
                from c in t.Columns.Values
                let key = $"{t.DbName}.{c.DbName}"
                where _map.Lookups.ContainsKey(key)
                select new
                {
                    table = t.Property,
                    field = c.Property,
                    label = $"{t.Label} – {c.Label}",
                    mode = _map.Lookups[key].ToString().ToLowerInvariant(),
                };
            return Ok(fields);
        }

        /// <summary>
        /// Cerca i valori di un campo lookup. Esempio: GET /api/lookup/orders/shipCountry?q=ger&amp;limit=20 (nomi logici).
        /// Restituisce 404 se il campo non esiste o non è un campo di lookup.
        /// </summary>
        /// <param name="table">Nome logico della tabella (es. "orders").</param>
        /// <param name="field">Nome logico del campo (es. "shipCountry").</param>
        /// <param name="q">Testo da cercare nei valori (opzionale).</param>
        /// <param name="limit">Numero massimo di valori da restituire (default 20).</param>
        [HttpGet("{table}/{field}")]
        public async Task<IActionResult> Search(
            string table,
            string field,
            [FromQuery] string? q = null,
            [FromQuery] int limit = 20
        )
        {
            if (
                !_map.Tables.TryGetValue(table, out var t)
                || !t.Columns.TryGetValue(field, out var c)
                || _lookups.GetMode(t.DbName, c.DbName) is not { } mode
            )
            {
                return NotFound(
                    new
                    {
                        success = false,
                        error = $"'{table}.{field}' non è un campo di lookup. Vedi GET /api/lookups.",
                    }
                );
            }

            var values = await _lookups.SearchAsync(t.DbName, c.DbName, q, limit);
            return Ok(
                new
                {
                    table = t.Property,
                    field = c.Property,
                    mode = mode.ToString().ToLowerInvariant(),
                    values,
                }
            );
        }
    }
}
