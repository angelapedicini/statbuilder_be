using StatBuilder_be.Report.Models;

namespace StatBuilder_be.ToolCalling.Models
{
    /// <summary>
    /// Corpo della richiesta a /api/ask.
    /// </summary>
    /// <param name="Question">Domanda dell'utente.</param>
    /// <param name="Context">
    /// Report precedenti della sessione (opzionale), dal più vecchio al più recente.
    /// Danno al modello il contesto minimo per domande di seguito ("aggiungi...", "solo per...").
    /// </param>
    public record AskRequest(string Question, IReadOnlyList<ContextItem>? Context = null);

    /// <summary>
    /// Un report precedente: la domanda fatta e la richiesta di report che ne è derivata.
    /// Le righe dei dati non vengono inviate.
    /// </summary>
    public record ContextItem(string Message, PipelineRequest Request);
}