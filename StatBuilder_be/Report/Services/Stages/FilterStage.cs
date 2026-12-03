using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;
using StatBuilder_be.Report.Services.Stages;

namespace StatBuilder_be.Report.Services.Stages
{
    // ---- FILTRI (WHERE) -------------------------------------------------------------

    /// <summary>Stadio dei filtri: costruisce un WHERE con tutte le condizioni in AND.
    /// Usato sia prima che dopo il group by. I valori passano sempre come parametri SQL.</summary>
    public class FilterStage : IQueryStage
    {
        /// <summary>Operatori di confronto semplici e relativo simbolo SQL.</summary>
        private static readonly Dictionary<string, string> Comparisons = new()
        {
            ["eq"] = "=",
            ["ne"] = "<>",
            ["gt"] = ">",
            ["gte"] = ">=",
            ["lt"] = "<",
            ["lte"] = "<=",
        };

        private readonly List<FilterSpec> _filters;

        /// <summary>Crea lo stadio con i filtri da applicare.</summary>
        public FilterStage(List<FilterSpec> filters) => _filters = filters;

        /// <summary>Costruisce il SELECT con il WHERE. Controlla colonne, operatori e tipi dei valori;
        /// le colonne in uscita sono le stesse dello stadio precedente.</summary>
        public string Build(string? previousCte, QueryContext ctx)
        {
            if (previousCte is null)
                throw new InvalidOperationException("FilterStage non può essere il primo stadio.");

            var conditions = new List<string>();

            foreach (var f in _filters)
            {
                var col = Sql.RequireColumn(ctx, f.Column);
                var type = ctx.Types[col];
                var q = Sql.Q(col);
                var op = f.Op.ToLowerInvariant();

                if (op == "is_null")
                {
                    conditions.Add($"{q} IS NULL");
                    continue;
                }
                if (op == "is_not_null")
                {
                    conditions.Add($"{q} IS NOT NULL");
                    continue;
                }

                if (f.Value is not { } value)
                    throw new ArgumentException(
                        $"Il filtro '{op}' su '{f.Column}' richiede un valore."
                    );

                if (Comparisons.TryGetValue(op, out var sym))
                {
                    conditions.Add($"{q} {sym} {Sql.ToParam(value, type, ctx, f.Column)}");
                }
                else if (op == "like")
                {
                    if (type != "text")
                        throw new ArgumentException(
                            $"'like' è ammesso solo su colonne di testo ('{f.Column}' non lo è)."
                        );
                    conditions.Add($"{q} ILIKE {Sql.ToParam(value, type, ctx, f.Column)}");
                }
                else if (op == "in")
                {
                    if (value.ValueKind != System.Text.Json.JsonValueKind.Array)
                        throw new ArgumentException(
                            $"'in' su '{f.Column}' richiede un array di valori."
                        );
                    var items = value
                        .EnumerateArray()
                        .Select(v => Sql.ToParam(v, type, ctx, f.Column))
                        .ToList();
                    if (items.Count == 0 || items.Count > 200)
                        throw new ArgumentException(
                            $"'in' su '{f.Column}' richiede da 1 a 200 valori."
                        );
                    conditions.Add($"{q} IN ({string.Join(", ", items)})");
                }
                else if (op == "between")
                {
                    if (
                        value.ValueKind != System.Text.Json.JsonValueKind.Array
                        || value.GetArrayLength() != 2
                    )
                        throw new ArgumentException(
                            $"'between' su '{f.Column}' richiede un array di 2 valori."
                        );
                    var items = value
                        .EnumerateArray()
                        .Select(v => Sql.ToParam(v, type, ctx, f.Column))
                        .ToList();
                    conditions.Add($"{q} BETWEEN {items[0]} AND {items[1]}");
                }
                else
                {
                    var all = string.Join(
                        ", ",
                        Comparisons.Keys.Concat(
                            new[] { "like", "in", "between", "is_null", "is_not_null" }
                        )
                    );
                    throw new ArgumentException(
                        $"Operatore di filtro sconosciuto: {f.Op}. Ammessi: {all}"
                    );
                }
            }

            // le colonne non cambiano
            return $"SELECT * FROM {previousCte}\nWHERE {string.Join(" AND ", conditions)}";
        }
    }
}
