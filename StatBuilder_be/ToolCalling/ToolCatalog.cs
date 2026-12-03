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
        // ---------- Report: costruisce ed esegue un report sui dati ----------

        /// <summary>Nome del tool che costruisce ed esegue un report sui dati.</summary>
        public const string BuildReportName = "build_report_request";

        /// <summary>Descrizione del tool di report, letta dal modello per scegliere quando usarlo.</summary>
        public const string BuildReportDescription =
            "Costruisce la richiesta di report da eseguire sul database per rispondere alla richiesta dell'utente. "
            + "Usalo quando l'utente chiede un report, un elenco, un totale o un'analisi sui dati. "
            + "Non usarlo se l'utente chiede cosa contiene o cosa significa un campo o una tabella. "
            + "Se restituisce un errore, correggi la richiesta secondo l'errore e richiama il tool.";

        /// <summary>Kind della risposta del tool di report; Data contiene un ReportData.</summary>
        public const string BuildReportKind = "report";

        // ---------- Overview: panoramica dei dati disponibili ----------

        /// <summary>Nome del tool che mostra una panoramica dei dati disponibili.</summary>
        public const string DataOverviewName = "get_data_overview";

        /// <summary>Descrizione del tool di overview, letta dal modello per scegliere quando usarlo.</summary>
        public const string DataOverviewDescription =
            "Mostra una panoramica dei dati disponibili: le aree e i campi di cui si può parlare. "
            + "Usalo SOLO quando l'utente chiede esplicitamente quali dati ci sono o cosa può chiedere. "
            + "Non usarlo per richieste di report né come risposta a domande che non riguardano i dati.";

        /// <summary>Kind della risposta del tool di overview; Data contiene l'elenco delle aree di dati.</summary>
        public const string DataOverviewKind = "overview";

        // ---------- Descrizione di tabelle e campi ----------

        /// <summary>Nome del tool che descrive cosa contengono e come si usano tabelle e campi.</summary>
        public const string FieldDescriptionName = "describe_fields";

        /// <summary>Descrizione del tool di descrizione campi, letta dal modello per scegliere quando usarlo.</summary>
        public const string FieldDescriptionDescription =
            "Spiega cosa contengono e come si usano specifiche tabelle o campi, dati i loro nomi logici. "
            + "Usalo quando l'utente chiede cosa significa o cosa contiene un campo o una tabella (es. 'cosa c'è in freight?'), "
            + "anche quando elenca i campi con la tabella tra parentesi (es. 'Cosa contengono questi campi: Indirizzo (Clienti)'). "
            + "Vale anche per richieste come 'descrivimi X e Y' o 'cosa sono X e Y'. "
            + "Non usarlo per elencare tutti i dati disponibili (per quello c'è get_data_overview) né per richieste di report.";

        /// <summary>Kind della risposta del tool di descrizione campi; Data contiene le descrizioni trovate.</summary>
        public const string FieldDescriptionKind = "fieldDescriptions";

        // ---------- Chiarimenti ----------

        /// <summary>
        /// Non è un tool: è il Kind della risposta quando il report fallisce dopo i tentativi
        /// (o non c'è niente da spiegare) e si chiedono chiarimenti all'utente. Data è null.
        /// </summary>
        public const string ClarificationKind = "clarification";

        // ---------- Spiegazione di un report precedente ----------

        /// <summary>Nome del tool che spiega come è stato costruito un report già eseguito.</summary>
        public const string ExplainReportName = "explain_report";

        /// <summary>Descrizione del tool di spiegazione, letta dal modello per scegliere quando usarlo.</summary>
        public const string ExplainReportDescription =
            "Spiega all'utente come è stato costruito un report precedente: tabelle, campi, calcoli, filtri e raggruppamenti scelti. "
            + "Usalo quando l'utente chiede perché o come è stato ottenuto un risultato già mostrato. "
            + "Non usarlo per chiedere dati nuovi o modificare il report.";

        /// <summary>Kind della risposta del tool di spiegazione; Data è null, la spiegazione è in LlmText.</summary>
        public const string ExplainReportKind = "explanation";

        // ---------- Fuori ambito ----------

        /// <summary>Nome del tool per le domande fuori ambito, a cui nessun altro tool può rispondere.</summary>
        public const string OutOfScopeName = "out_of_scope";

        /// <summary>Descrizione del tool fuori ambito, letta dal modello per scegliere quando usarlo.</summary>
        public const string OutOfScopeDescription =
            "Usalo quando la domanda non riguarda i dati aziendali del catalogo "
            + "(es. meteo, notizie, domande generiche, conversazione) e nessun'altra funzione può rispondere.";

        /// <summary>Kind della risposta del tool fuori ambito; Data è null, LlmText è il testo fisso.</summary>
        public const string OutOfScopeKind = "outOfScope";
    }
}
