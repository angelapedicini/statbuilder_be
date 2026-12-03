using System.Text.Json;

namespace StatBuilder_be.Report.Models
{
    /// <summary>Risposta del tool describe_fields per un singolo nome.
    /// Name è il nome logico (per i log e i test); alla UI servono le etichette.</summary>
    /// <param name="Name">Nome logico richiesto (tabella o tabella.campo).</param>
    /// <param name="Found">True se il nome esiste nella mappa.</param>
    /// <param name="TableLabel">Etichetta della tabella (es. "Fornitori").</param>
    /// <param name="FieldLabel">Etichetta del campo (es. "Nome referente"); vuota se si è chiesta la tabella.</param>
    /// <param name="Description">Descrizione da descriptions.json, se presente.</param>
    /// <param name="Notes">Note d'uso da descriptions.json, se presenti.</param>
    public record FieldDescriptionDto(
        string Name,
        bool Found,
        string? TableLabel,
        string? FieldLabel,
        string? Description,
        string? Notes
    );

    /// <summary>Una voce di descriptions.json (tabella o colonna).</summary>
    public class DescriptionEntry
    {
        public string? Description { get; set; }
        public string? Notes { get; set; }
    }

    /// <summary>Contenuto di descriptions.json. La chiave "_note" viene ignorata.</summary>
    public class DescriptionsFile
    {
        public Dictionary<string, DescriptionEntry> Tables { get; set; } = new();
        public Dictionary<string, DescriptionEntry> Columns { get; set; } = new();

        public static DescriptionsFile Load(string path)
        {
            var json = File.ReadAllText(path);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return JsonSerializer.Deserialize<DescriptionsFile>(json, options)
                ?? new DescriptionsFile();
        }
    }
}
