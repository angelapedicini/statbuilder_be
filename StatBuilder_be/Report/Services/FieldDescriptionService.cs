using StatBuilder_be.Report.Mapping;
using StatBuilder_be.Report.Models;

namespace StatBuilder_be.Report.Services
{
    /// <summary>
    /// Restituisce descrizione e note di tabelle e campi, cercati per nome logico.
    /// I testi vengono da descriptions.json, le etichette per la UI dalla mappa.
    /// </summary>
    public class FieldDescriptionService
    {
        private const int MaxNames = 20;

        private readonly SchemaMap _map;
        private readonly Dictionary<string, DescriptionEntry> _entries = new(
            StringComparer.OrdinalIgnoreCase
        );

        /// <summary>Unisce in un solo dizionario le voci di tabelle e colonne di descriptions.json.</summary>
        public FieldDescriptionService(SchemaMap map, DescriptionsFile file)
        {
            _map = map;

            foreach (var (name, entry) in file.Tables)
                _entries[name] = entry;

            foreach (var (name, entry) in file.Columns)
                _entries[name] = entry;
        }

        /// <summary>Cerca descrizione, note ed etichette dei nomi indicati (al massimo MaxNames).
        /// I nomi inesistenti tornano con Found = false.</summary>
        /// <param name="names">Nomi logici: "tabella" oppure "tabella.campo".</param>
        public IReadOnlyList<FieldDescriptionDto> Describe(IEnumerable<string> names)
        {
            var results = new List<FieldDescriptionDto>();

            foreach (var raw in names.Take(MaxNames))
            {
                var name = raw.Trim();
                var (tableLabel, fieldLabel, found) = FindLabels(name);

                if (!found)
                {
                    results.Add(new FieldDescriptionDto(name, false, null, null, null, null));
                    continue;
                }

                // un campo senza voce nel file resta valido: torna con le sole etichette
                _entries.TryGetValue(name, out var entry);

                results.Add(
                    new FieldDescriptionDto(
                        name,
                        true,
                        tableLabel,
                        fieldLabel,
                        entry?.Description,
                        entry?.Notes
                    )
                );
            }

            return results;
        }

        /// <summary>"suppliers.contactName" -> ("Fornitori", "Nome referente"); "suppliers" -> ("Fornitori", null).</summary>
        private (string? TableLabel, string? FieldLabel, bool Found) FindLabels(string name)
        {
            var parts = name.Split('.');

            if (parts.Length > 2 || !_map.Tables.TryGetValue(parts[0], out var table))
                return (null, null, false);

            if (parts.Length == 1)
                return (table.Label, null, true);

            return table.Columns.TryGetValue(parts[1], out var column) && !column.IsBinary
                ? (table.Label, column.Label, true)
                : (null, null, false);
        }
    }
}
