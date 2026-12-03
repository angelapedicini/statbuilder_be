using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using NpgsqlTypes;

namespace StatBuilder_be.Report.Services
{
    /// <summary>Funzioni di supporto per costruire SQL in sicurezza:
    /// quoting degli identificatori, validazione degli alias, controllo delle colonne
    /// e conversione dei valori JSON in parametri tipizzati.</summary>
    internal static class Sql
    {
        private static readonly Regex IdentRegex = new("^[a-z_][a-z0-9_]*$", RegexOptions.Compiled);

        /// <summary>Racchiude un identificatore tra virgolette doppie, raddoppiando quelle interne.</summary>
        public static string Q(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

        /// <summary>"order_details.quantity" -> "order_details__quantity"</summary>
        public static string Normalize(string column) => column.Trim().Replace(".", "__");

        /// <summary>Controlla che l'alias sia un identificatore sicuro (a-z, 0-9, _) e lo restituisce.</summary>
        public static string ValidAlias(string alias)
        {
            if (!IdentRegex.IsMatch(alias))
                throw new ArgumentException($"Alias non valido: '{alias}' (ammessi a-z, 0-9, _).");
            return alias;
        }

        /// <summary>Controlla che la colonna sia disponibile nello stadio corrente
        /// e ne restituisce il nome normalizzato.</summary>
        public static string RequireColumn(QueryContext ctx, string column)
        {
            var n = Normalize(column);
            if (!ctx.Columns.Contains(n))
                throw new ArgumentException(
                    $"Colonna '{column}' non disponibile in questo stadio. Disponibili: {string.Join(", ", ctx.Columns)}"
                );
            return n;
        }

        /// <summary>Categoria semplificata del tipo Postgres.</summary>
        public static string Categorize(string dataType) =>
            dataType switch
            {
                "smallint"
                or "integer"
                or "bigint"
                or "numeric"
                or "decimal"
                or "real"
                or "double precision" => "number",
                "date" or "timestamp without time zone" or "timestamp with time zone" => "date",
                "boolean" => "bool",
                _ => "text",
            };

        /// <summary>Trasforma un valore JSON in parametro Npgsql tipizzato in base al tipo della colonna.</summary>
        public static string ToParam(JsonElement v, string type, QueryContext ctx, string column)
        {
            switch (type)
            {
                case "number":
                    if (v.ValueKind == JsonValueKind.Number)
                        return ctx.AddParam(v.GetDecimal(), NpgsqlDbType.Numeric);
                    if (
                        v.ValueKind == JsonValueKind.String
                        && decimal.TryParse(
                            v.GetString(),
                            NumberStyles.Number,
                            CultureInfo.InvariantCulture,
                            out var d
                        )
                    )
                        return ctx.AddParam(d, NpgsqlDbType.Numeric);
                    break;

                case "date":
                    if (
                        v.ValueKind == JsonValueKind.String
                        && DateTime.TryParse(
                            v.GetString(),
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.None,
                            out var dt
                        )
                    )
                        return ctx.AddParam(dt, NpgsqlDbType.Date);
                    break;

                case "bool":
                    if (v.ValueKind is JsonValueKind.True or JsonValueKind.False)
                        return ctx.AddParam(v.GetBoolean(), NpgsqlDbType.Boolean);
                    break;

                default: // text
                    if (v.ValueKind == JsonValueKind.String)
                        return ctx.AddParam(v.GetString()!, NpgsqlDbType.Text);
                    break;
            }

            throw new ArgumentException(
                $"Valore non valido per la colonna '{column}' (tipo {type})."
            );
        }
    }
}
