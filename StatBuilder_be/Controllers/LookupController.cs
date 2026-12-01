using Microsoft.AspNetCore.Mvc;
using StatBuilder_be.Report.Services;
using StatBuilder_be.Report.Mapping;

namespace StatBuilder_be.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class LookupController : ControllerBase
    {
        private readonly SchemaMap _map;
        private readonly LookupService _lookups;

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
                    mode = _map.Lookups[key].ToString().ToLowerInvariant()
                };
            return Ok(fields);
        }

        /// <summary>GET /api/lookups/orders/shipCountry?q=ger&amp;limit=20  (nomi logici)</summary>
        [HttpGet("{table}/{field}")]
        public async Task<IActionResult> Search(string table, string field,
      [FromQuery] string? q = null, [FromQuery] int limit = 20)
        {
            if (!_map.Tables.TryGetValue(table, out var t) ||
                !t.Columns.TryGetValue(field, out var c) ||
                _lookups.GetMode(t.DbName, c.DbName) is not { } mode)
            {
                return NotFound(new
                {
                    success = false,
                    error = $"'{table}.{field}' non è un campo di lookup. Vedi GET /api/lookups."
                });
            }

            var values = await _lookups.SearchAsync(t.DbName, c.DbName, q, limit);
            return Ok(new
            {
                table = t.Property,
                field = c.Property,
                mode = mode.ToString().ToLowerInvariant(),
                values
            });
        }
    }
}
