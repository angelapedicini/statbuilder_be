using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Mapping;

namespace StatBuilder_be.Report.Services
{
    /// <summary>Elenco "di cosa si può parlare", costruito dalla mappa. Solo etichette per la UI.</summary>
    public class DataOverviewService
    {
        private readonly IReadOnlyList<DataAreaDto> _areas;

        public DataOverviewService(SchemaMap map)
        {
            _areas = map.Tables.Values
                .Select(t => new DataAreaDto(
                    t.Label,
                    t.Columns.Values.Where(c => !c.IsBinary).Select(c => c.Label).Distinct().ToList()))
                .ToList();
        }

        public IReadOnlyList<DataAreaDto> GetAll() => _areas;
    }
}