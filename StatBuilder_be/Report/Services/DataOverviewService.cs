using StatBuilder_be.Report.Mapping;
using StatBuilder_be.Report.Models;

namespace StatBuilder_be.Report.Services
{
    /// <summary>Elenco "di cosa si può parlare", costruito dalla mappa. Solo etichette per la UI.</summary>
    public class DataOverviewService
    {
        private readonly IReadOnlyList<DataAreaDto> _areas;

        /// <summary>Costruisce una sola volta l'elenco delle aree dalla mappa,
        /// escludendo le colonne binarie e le etichette duplicate.</summary>
        public DataOverviewService(SchemaMap map)
        {
            _areas = map
                .Tables.Values.Select(t => new DataAreaDto(
                    t.Label,
                    t.Columns.Values.Where(c => !c.IsBinary)
                        .Select(c => c.Label)
                        .Distinct()
                        .ToList()
                ))
                .ToList();
        }

        /// <summary>Restituisce tutte le aree di dati disponibili, con le etichette dei loro campi.</summary>
        public IReadOnlyList<DataAreaDto> GetAll() => _areas;
    }
}
