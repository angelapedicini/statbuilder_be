using StatBuilder_be.Report.Models;

namespace StatBuilder_be.Report.Services.Stages
{
    // ---- JOIN: usa il grafo ------------------------------------------------------

    /// <summary>Primo stadio: seleziona i campi richiesti dalle tabelle e le collega con LEFT JOIN,
    /// trovando il percorso più breve nel grafo a partire dalla prima tabella.</summary>
    public class JoinStage : IQueryStage
    {
        private readonly List<TableSelection> _tables;

        /// <summary>Crea lo stadio con le tabelle (e i campi) da leggere; la prima è la radice dei join.</summary>
        public JoinStage(List<TableSelection> tables) => _tables = tables;

        /// <summary>Controlla tabelle e colonne, costruisce i join e imposta le colonne in uscita
        /// col formato "tabella__colonna".</summary>
        public string Build(string? previousCte, QueryContext ctx)
        {
            if (_tables.Count == 0)
                throw new ArgumentException("Specificare almeno una tabella.");

            foreach (var t in _tables)
            {
                if (!ctx.Graph.HasTable(t.Table))
                    throw new ArgumentException($"Tabella sconosciuta: {t.Table}");
                if (t.Fields.Count == 0)
                    throw new ArgumentException($"Nessun campo richiesto per {t.Table}");
                foreach (var f in t.Fields)
                    if (!ctx.DbColumns.ContainsKey((t.Table, f)))
                        throw new ArgumentException($"Colonna sconosciuta: {t.Table}.{f}");
            }

            var root = _tables[0].Table;
            var aliases = new Dictionary<string, string> { [root] = "t0" };
            var joins = new List<string>();

            foreach (var target in _tables.Skip(1).Select(t => t.Table).Distinct())
            {
                foreach (var edge in ctx.Graph.ShortestPath(root, target))
                {
                    bool fromKnown = aliases.ContainsKey(edge.From.Table);
                    bool toKnown = aliases.ContainsKey(edge.To.Table);
                    if (fromKnown && toKnown)
                        continue;

                    var (known, added) = fromKnown ? (edge.From, edge.To) : (edge.To, edge.From);
                    var alias = $"t{aliases.Count}";
                    aliases[added.Table] = alias;

                    joins.Add(
                        $"LEFT JOIN {Sql.Q(added.Table)} {alias} "
                            + $"ON {alias}.{Sql.Q(added.Column)} = {aliases[known.Table]}.{Sql.Q(known.Column)}"
                    );
                }
            }

            var columns = new List<string>();
            var outCols = new List<(string Name, string Type)>();
            foreach (var sel in _tables)
            {
                foreach (var f in sel.Fields)
                {
                    var outName = $"{sel.Table}__{f}";
                    if (outCols.Any(c => c.Name == outName))
                        continue; // campo richiesto due volte
                    columns.Add($"{aliases[sel.Table]}.{Sql.Q(f)} AS {Sql.Q(outName)}");
                    outCols.Add((outName, ctx.DbColumns[(sel.Table, f)]));
                }
            }

            ctx.SetColumns(outCols);

            return $"SELECT {string.Join(", ", columns)}\n"
                + $"FROM {Sql.Q(root)} t0\n"
                + string.Join("\n", joins);
        }
    }
}
