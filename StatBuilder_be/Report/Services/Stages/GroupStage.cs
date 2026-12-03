using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;
using StatBuilder_be.Report.Services.Stages;

namespace StatBuilder_be.Report.Services.Stages
{
    // ---- GROUP BY + aggregazioni ----------------------------------------------------

    /// <summary>Stadio di raggruppamento: GROUP BY sulle colonne 'by' e funzioni di aggregazione.
    /// Dopo questo stadio restano disponibili solo le colonne 'by' e gli alias delle aggregazioni.</summary>
    public class GroupStage : IQueryStage
    {
        /// <summary>Funzioni di aggregazione ammesse.</summary>
        private static readonly HashSet<string> Funcs = new()
        {
            "count",
            "count_distinct",
            "sum",
            "avg",
            "min",
            "max",
        };

        private readonly GroupSpec _group;

        /// <summary>Crea lo stadio con la specifica del group.</summary>
        public GroupStage(GroupSpec group) => _group = group;

        /// <summary>Costruisce il SELECT con GROUP BY e aggregazioni. Controlla funzioni, tipi e alias duplicati
        /// e sostituisce le colonne disponibili con quelle in uscita dal group.</summary>
        public string Build(string? previousCte, QueryContext ctx)
        {
            if (previousCte is null)
                throw new InvalidOperationException("GroupStage non può essere il primo stadio.");

            // 'by' e 'aggregations' sono facoltativi: un group può avere solo aggregazioni
            // (statistica complessiva) oppure solo colonne 'by'.
            var by = _group.By ?? new List<string>();
            var aggregations = _group.Aggregations ?? new List<AggSpec>();

            if (by.Count == 0 && aggregations.Count == 0)
                throw new ArgumentException(
                    "Group: specificare almeno una colonna 'by' o una aggregazione."
                );

            var byCols = by.Select(b => Sql.RequireColumn(ctx, b)).ToList();
            var select = byCols.Select(Sql.Q).ToList();
            var outCols = byCols.Select(b => (Name: b, Type: ctx.Types[b])).ToList();

            foreach (var agg in aggregations)
            {
                var func = agg.Func.ToLowerInvariant();
                if (!Funcs.Contains(func))
                    throw new ArgumentException(
                        $"Aggregazione sconosciuta: {agg.Func}. Ammesse: {string.Join(", ", Funcs)}"
                    );

                string target;
                string srcType = "number";
                if (agg.Column == "*")
                {
                    if (func != "count")
                        throw new ArgumentException("'*' è ammesso solo con count.");
                    target = "*";
                }
                else
                {
                    var col = Sql.RequireColumn(ctx, agg.Column);
                    target = Sql.Q(col);
                    srcType = ctx.Types[col];
                }

                if (func is "sum" or "avg" && srcType != "number")
                    throw new ArgumentException(
                        $"'{func}' richiede una colonna numerica ('{agg.Column}' non lo è)."
                    );

                var alias = Sql.ValidAlias(
                    agg.Alias ?? $"{func}_{(agg.Column == "*" ? "all" : Sql.Normalize(agg.Column))}"
                );
                if (outCols.Any(c => c.Name == alias))
                    throw new ArgumentException($"Alias duplicato: {alias}");

                var expr =
                    func == "count_distinct"
                        ? $"COUNT(DISTINCT {target})"
                        : $"{func.ToUpperInvariant()}({target})";

                select.Add($"{expr} AS {Sql.Q(alias)}");
                outCols.Add((alias, func is "min" or "max" ? srcType : "number"));
            }

            ctx.SetColumns(outCols);

            var sql = $"SELECT {string.Join(", ", select)}\nFROM {previousCte}";
            if (byCols.Count > 0)
                sql += $"\nGROUP BY {string.Join(", ", byCols.Select(Sql.Q))}";
            return sql;
        }
    }
}
