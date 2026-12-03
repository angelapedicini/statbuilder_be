namespace StatBuilder_be.ToolCalling.Models
{
    /// <summary>
    /// Risposta restituita dall'endpoint dopo il tool calling.
    /// La forma è sempre la stessa; ciò che cambia è il contenuto di <see cref="Data"/>,
    /// che dipende dal tool scelto (vedi <see cref="Kind"/>).
    /// report            -> <see cref="ReportData"/>
    /// overview          -> IReadOnlyList&lt;DataAreaDto&gt;
    /// fieldDescriptions -> IReadOnlyList&lt;FieldDescriptionDto&gt;
    /// explanation       -> null (LlmText contiene la spiegazione)
    /// outOfScope        -> null (LlmText è il testo fisso per le domande fuori ambito)
    /// clarification     -> null (il report non è riuscito: LlmText chiede chiarimenti all'utente)
    /// </summary>
    public class AskResponse
    {
        /// <summary>Domanda originale dell'utente.</summary>
        public string UserText { get; set; } = "";

        /// <summary>
        /// Tipo di risposta (vedi costanti in <see cref="ToolCatalog"/>).
        /// Il frontend lo usa per sapere come interpretare <see cref="Data"/>.
        /// </summary>
        public string Kind { get; set; } = "";

        /// <summary>Testo per l'utente: scritto dal modello, o fisso per i chiarimenti.</summary>
        public string LlmText { get; set; } = "";

        /// <summary>Dati specifici del tool scelto. Il tipo dipende da <see cref="Kind"/>.</summary>
        public object? Data { get; set; }
    }
}
