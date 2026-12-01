namespace StatBuilder_be.ToolCalling
{
    /// <summary>
    /// Elenco dei tool usabili dal modello: nome, descrizione e Kind di ciascuno.
    /// Nome e descrizione vengono passati ad AIFunctionFactory.Create e richiamati nel prompt.
    /// Il Kind è il valore che finisce in AskResponse.Kind e che il frontend legge.
    /// Per ogni nuovo tool si aggiunge qui un gruppo Name / Description / Kind.
    /// </summary>
    public static class ToolCatalog
    {
        // Costruisce ed esegue un report sui dati
        public const string BuildReportName = "build_report_request";
        public const string BuildReportDescription =
            "Costruisce la richiesta di report da eseguire sul database per rispondere alla richiesta dell'utente. " +
            "Usalo quando l'utente chiede un report, un elenco, un totale o un'analisi sui dati. " +
            "Se restituisce un errore, correggi la richiesta secondo l'errore e richiama il tool.";
        public const string BuildReportKind = "report";

        // Mostra una panoramica dei dati disponibili
        public const string DataOverviewName = "get_data_overview";
        public const string DataOverviewDescription =
        "Mostra una panoramica dei dati disponibili: le aree e i campi di cui si può parlare. " +
        "Usalo SOLO quando l'utente chiede esplicitamente quali dati ci sono o cosa può chiedere. " +
        "Non usarlo per richieste di report né come risposta a domande che non riguardano i dati.";
        public const string DataOverviewKind = "overview";

        // Non è un tool: è il Kind della risposta quando il report fallisce dopo i tentativi
        // e si chiedono chiarimenti all'utente.
        public const string ClarificationKind = "clarification";

        // Spiega un report già eseguito
        public const string ExplainReportName = "explain_report";
        public const string ExplainReportDescription =
            "Spiega all'utente come è stato costruito un report precedente: tabelle, campi, calcoli, filtri e raggruppamenti scelti. " +
            "Usalo quando l'utente chiede perché o come è stato ottenuto un risultato già mostrato. " +
            "Non usarlo per chiedere dati nuovi o modificare il report.";
        public const string ExplainReportKind = "explanation";

        // Domanda fuori ambito: nessun tool può rispondere
        public const string OutOfScopeName = "out_of_scope";
        public const string OutOfScopeDescription =
            "Usalo quando la domanda non riguarda i dati aziendali del catalogo " +
            "(es. meteo, notizie, domande generiche, conversazione) e nessun'altra funzione può rispondere.";
        public const string OutOfScopeKind = "outOfScope";
    }
}