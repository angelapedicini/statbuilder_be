using System.Collections.Concurrent;
using Npgsql;
using StatBuilder_be.Report.Mapping;

namespace StatBuilder_be.Report.Services
{
    /// <summary>Esito della verifica di un valore: il valore canonico se esiste,
    /// altrimenti dei suggerimenti (e, per i campi piccoli, l'elenco completo dei valori).</summary>
    public record LookupMatch(
        string? Canonical,
        IReadOnlyList<string> Suggestions,
        IReadOnlyList<string>? AllValues = null
    );

    /// <summary>Valori reali dei campi categorici (paesi, città, categorie, prodotti...).
    /// I campi sono quelli elencati in "lookups" di northwind_map.json:
    ///   cached = tutti i valori in memoria (bassa cardinalità)
    ///   search = query ILIKE con LIMIT (alta cardinalità)</summary>
    public class LookupService
    {
        private const int MaxCachedValues = 5_000;
        private const int MaxValuesInError = 40;

        private readonly string _connectionString;
        private readonly SchemaMap _map;
        private readonly ConcurrentDictionary<string, Lazy<Task<string[]>>> _cache = new();

        /// <summary>Crea il servizio leggendo la connection string "Northwind" dalla configurazione.</summary>
        public LookupService(IConfiguration configuration, SchemaMap map)
        {
            _connectionString = configuration.GetConnectionString("Northwind")
                ?? throw new InvalidOperationException(
                    "Connection string Northwind non configurata."
                );
            _map = map;
        }

        /// <summary>Nomi DB (tabella, colonna). Null se il campo non è lookuppabile.</summary>
        public LookupMode? GetMode(string table, string column) =>
            _map.Lookups.TryGetValue($"{table}.{column}", out var mode) ? mode : null;

        /// <summary>Carica in cache tutti i campi "cached" (da chiamare all'avvio).</summary>
        public async Task WarmUpAsync()
        {
            var keys = _map
                .Lookups.Where(kv => kv.Value == LookupMode.Cached)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var key in keys)
            {
                var i = key.IndexOf('.');
                await GetCachedAsync(key[..i], key[(i + 1)..]);
            }
        }

        /// <summary>Valori che contengono 'q' (quelli che iniziano per 'q' vengono prima).</summary>
        public async Task<IReadOnlyList<string>> SearchAsync(
            string table,
            string column,
            string? q,
            int limit = 20
        )
        {
            limit = Math.Clamp(limit, 1, 100);
            var mode = GetMode(table, column)
                ?? throw new ArgumentException($"{table}.{column} non è un campo di lookup.");
            q = q?.Trim() ?? "";

            if (mode == LookupMode.Cached)
            {
                var values = await GetCachedAsync(table, column);
                return values
                    .Where(v => q.Length == 0 || v.Contains(q, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(v => v.StartsWith(q, StringComparison.OrdinalIgnoreCase))
                    .ThenBy(v => v, StringComparer.OrdinalIgnoreCase)
                    .Take(limit)
                    .ToList();
            }

            return await QueryContainsAsync(table, column, q, limit);
        }

        /// <summary>Cerca 'value' ignorando maiuscole/minuscole e restituisce la forma canonica del DB.
        /// Se non c'è, restituisce dei suggerimenti.</summary>
        public async Task<LookupMatch> ResolveAsync(string table, string column, string value)
        {
            var mode = GetMode(table, column)
                ?? throw new ArgumentException($"{table}.{column} non è un campo di lookup.");
            value = value.Trim();

            if (mode == LookupMode.Cached)
            {
                var values = await GetCachedAsync(table, column);

                var exact = values.FirstOrDefault(v =>
                    string.Equals(v, value, StringComparison.OrdinalIgnoreCase)
                );
                if (exact is not null)
                    return new LookupMatch(exact, Array.Empty<string>());

                var suggestions = Suggest(values, value);
                var all =
                    suggestions.Count == 0 && values.Length <= MaxValuesInError ? values : null;
                return new LookupMatch(null, suggestions, all);
            }

            // search: prima il match esatto (case-insensitive), poi i suggerimenti "contiene"
            var col = Sql.Q(column);
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();
            await using (
                var cmd = new NpgsqlCommand(
                    $"SELECT {col} FROM {Sql.Q(table)} WHERE lower({col}) = lower(@v) LIMIT 1",
                    connection
                )
            )
            {
                cmd.Parameters.AddWithValue("v", value);
                if (await cmd.ExecuteScalarAsync() is string canonical)
                    return new LookupMatch(canonical, Array.Empty<string>());
            }

            return new LookupMatch(null, await QueryContainsAsync(table, column, value, 5));
        }

        // ---- interni ----------------------------------------------------------------

        /// <summary>Restituisce tutti i valori di un campo "cached", caricandoli una sola volta.
        /// Se il caricamento fallisce non viene tenuto in cache, così la prossima chiamata riprova.</summary>
        private async Task<string[]> GetCachedAsync(string table, string column)
        {
            var key = $"{table}.{column}";
            var lazy = _cache.GetOrAdd(key, _ => new Lazy<Task<string[]>>(() =>
                LoadDistinctAsync(table, column)
            ));
            try
            {
                return await lazy.Value;
            }
            catch
            {
                _cache.TryRemove(key, out _); // non tenere in cache un caricamento fallito
                throw;
            }
        }

        /// <summary>Legge dal DB i valori distinti (non nulli e non vuoti) di una colonna, fino a MaxCachedValues.</summary>
        private async Task<string[]> LoadDistinctAsync(string table, string column)
        {
            var col = Sql.Q(column);
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();
            await using var cmd = new NpgsqlCommand(
                $"SELECT DISTINCT {col} FROM {Sql.Q(table)} "
                    + $"WHERE {col} IS NOT NULL AND {col} <> '' ORDER BY {col} LIMIT {MaxCachedValues}",
                connection
            );
            return (await ReadStringsAsync(cmd)).ToArray();
        }

        /// <summary>Cerca sul DB (ILIKE) i valori che contengono 'q'; quelli che iniziano per 'q' vengono prima.</summary>
        private async Task<IReadOnlyList<string>> QueryContainsAsync(
            string table,
            string column,
            string q,
            int limit
        )
        {
            var col = Sql.Q(column);
            var escaped = EscapeLike(q);

            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();
            await using var cmd = new NpgsqlCommand(
                $"SELECT {col} FROM {Sql.Q(table)} WHERE {col} ILIKE @contains "
                    + $"GROUP BY {col} ORDER BY ({col} ILIKE @prefix) DESC, {col} LIMIT @limit",
                connection
            );
            cmd.Parameters.AddWithValue("contains", $"%{escaped}%");
            cmd.Parameters.AddWithValue("prefix", $"{escaped}%");
            cmd.Parameters.AddWithValue("limit", limit);
            return await ReadStringsAsync(cmd);
        }

        /// <summary>Esegue il comando e restituisce la prima colonna di ogni riga come testo (i NULL sono scartati).</summary>
        private static async Task<List<string>> ReadStringsAsync(NpgsqlCommand cmd)
        {
            var list = new List<string>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                if (!reader.IsDBNull(0))
                    list.Add(reader.GetString(0));
            return list;
        }

        /// <summary>% e _ digitati dall'utente non devono fare da jolly.</summary>
        private static string EscapeLike(string s) =>
            s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

        /// <summary>Prima i valori che contengono (o sono contenuti in) quello scritto,
        /// poi quelli a distanza di Levenshtein piccola.</summary>
        private static List<string> Suggest(string[] values, string value)
        {
            var contains = values
                .Where(x =>
                    x.Length > 0
                    && (
                        x.Contains(value, StringComparison.OrdinalIgnoreCase)
                        || value.Contains(x, StringComparison.OrdinalIgnoreCase)
                    )
                )
                .Take(5)
                .ToList();
            if (contains.Count > 0)
                return contains;

            var lower = value.ToLowerInvariant();
            var maxDistance = Math.Max(2, value.Length / 3);
            return values
                .Select(x => (Value: x, Distance: Levenshtein(x.ToLowerInvariant(), lower)))
                .Where(t => t.Distance <= maxDistance)
                .OrderBy(t => t.Distance)
                .Take(3)
                .Select(t => t.Value)
                .ToList();
        }

        /// <summary>Distanza di Levenshtein: numero minimo di inserimenti, cancellazioni e sostituzioni
        /// per trasformare 'a' in 'b'. Serve a suggerire valori simili a un errore di battitura.</summary>
        private static int Levenshtein(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var curr = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++)
                prev[j] = j;

            for (int i = 1; i <= a.Length; i++)
            {
                curr[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                (prev, curr) = (curr, prev);
            }
            return prev[b.Length];
        }
    }
}
