using Npgsql;
using NpgsqlTypes;
using StatBuilder_be.Report.Models;

namespace StatBuilder_be.Report.Services
{
    public class QueryContext
    {
        public QueryContext(SchemaGraph graph, Dictionary<(string Table, string Column), string> dbColumns)
        {
            Graph = graph;
            DbColumns = dbColumns;
        }

        public SchemaGraph Graph { get; }

        /// <summary>(tabella, colonna) -> categoria tipo: number | text | date | bool</summary>
        public Dictionary<(string Table, string Column), string> DbColumns { get; }

        public List<NpgsqlParameter> Parameters { get; } = new();

        /// <summary>Colonne disponibili in uscita dallo stadio corrente e il loro tipo.</summary>
        public List<string> Columns { get; private set; } = new();
        public Dictionary<string, string> Types { get; } = new();

        public void SetColumns(IEnumerable<(string Name, string Type)> cols)
        {
            var list = cols.ToList();
            Columns = list.Select(c => c.Name).ToList();
            Types.Clear();
            foreach (var (name, type) in list) Types[name] = type;
        }

        public void AddColumn(string name, string type)
        {
            Columns.Add(name);
            Types[name] = type;
        }

        public string AddParam(object value, NpgsqlDbType dbType)
        {
            var name = $"p{Parameters.Count}";
            Parameters.Add(new NpgsqlParameter(name, dbType) { Value = value });
            return "@" + name;
        }
    }
}