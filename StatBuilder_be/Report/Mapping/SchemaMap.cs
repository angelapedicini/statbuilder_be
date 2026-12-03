using System.Text.Json;

namespace StatBuilder_be.Report.Mapping
{
    /// <summary>Come si cercano i valori di un campo: cached = tutti in memoria, search = query ILIKE.</summary>
    public enum LookupMode
    {
        Cached,
        Search,
    }

    /// <summary>Una colonna: nome nel DB, nome logico (quello dell'LLM) e testo per la UI.</summary>
    public class ColumnMap
    {
        /// <summary>Crea la mappa di una colonna.</summary>
        public ColumnMap(string dbName, string property, string label, bool isBinary = false)
        {
            DbName = dbName;
            Property = property;
            Label = label;
            IsBinary = isBinary;
        }

        /// <summary>Nome della colonna nel database.</summary>
        public string DbName { get; }

        /// <summary>Nome logico, quello usato dall'LLM.</summary>
        public string Property { get; }

        /// <summary>Etichetta italiana per la UI.</summary>
        public string Label { get; }

        /// <summary>True per le colonne bytea: non utili per le statistiche.</summary>
        public bool IsBinary { get; }
    }

    /// <summary>Una tabella con le sue colonne, cercabili per nome logico.</summary>
    public class TableMap
    {
        /// <summary>Crea la mappa di una tabella (le colonne si aggiungono dopo).</summary>
        public TableMap(string dbName, string property, string label)
        {
            DbName = dbName;
            Property = property;
            Label = label;
        }

        /// <summary>Nome della tabella nel database.</summary>
        public string DbName { get; }

        /// <summary>Nome logico, quello usato dall'LLM.</summary>
        public string Property { get; }

        /// <summary>Etichetta italiana per la UI.</summary>
        public string Label { get; }

        /// <summary>Colonne della tabella per nome logico (senza distinzione tra maiuscole e minuscole).</summary>
        public Dictionary<string, ColumnMap> Columns { get; } =
            new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Un gruppo di operazioni (es. i filtri): nome logico -> nome tecnico della pipeline.
    /// Accetta anche il nome tecnico (es. "multiply" oltre a "moltiplica").</summary>
    public class OperationSet
    {
        private readonly Dictionary<string, string> _byName = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Solo i nomi logici, per i messaggi di errore.</summary>
        public List<string> Names { get; } = new();

        /// <summary>Registra un'operazione: il nome logico e quello tecnico puntano allo stesso nome tecnico.</summary>
        public void Add(string name, string op)
        {
            _byName[name] = op;
            _byName[op] = op;
            Names.Add(name);
        }

        /// <summary>Restituisce il nome tecnico, oppure null se l'operazione non esiste.</summary>
        public string? Find(string? name)
        {
            if (name is null)
                return null;
            return _byName.TryGetValue(name.Trim(), out var op) ? op : null;
        }
    }

    /// <summary>La mappa letta da northwind-map.json.</summary>
    public class SchemaMap
    {
        /// <summary>Tabelle per nome logico (es. "orderDetails").</summary>
        public Dictionary<string, TableMap> Tables { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Colonna in uscita dalla pipeline ("orders__order_date") -> testo per la UI ("Data ordine").
        /// Serve per la traduzione dei risultati.</summary>
        public Dictionary<string, string> ColumnLabels { get; } = new();

        /// <summary>"tabella.colonna" (nomi DB, es. "orders.ship_country") -> modalità di lookup.</summary>
        public Dictionary<string, LookupMode> Lookups { get; } =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Operazioni dei calcoli riga per riga, comprese le parti di data.</summary>
        public OperationSet CalcOps { get; } = new();

        /// <summary>Funzioni di aggregazione (count, sum, avg...).</summary>
        public OperationSet AggregationOps { get; } = new();

        /// <summary>Operatori dei filtri (eq, gt, like...).</summary>
        public OperationSet FilterOps { get; } = new();

        /// <summary>Direzioni di ordinamento (asc, desc).</summary>
        public OperationSet SortOps { get; } = new();

        /// <summary>Legge la mappa dal JSON (tabelle, colonne, operazioni) e, se indicato,
        /// anche i campi di lookup da un secondo file.</summary>
        /// <param name="path">Percorso di northwind-map.json.</param>
        /// <param name="lookupsPath">Percorso di northwind_lookups.json (facoltativo).</param>
        public static SchemaMap Load(string path, string? lookupsPath = null)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var map = new SchemaMap();

            foreach (var t in root.GetProperty("tables").EnumerateObject())
            {
                var table = new TableMap(
                    t.Name,
                    t.Value.GetProperty("property").GetString()!,
                    t.Value.GetProperty("label").GetString()!
                );

                foreach (var c in t.Value.GetProperty("columns").EnumerateArray())
                {
                    var column = new ColumnMap(
                        c.GetProperty("name").GetString()!,
                        c.GetProperty("property").GetString()!,
                        c.GetProperty("label").GetString()!,
                        c.GetProperty("type")
                            .GetString()!
                            .StartsWith("bytea", StringComparison.OrdinalIgnoreCase)
                    );

                    table.Columns[column.Property] = column;
                    map.ColumnLabels[$"{table.DbName}__{column.DbName}"] = column.Label;
                }

                map.Tables[table.Property] = table;
            }

            var operations = root.GetProperty("operations");
            ReadOps(operations, map.CalcOps, "calculations", "date_parts");
            ReadOps(operations, map.AggregationOps, "aggregations");
            ReadOps(operations, map.FilterOps, "filters");
            ReadOps(operations, map.SortOps, "sorting");

            if (lookupsPath is not null)
                ReadLookups(lookupsPath, map);

            return map;
        }

        /// <summary>Legge una o più sezioni di "operations" e le aggiunge all'OperationSet indicato.</summary>
        private static void ReadOps(
            JsonElement operations,
            OperationSet target,
            params string[] sections
        )
        {
            foreach (var section in sections)
            foreach (
                var item in operations.GetProperty(section).GetProperty("items").EnumerateArray()
            )
                target.Add(
                    item.GetProperty("name").GetString()!,
                    item.GetProperty("op").GetString()!
                );
        }

        /// <summary>Legge northwind_lookups.json: { "lookups": { "orders.ship_country": "cached", ... } }</summary>
        private static void ReadLookups(string path, SchemaMap map)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (!doc.RootElement.TryGetProperty("lookups", out var lookups))
                return;

            foreach (var l in lookups.EnumerateObject())
            {
                var mode = l.Value.GetString()?.ToLowerInvariant() switch
                {
                    "cached" => LookupMode.Cached,
                    "search" => LookupMode.Search,
                    _ => throw new InvalidOperationException(
                        $"Lookup '{l.Name}': usa \"cached\" o \"search\"."
                    ),
                };

                // i nomi finiscono in SQL: devono esistere davvero nella mappa
                var parts = l.Name.Split('.');
                var exists =
                    parts.Length == 2
                    && map.Tables.Values.Any(t =>
                        t.DbName == parts[0] && t.Columns.Values.Any(c => c.DbName == parts[1])
                    );
                if (!exists)
                    throw new InvalidOperationException(
                        $"Lookup '{l.Name}': tabella o colonna inesistente nella mappa."
                    );

                map.Lookups[l.Name] = mode;
            }
        }
    }
}
