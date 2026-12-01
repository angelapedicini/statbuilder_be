using StatBuilder_be.Report.Models;

namespace StatBuilder_be.ToolCalling.Models
{
    /// <summary>
    /// Contenuto di <see cref="AskResponse.Data"/> per il tool di report:
    /// la richiesta costruita dal modello e la risposta del service che l'ha eseguita.
    /// </summary>
    /// <param name="Request">Pipeline costruita dal modello e data in pasto al service.</param>
    /// <param name="Result">Righe prodotte dall'esecuzione della pipeline.</param>
    public record ReportData(
        PipelineRequest Request,
        List<Dictionary<string, object?>> Result);
}