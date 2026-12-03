using System.Globalization;
using System.Text.Json;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;

namespace StatBuilder_be.Report.Mapping
{
    /// <summary>Traduce una richiesta scritta coi nomi logici (quelli dell'LLM)
    /// in una richiesta coi nomi del database, pronta per la pipeline.
    /// La struttura resta identica: cambiano solo i nomi (e i valori dei campi di lookup
    /// vengono portati alla forma canonica del DB).</summary>
    public class RequestTranslator
    {
        private readonly SchemaMap _map;
        private readonly LookupService _lookups;

        /// <summary>Crea il traduttore con la mappa dello schema e il servizio dei valori di lookup.</summary>
        public RequestTranslator(SchemaMap map, LookupService lookups)
        {
            _map = map;
            _lookups = lookups;
        }

        /// <summary>Cosa è stato definito finora nella richiesta: serve a dare errori chiari
        /// (alias di calcoli e aggregazioni, tabelle e campi selezionati).</summary>
        private class State
        {
            public HashSet<string> Aliases { get; } = new(); // alias di calcoli e aggregazioni
            public HashSet<string> SelectedTables { get; } = new(); // tabelle in 'tables' (nome DB)
            public HashSet<string> SelectedFields { get; } = new(); // campi in 'fields' ("orders.order_date")
        }

        /// <summary>Traduce l'intera richiesta, stadio per stadio.
        /// Lancia ArgumentException (con un messaggio leggibile dal modello) se un nome non esiste
        /// o un riferimento non è valido.</summary>
        /// <param name="request">Richiesta coi nomi logici, come l'ha scritta il modello.</param>
        /// <returns>La stessa richiesta coi nomi del database.</returns>
        public async Task<PipelineRequest> TranslateAsync(PipelineRequest request)
        {
            var state = new State();

            // Stesso ordine della pipeline: ogni stadio può usare ciò che è stato definito prima.
            var tables = TranslateTables(request.Tables, state);
            var calcs = TranslateCalcs(request.Calcs, state);
            var filters = await TranslateFiltersAsync(request.Filters, state);
            var group = TranslateGroup(request.Group, state);
            var postCalcs = TranslateCalcs(request.PostCalcs, state);
            var postFilters = await TranslateFiltersAsync(request.PostFilters, state);
            var orderBy = TranslateOrderBy(request.OrderBy, state);

            return new PipelineRequest(
                tables,
                calcs,
                filters,
                group,
                postCalcs,
                postFilters,
                orderBy,
                request.Limit
            );
        }

        // ---- Tabelle e campi ------------------------------------------------------

        /// <summary>Traduce le tabelle e i campi selezionati e li registra nello stato,
        /// così gli stadi successivi possono controllare i riferimenti.</summary>
        private List<TableSelection> TranslateTables(List<TableSelection>? tables, State state)
        {
            if (tables is null || tables.Count == 0)
                throw new ArgumentException("Specificare almeno una tabella.");

            var result = new List<TableSelection>();
            foreach (var t in tables)
            {
                var table = FindTable(t.Table);
                state.SelectedTables.Add(table.DbName);

                var fields = new List<string>();
                foreach (var f in t.Fields ?? new List<string>())
                {
                    var column = FindColumn(table, f);
                    state.SelectedFields.Add($"{table.DbName}.{column.DbName}");
                    fields.Add(column.DbName);
                }

                result.Add(new TableSelection(table.DbName, fields));
            }
            return result;
        }

        // ---- Calcoli (usato sia prima che dopo il group) ----------------------------

        /// <summary>Traduce i calcoli riga per riga (operazioni e argomenti) e registra gli alias.
        /// Usato sia prima che dopo il group. Restituisce null se non ci sono calcoli.</summary>
        private List<CalcSpec>? TranslateCalcs(List<CalcSpec>? calcs, State state)
        {
            if (calcs is null || calcs.Count == 0)
                return null;

            var result = new List<CalcSpec>();
            foreach (var c in calcs)
            {
                if (string.IsNullOrWhiteSpace(c.Alias))
                    throw new ArgumentException(
                        "Ogni calcolo deve avere un 'alias' (es. totale_riga)."
                    );

                var op = FindOp(_map.CalcOps, c.Op, "Calcolo");
                var args = (c.Args ?? new List<string>())
                    .Select(a => ResolveRef(a, state, allowNumber: true))
                    .ToList();

                result.Add(new CalcSpec(c.Alias, op, args));
                state.Aliases.Add(c.Alias); // dopo gli argomenti: un calcolo non può usare sé stesso
            }
            return result;
        }

        // ---- Filtri (usato sia prima che dopo il group) -----------------------------

        /// <summary>Traduce i filtri (colonna, operatore e, per i campi di lookup, valore canonico).
        /// Usato sia prima che dopo il group. Restituisce null se non ci sono filtri.</summary>
        private async Task<List<FilterSpec>?> TranslateFiltersAsync(
            List<FilterSpec>? filters,
            State state
        )
        {
            if (filters is null || filters.Count == 0)
                return null;

            var result = new List<FilterSpec>();
            foreach (var f in filters)
            {
                var column = ResolveRef(f.Column, state, allowNumber: false);
                var op = FindOp(_map.FilterOps, f.Op, "Filtro");
                var value = await NormalizeLookupValueAsync(column, op, f.Value);
                result.Add(new FilterSpec(column, op, value));
            }
            return result;
        }

        /// <summary>Per eq/ne/in su un campo di lookup sostituisce il valore col canonico del DB
        /// ("germany" -> "Germany"); se non esiste lancia un errore con suggerimenti.
        /// Negli altri casi il valore resta com'è.</summary>
        private async Task<JsonElement?> NormalizeLookupValueAsync(
            string column,
            string op,
            JsonElement? value
        )
        {
            if (op is not ("eq" or "ne" or "in") || value is not { } v)
                return value;

            var dot = column.IndexOf('.');
            if (dot < 0)
                return value; // alias, non un campo reale
            var table = column[..dot];
            var col = column[(dot + 1)..];
            if (_lookups.GetMode(table, col) is null)
                return value;

            if (op == "in")
            {
                if (v.ValueKind != JsonValueKind.Array)
                    return value; // l'errore lo darà la pipeline
                var items = new List<string>();
                foreach (var item in v.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String)
                        return value;
                    items.Add(await ResolveOrThrowAsync(table, col, item.GetString()!));
                }
                return JsonSerializer.SerializeToElement(items);
            }

            if (v.ValueKind != JsonValueKind.String)
                return value;
            return JsonSerializer.SerializeToElement(
                await ResolveOrThrowAsync(table, col, v.GetString()!)
            );
        }

        /// <summary>Restituisce il valore canonico di un campo di lookup.
        /// Se il valore non esiste lancia un ArgumentException con suggerimenti o con l'elenco dei valori disponibili.</summary>
        private async Task<string> ResolveOrThrowAsync(string table, string col, string value)
        {
            var match = await _lookups.ResolveAsync(table, col, value);
            if (match.Canonical is not null)
                return match.Canonical;

            var t = _map.Tables.Values.First(x => x.DbName == table);
            var c = t.Columns.Values.First(x => x.DbName == col);

            var msg = $"Valore '{value}' non trovato per {t.Property}.{c.Property}.";
            if (match.Suggestions.Count > 0)
                msg += $" Forse intendevi: {string.Join(", ", match.Suggestions)}.";
            else if (match.AllValues is not null)
                msg += $" Valori disponibili: {string.Join(", ", match.AllValues)}.";
            throw new ArgumentException(msg);
        }

        // ---- Group by -----------------------------------------------------------

        /// <summary>Traduce il group by (colonne e aggregazioni) e registra gli alias delle aggregazioni,
        /// che saranno usabili solo dagli stadi successivi. Restituisce null se non c'è group.</summary>
        private GroupSpec? TranslateGroup(GroupSpec? group, State state)
        {
            if (group is null)
                return null;

            var by = (group.By ?? new List<string>())
                .Select(b => ResolveRef(b, state, allowNumber: false))
                .ToList();

            var aggregations = new List<AggSpec>();
            foreach (var a in group.Aggregations ?? new List<AggSpec>())
            {
                if (string.IsNullOrWhiteSpace(a.Alias))
                    throw new ArgumentException(
                        "Ogni aggregazione deve avere un 'alias' (es. fatturato_totale)."
                    );

                var func = FindOp(_map.AggregationOps, a.Func, "Aggregazione");
                var column =
                    a.Column?.Trim() == "*" ? "*" : ResolveRef(a.Column, state, allowNumber: false);
                aggregations.Add(new AggSpec(func, column, a.Alias));
            }

            // gli alias delle aggregazioni sono usabili solo dagli stadi successivi
            foreach (var a in aggregations)
                state.Aliases.Add(a.Alias!);

            return new GroupSpec(by, aggregations);
        }

        // ---- Ordinamento ------------------------------------------------------------

        /// <summary>Traduce l'ordinamento (colonne e direzione). Restituisce null se non c'è.</summary>
        private List<OrderSpec>? TranslateOrderBy(List<OrderSpec>? orderBy, State state)
        {
            if (orderBy is null || orderBy.Count == 0)
                return null;

            var result = new List<OrderSpec>();
            foreach (var o in orderBy)
            {
                var column = ResolveRef(o.Column, state, allowNumber: false);
                var dir = FindOp(_map.SortOps, o.Dir, "Direzione di ordinamento");
                result.Add(new OrderSpec(column, dir));
            }
            return result;
        }

        // ---- Ricerche ------------------------------------------------------------

        /// <summary>Cerca una tabella per nome logico. Se non esiste elenca quelle disponibili.</summary>
        private TableMap FindTable(string? name)
        {
            if (name is not null && _map.Tables.TryGetValue(name.Trim(), out var table))
                return table;

            throw new ArgumentException(
                $"Tabella sconosciuta: '{name}'. Tabelle disponibili: "
                    + $"{string.Join(", ", _map.Tables.Values.Select(t => t.Property))}."
            );
        }

        /// <summary>Cerca una colonna di una tabella per nome logico. Se non esiste elenca quelle disponibili.</summary>
        private static ColumnMap FindColumn(TableMap table, string? name)
        {
            if (name is not null && table.Columns.TryGetValue(name.Trim(), out var column))
                return column;

            throw new ArgumentException(
                $"Campo sconosciuto: '{table.Property}.{name}'. Campi di {table.Property}: "
                    + $"{string.Join(", ", table.Columns.Values.Select(c => c.Property))}."
            );
        }

        /// <summary>Cerca un'operazione (calcolo, filtro, aggregazione, ordinamento) e ne restituisce
        /// il nome tecnico. Se non esiste elenca quelle disponibili.</summary>
        /// <param name="what">Come chiamare l'operazione nel messaggio di errore (es. "Filtro").</param>
        private static string FindOp(OperationSet set, string? name, string what)
        {
            var op = set.Find(name);
            if (op is not null)
                return op;

            throw new ArgumentException(
                $"{what} sconosciuto: '{name}'. Disponibili: {string.Join(", ", set.Names)}."
            );
        }

        /// <summary>Traduce un riferimento a un campo.
        /// "orders.orderDate" -> "orders.order_date"; un alias già definito resta com'è;
        /// un numero (solo nei calcoli) resta com'è.</summary>
        private string ResolveRef(string? reference, State state, bool allowNumber)
        {
            if (string.IsNullOrWhiteSpace(reference))
                throw new ArgumentException("Manca il nome di un campo.");

            reference = reference.Trim();

            if (
                allowNumber
                && decimal.TryParse(
                    reference,
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out _
                )
            )
                return reference;

            var dot = reference.IndexOf('.');
            if (dot < 0)
            {
                if (state.Aliases.Contains(reference))
                    return reference;

                var known = state.Aliases.Count == 0 ? "nessuno" : string.Join(", ", state.Aliases);
                throw new ArgumentException(
                    $"'{reference}' non è valido: usa 'tabella.campo' (es. orders.orderDate) "
                        + $"oppure un alias già definito. Alias definiti finora: {known}."
                );
            }

            var table = FindTable(reference[..dot]);
            var column = FindColumn(table, reference[(dot + 1)..]);

            if (!state.SelectedTables.Contains(table.DbName))
                throw new ArgumentException(
                    $"La tabella '{table.Property}' non è in 'tables': aggiungila con i campi che servono."
                );

            var key = $"{table.DbName}.{column.DbName}";
            if (!state.SelectedFields.Contains(key))
                throw new ArgumentException(
                    $"Il campo '{table.Property}.{column.Property}' non è stato selezionato: "
                        + $"aggiungi '{column.Property}' ai 'fields' di '{table.Property}'."
                );

            return key;
        }
    }
}
