using StatBuilder_be.ToolCalling.Models;

namespace StatBuilder_be.ToolCalling.Tools
{
    /// <summary>
    /// Testi fissi delle risposte e helper per i chiarimenti.
    /// Stanno qui perché vengono usati da più tool.
    /// </summary>
    public static class AskMessages
    {
        /// <summary>Testo fisso quando il report non riesce dopo i tentativi.</summary>
        public const string ClarificationText =
            "Non sono riuscito a costruire il report richiesto. "
            + "Puoi riformulare la domanda o specificare meglio quali dati ti servono?";

        /// <summary>Testo fisso quando l'utente chiede una spiegazione ma non c'è nessun report precedente.</summary>
        public const string NothingToExplainText =
            "Non c'è ancora nessun report da spiegare. "
            + "Chiedimi prima dei dati e poi potrò spiegarti come li ho ottenuti.";

        /// <summary>Testo fisso quando nessuna delle tabelle o dei campi richiesti ha una descrizione.</summary>
        public const string NoFieldsFoundText =
            "Non ho trovato descrizioni per i campi o le tabelle indicati. "
            + "Prova a chiedermi quali dati sono disponibili.";

        /// <summary>Testo fisso per le domande che non riguardano i dati.</summary>
        public const string OutOfScopeText =
            "Posso rispondere solo a domande sui dati aziendali (clienti, ordini, prodotti, fornitori, dipendenti). "
            + "Prova a chiedermi un report, oppure chiedimi quali dati sono disponibili.";

        /// <summary>Risposta con cui si chiede all'utente di riformulare la domanda.</summary>
        public static AskResponse Clarification(string question, string text) =>
            new()
            {
                UserText = question,
                Kind = ToolCatalog.ClarificationKind,
                LlmText = text,
                Data = null,
            };
    }
}
