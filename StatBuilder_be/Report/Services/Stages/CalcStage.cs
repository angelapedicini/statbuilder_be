using System.Globalization;
using NpgsqlTypes;
using StatBuilder_be.Report.Models;

namespace StatBuilder_be.Report.Services.Stages
{
    // ---- CALCOLI riga per riga (usato sia prima che dopo il group by) -------------

    /// <summary>Stadio dei calcoli riga per riga: operazioni aritmetiche, parti di data e arrotondamento.
    /// Ogni calcolo aggiunge una colonna e può usare gli alias dei calcoli precedenti.
    /// Usato sia prima che dopo il group by.</summary>
    public class CalcStage : IQueryStage
    {
        /// <summary>Operazioni aritmetiche e relativo operatore SQL.</summary>
        private static readonly Dictionary<string, string> Operators = new()
        {
            ["add"] = "+",
            ["sub"] = "-",
            ["multiply"] = "*",
            ["divide"] = "/",
        };

        /// <summary>Operazioni che estraggono una parte da una colonna data.</summary>
        private static readonly HashSet<string> DateOps = new()
        {
            "year",
            "month",
            "quarter",
            "day",
            "year_month",
        };

        private readonly List<CalcSpec> _calcs;

        /// <summary>Crea lo stadio con i calcoli da eseguire, nell'ordine indicato.</summary>
        public CalcStage(List<CalcSpec> calcs) => _calcs = calcs;

        /// <summary>Costruisce il SELECT che aggiunge una colonna per ogni calcolo.
        /// Controlla argomenti, tipi e alias duplicati; la divisione per zero dà NULL.</summary>
        public string Build(string? previousCte, QueryContext ctx)
        {
            if (previousCte is null)
                throw new InvalidOperationException("CalcStage non può essere il primo stadio.");

            var sql = $"SELECT * FROM {previousCte}";

            for (int i = 0; i < _calcs.Count; i++)
            {
                var calc = _calcs[i];
                var alias = Sql.ValidAlias(calc.Alias);
                if (ctx.Columns.Contains(alias))
                    throw new ArgumentException($"Alias duplicato: {alias}");

                var op = calc.Op.ToLowerInvariant();
                string expr;
                string type = "number";

                if (DateOps.Contains(op))
                {
                    if (calc.Args.Count != 1)
                        throw new ArgumentException(
                            $"'{op}' richiede esattamente 1 argomento (una colonna data)."
                        );
                    var col = Sql.RequireColumn(ctx, calc.Args[0]);
                    if (ctx.Types[col] != "date")
                        throw new ArgumentException(
                            $"'{op}' richiede una colonna data, '{calc.Args[0]}' non lo è."
                        );

                    if (op == "year_month")
                    {
                        expr = $"to_char({Sql.Q(col)}, 'YYYY-MM')";
                        type = "text";
                    }
                    else
                    {
                        expr = $"EXTRACT({op.ToUpperInvariant()} FROM {Sql.Q(col)})::int";
                    }
                }
                else if (op == "round")
                {
                    if (calc.Args.Count is < 1 or > 2)
                        throw new ArgumentException(
                            "'round' richiede 1 o 2 argomenti: [colonna] oppure [colonna, cifre]."
                        );
                    var operand = ResolveNumeric(calc.Args[0], ctx);
                    int digits = 2;
                    if (
                        calc.Args.Count == 2
                        && (
                            !int.TryParse(
                                calc.Args[1],
                                NumberStyles.Integer,
                                CultureInfo.InvariantCulture,
                                out digits
                            ) || digits is < 0 or > 6
                        )
                    )
                        throw new ArgumentException(
                            "Le cifre di 'round' devono essere un intero tra 0 e 6."
                        );
                    expr = $"ROUND({operand}, {digits})";
                }
                else if (Operators.TryGetValue(op, out var sym))
                {
                    if (calc.Args.Count < 2)
                        throw new ArgumentException(
                            $"Il calcolo '{alias}' richiede almeno 2 argomenti."
                        );
                    if (op is "sub" or "divide" && calc.Args.Count != 2)
                        throw new ArgumentException($"'{op}' richiede esattamente 2 argomenti.");

                    var operands = calc.Args.Select(a => ResolveNumeric(a, ctx)).ToList();
                    if (op == "divide")
                        operands[1] = $"NULLIF({operands[1]}, 0)"; // evita la divisione per zero

                    expr = "(" + string.Join($" {sym} ", operands) + ")";
                }
                else
                {
                    var all = string.Join(", ", Operators.Keys.Concat(DateOps).Append("round"));
                    throw new ArgumentException(
                        $"Operatore sconosciuto: {calc.Op}. Ammessi: {all}"
                    );
                }

                // Ogni calcolo avvolge il precedente, così può usare gli alias dei calcoli prima di lui.
                sql = $"SELECT *, {expr} AS {Sql.Q(alias)} FROM (\n{sql}\n) c{i}";
                ctx.AddColumn(alias, type);
            }

            return sql;
        }

        /// <summary>Trasforma un argomento in un'espressione numerica SQL:
        /// una colonna numerica disponibile (con cast) oppure una costante passata come parametro.</summary>
        private static string ResolveNumeric(string arg, QueryContext ctx)
        {
            var normalized = Sql.Normalize(arg);
            if (ctx.Columns.Contains(normalized))
            {
                if (ctx.Types[normalized] != "number")
                    throw new ArgumentException($"La colonna '{arg}' non è numerica.");
                return $"({Sql.Q(normalized)})::numeric";
            }

            if (
                decimal.TryParse(
                    arg,
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var constant
                )
            )
                return ctx.AddParam(constant, NpgsqlDbType.Numeric);

            throw new ArgumentException(
                $"Argomento '{arg}' non è né una colonna disponibile né un numero. Disponibili: {string.Join(", ", ctx.Columns)}"
            );
        }
    }
}
