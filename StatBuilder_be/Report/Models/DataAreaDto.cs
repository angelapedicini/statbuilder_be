namespace StatBuilder_be.Report.Models
{
    /// <summary>Un'area di dati (tabella) con le etichette dei suoi campi, per la UI.</summary>
    public record DataAreaDto(string Label, IReadOnlyList<string> Fields);
}