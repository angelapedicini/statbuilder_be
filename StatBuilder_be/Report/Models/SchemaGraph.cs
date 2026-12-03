using System.Text.Json;
using System.Text.Json.Serialization;

namespace StatBuilder_be.Report.Models
{
    // ---------- Modello del grafo (rispecchia il JSON) ----------

    /// <summary>Un nodo del grafo: una tabella con la sua chiave primaria.</summary>
    public class GraphNode
    {
        [JsonPropertyName("table")]
        public string Table { get; set; } = "";

        [JsonPropertyName("primary_key")]
        public List<string> PrimaryKey { get; set; } = new();
    }

    /// <summary>Un'estremità di un arco: tabella e colonna coinvolte nella chiave esterna.</summary>
    public class GraphEndpoint
    {
        [JsonPropertyName("table")]
        public string Table { get; set; } = "";

        [JsonPropertyName("column")]
        public string Column { get; set; } = "";
    }

    /// <summary>Un arco del grafo: una chiave esterna, dalla tabella che la contiene a quella a cui punta.</summary>
    public class GraphEdge
    {
        [JsonPropertyName("constraint")]
        public string Constraint { get; set; } = "";

        [JsonPropertyName("from")]
        public GraphEndpoint From { get; set; } = new();

        [JsonPropertyName("to")]
        public GraphEndpoint To { get; set; } = new();
    }

    /// <summary>Il grafo delle tabelle (nodi) e delle chiavi esterne (archi).
    /// Serve a trovare i join tra tabelle che non sono collegate direttamente.</summary>
    public class SchemaGraph
    {
        [JsonPropertyName("nodes")]
        public List<GraphNode> Nodes { get; set; } = new();

        [JsonPropertyName("edges")]
        public List<GraphEdge> Edges { get; set; } = new();

        /// <summary>Legge il grafo da un file JSON.</summary>
        public static SchemaGraph Load(string path) =>
            JsonSerializer.Deserialize<SchemaGraph>(File.ReadAllText(path))
            ?? throw new InvalidOperationException("Grafo non valido.");

        /// <summary>True se la tabella (nome DB) è presente nel grafo.</summary>
        public bool HasTable(string table) => Nodes.Any(n => n.Table == table);

        /// <summary>
        /// BFS non orientata da 'start' a 'target'. Restituisce gli archi del cammino
        /// nell'ordine di percorrenza (dalla radice verso il target).
        /// Gli archi self-reference (es. employees.reports_to) sono ignorati.
        /// </summary>
        public List<GraphEdge> ShortestPath(string start, string target)
        {
            if (start == target)
                return new();

            var prev = new Dictionary<string, (string Parent, GraphEdge Edge)>();
            var visited = new HashSet<string> { start };
            var queue = new Queue<string>();
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var e in Edges.Where(e => e.From.Table != e.To.Table))
                {
                    string? next = null;
                    if (e.From.Table == current)
                        next = e.To.Table;
                    else if (e.To.Table == current)
                        next = e.From.Table;
                    if (next is null || !visited.Add(next))
                        continue;

                    prev[next] = (current, e);
                    if (next == target)
                    {
                        var path = new List<GraphEdge>();
                        var node = target;
                        while (node != start)
                        {
                            var (parent, edge) = prev[node];
                            path.Add(edge);
                            node = parent;
                        }
                        path.Reverse();
                        return path;
                    }
                    queue.Enqueue(next);
                }
            }

            throw new ArgumentException(
                $"Nessun percorso nel grafo tra '{start}' e '{target}'."
            );
        }
    }
}
