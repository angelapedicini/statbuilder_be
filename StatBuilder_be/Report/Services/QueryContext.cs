using Npgsql;
using NpgsqlTypes;
using StatBuilder_be.Report.Models;

namespace StatBuilder_be.Report.Services
{
    /// <summary>Stato condiviso tra gli stadi della pipeline mentre si costruisce la query:
    /// grafo dello schema, tipi delle colonne del DB, colonne disponibili allo stadio corrente
    /// e parametri SQL raccolti finora.</summary>
    public class QueryContext
    {
        /// <summary>Crea il contesto con il grafo dello schema e i tipi delle colonne del DB.</summary>
        public QueryContext(
            SchemaGraph graph,
            Dictionary<(string Table, string Column), string> dbColumns
        )
        {
            Graph = graph;
            DbColumns = dbColumns;
        }

        /// <summary>Grafo delle tabelle, usato dal JoinStage per trovare i join.</summary>
        public SchemaGraph Graph { get; }

        /// <summary>(tabella, colonna) -> categoria tipo: number | text | date | bool</summary>
        public Dictionary<(string Table, string Column), string> DbColumns { get; }

        /// <summary>Parametri SQL (@p0, @p1, ...) da passare al comando insieme alla query.</summary>
        public List<NpgsqlParameter> Parameters { get; } = new();

        /// <summary>Colonne disponibili in uscita dallo stadio corrente e il loro tipo.</summary>
        public List<string> Columns { get; private set; } = new();

        /// <summary>Tipo (number | text | date | bool) di ciascuna colonna in Columns.</summary>
        public Dictionary<string, string> Types { get; } = new();

        /// <summary>Sostituisce le colonne disponibili (per gli stadi che cambiano la struttura: join e group).</summary>
        public void SetColumns(IEnumerable<(string Name, string Type)> cols)
        {
            var list = cols.ToList();
            Columns = list.Select(c => c.Name).ToList();
            Types.Clear();
            foreach (var (name, type) in list)
                Types[name] = type;
        }

        /// <summary>Aggiunge una colonna a quelle disponibili (per gli stadi che le estendono: calcoli).</summary>
        public void AddColumn(string name, string type)
        {
            Columns.Add(name);
            Types[name] = type;
        }

        /// <summary>Registra un parametro SQL e restituisce il suo segnaposto ("@p0", "@p1", ...).</summary>
        public string AddParam(object value, NpgsqlDbType dbType)
        {
            var name = $"p{Parameters.Count}";
            Parameters.Add(new NpgsqlParameter(name, dbType) { Value = value });
            return "@" + name;
        }
    }
}
