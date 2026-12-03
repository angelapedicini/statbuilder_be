using Npgsql;
using StatBuilder_be.Report.Mapping;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services.Stages;

namespace StatBuilder_be.Report.Services
{
    /// <summary>
    /// L'orchestratore del report: traduce la richiesta della LLM, costruisce la lista di stadi,
    /// li collega come CTE, esegue la query e traduce il risultato.
    /// La traduzione in ingresso (RequestTranslator) e in uscita (ResultTranslator)
    /// avviene qui dentro, quindi chi chiama il service non deve occuparsene.
    /// </summary>
    public class PipelineReportingService
    {
        private readonly string _connectionString;
        private readonly SchemaGraph _graph;
        private readonly RequestTranslator _requestTranslator;
        private readonly ResultTranslator _resultTranslator;

        /// <summary>Crea il service leggendo la connection string "Northwind" dalla configurazione.</summary>
        public PipelineReportingService(
            IConfiguration configuration,
            SchemaGraph graph,
            RequestTranslator requestTranslator,
            ResultTranslator resultTranslator
        )
        {
            _connectionString = configuration.GetConnectionString("Northwind")
                ?? throw new InvalidOperationException(
                    "Connection string Northwind non configurata."
                );
            _graph = graph;
            _requestTranslator = requestTranslator;
            _resultTranslator = resultTranslator;
        }

        /// <summary>
        /// Esegue il report: traduce la richiesta costruita dalla LLM, la esegue sul database
        /// e restituisce le righe già tradotte.
        /// </summary>
        /// <param name="request">Pipeline costruita dal modello, non ancora tradotta.</param>
        /// <returns>Righe del risultato, una per dizionario (nome colonna -> valore).</returns>
        public async Task<List<Dictionary<string, object?>>> RunAsync(PipelineRequest request)
        {
            var translated = await _requestTranslator.TranslateAsync(request);
            return await ExecuteAsync(translated);
        }

        /// <summary>
        /// Costruisce le CTE dalla richiesta già tradotta, esegue la query e traduce il risultato.
        /// </summary>
        private async Task<List<Dictionary<string, object?>>> ExecuteAsync(PipelineRequest request)
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();

            var dbColumns = await LoadColumnsAsync(
                connection,
                request.Tables.Select(t => t.Table).Distinct().ToArray()
            );
            var ctx = new QueryContext(_graph, dbColumns);

            // Gli stadi in ordine: join -> calcs -> filters -> group -> postCalcs -> postFilters
            var stages = new List<IQueryStage> { new JoinStage(request.Tables) };
            if (request.Calcs is { Count: > 0 })
                stages.Add(new CalcStage(request.Calcs));
            if (request.Filters is { Count: > 0 })
                stages.Add(new FilterStage(request.Filters));
            if (request.Group is not null)
                stages.Add(new GroupStage(request.Group));
            if (request.PostCalcs is { Count: > 0 })
                stages.Add(new CalcStage(request.PostCalcs));
            if (request.PostFilters is { Count: > 0 })
                stages.Add(new FilterStage(request.PostFilters));

            // Ogni stadio diventa una CTE che legge la precedente
            var ctes = new List<string>();
            string? previous = null;
            for (int i = 0; i < stages.Count; i++)
            {
                var name = $"s{i}";
                ctes.Add($"{name} AS (\n{stages[i].Build(previous, ctx)}\n)");
                previous = name;
            }

            // ORDER BY nel SELECT finale (dentro una CTE l'ordine non è garantito)
            var orderSql = "";
            if (request.OrderBy is { Count: > 0 })
            {
                var parts = new List<string>();
                foreach (var o in request.OrderBy)
                {
                    var col = Sql.RequireColumn(ctx, o.Column);
                    var dir = o.Dir.ToLowerInvariant();
                    if (dir is not ("asc" or "desc"))
                        throw new ArgumentException(
                            $"Direzione di ordinamento non valida: {o.Dir} (asc | desc)."
                        );
                    parts.Add($"{Sql.Q(col)} {dir.ToUpperInvariant()} NULLS LAST");
                }
                orderSql = "\nORDER BY " + string.Join(", ", parts);
            }

            var sql =
                $"WITH {string.Join(",\n", ctes)}\nSELECT * FROM {previous}{orderSql}\nLIMIT @limit;";

            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddRange(ctx.Parameters.ToArray());
            command.Parameters.AddWithValue("limit", Math.Clamp(request.Limit, 1, 10_000));

            var results = new List<Dictionary<string, object?>>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var row = new Dictionary<string, object?>();
                for (int i = 0; i < reader.FieldCount; i++)
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                results.Add(row);
            }
            return _resultTranslator.Translate(results);
        }

        /// <summary>Legge da information_schema il tipo (semplificato in number/text/date/bool)
        /// di ogni colonna delle tabelle indicate. Chiave: (tabella, colonna).</summary>
        private static async Task<Dictionary<(string, string), string>> LoadColumnsAsync(
            NpgsqlConnection connection,
            string[] tables
        )
        {
            var map = new Dictionary<(string, string), string>();
            await using var cmd = new NpgsqlCommand(
                @"SELECT table_name, column_name, data_type
                  FROM information_schema.columns
                  WHERE table_schema = 'public' AND table_name = ANY(@tables)",
                connection
            );
            cmd.Parameters.AddWithValue("tables", tables);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                map[(r.GetString(0), r.GetString(1))] = Sql.Categorize(r.GetString(2));
            return map;
        }
    }
}
