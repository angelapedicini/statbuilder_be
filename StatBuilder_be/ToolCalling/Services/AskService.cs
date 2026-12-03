using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;
using StatBuilder_be.ToolCalling.Models;

namespace StatBuilder_be.ToolCalling.Services
{
    /// <summary>
    /// Punto d'incontro tra l'applicazione e il modello (LLM).
    /// Invia al modello prompt, contesto e domanda dell'utente; il modello sceglie e chiama uno dei tool,
    /// e ogni tool esegue il proprio lavoro (report, overview, descrizioni, spiegazione, fuori ambito) e salva il risultato.
    /// I tool fermano il loop con Terminate, quindi il risultato non torna mai al modello:
    /// nessun token sprecato e nessun rischio che i dati vengano modificati.
    /// Se il report fallisce per un errore di validazione, l'errore viene rimandato al modello
    /// perché corregga la richiesta, fino a un massimo di tentativi; poi si chiedono chiarimenti all'utente.
    /// </summary>
    public class AskService
    {
        // =====================================================================
        // COSTANTI
        // =====================================================================

        /// <summary>Numero massimo di tentativi per costruire il report (il primo incluso).</summary>
        private const int MaxAttempts = 2;

        /// <summary>Quanti report precedenti al massimo vengono passati al modello.</summary>
        private const int MaxContextItems = 3;

        /// <summary>Testo fisso quando il report non riesce dopo i tentativi.</summary>
        private const string ClarificationText =
            "Non sono riuscito a costruire il report richiesto. "
            + "Puoi riformulare la domanda o specificare meglio quali dati ti servono?";

        /// <summary>Testo fisso quando l'utente chiede una spiegazione ma non c'è nessun report precedente.</summary>
        private const string NothingToExplainText =
            "Non c'è ancora nessun report da spiegare. "
            + "Chiedimi prima dei dati e poi potrò spiegarti come li ho ottenuti.";

        /// <summary>Testo fisso quando nessuna delle tabelle o dei campi richiesti ha una descrizione.</summary>
        private const string NoFieldsFoundText =
            "Non ho trovato descrizioni per i campi o le tabelle indicati. "
            + "Prova a chiedermi quali dati sono disponibili.";

        /// <summary>Testo fisso per le domande che non riguardano i dati.</summary>
        private const string OutOfScopeText =
            "Posso rispondere solo a domande sui dati aziendali (clienti, ordini, prodotti, fornitori, dipendenti). "
            + "Prova a chiedermi un report, oppure chiedimi quali dati sono disponibili.";

        /// <summary>Serializzazione delle richieste precedenti nel contesto: camelCase e senza null, per risparmiare token.</summary>
        private static readonly JsonSerializerOptions ContextJson = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        // =====================================================================
        // DIPENDENZE E COSTRUTTORE
        // =====================================================================

        private readonly IChatClient _chat; // client LLM (primario + fallback, da Program.cs)
        private readonly PipelineReportingService _pipelineService; // valida ed esegue la richiesta di report
        private readonly DataOverviewService _overviewService; // elenco delle aree di dati disponibili
        private readonly FieldDescriptionService _descriptionService; // descrizioni di tabelle e campi
        private readonly ILogger<AskService> _logger;
        private readonly string _systemPrompt; // costruito una sola volta

        public AskService(
            IChatClient chat,
            IWebHostEnvironment env,
            PipelineReportingService pipelineService,
            DataOverviewService overviewService,
            FieldDescriptionService descriptionService,
            ILogger<AskService> logger
        )
        {
            _chat = chat;
            _pipelineService = pipelineService;
            _overviewService = overviewService;
            _descriptionService = descriptionService;
            _logger = logger;

            // northwind_llm.json: tabelle, campi, operazioni
            var catalog = File.ReadAllText(Path.Combine(env.ContentRootPath, "northwind_llm.json"));

            // il testo del prompt vive in PipelinePrompt.cs
            _systemPrompt = PipelinePrompt.BuildSystemPrompt(catalog);
        }

        // =====================================================================
        // METODO PUBBLICO
        // =====================================================================

        /// <summary>
        /// Fa scegliere al modello il tool giusto per la domanda e restituisce la risposta già completa.
        /// </summary>
        /// <param name="question">Domanda dell'utente.</param>
        /// <param name="context">Report precedenti della sessione (può essere null).</param>
        /// <param name="ct">Token di cancellazione: se il client chiude la richiesta, si interrompe anche la chiamata al modello.</param>
        /// <returns>
        /// Una AskResponse con Kind "report", "overview", "fieldDescriptions", "explanation" o "outOfScope" se il tool è andato a buon fine,
        /// oppure "clarification" se il report non è riuscito o non c'era niente da spiegare.
        /// </returns>
        public async Task<AskResponse> AskAsync(
            string question,
            IReadOnlyList<ContextItem>? context = null,
            CancellationToken ct = default
        )
        {
            // ---------------------------------------------------------------
            // Stato della chiamata
            // ---------------------------------------------------------------

            // valorizzato dal tool scelto dal modello: una sola risposta per chiamata
            AskResponse? response = null;

            // tentativi di costruzione del report (solo tool 1)
            int attempts = 0;

            // ---------------------------------------------------------------
            // Definizione dei tool
            // AIFunctionFactory.Create non chiama il modello: crea nome, descrizione e schema JSON
            // del tool. Il corpo della lambda viene eseguito solo se il modello sceglie quel tool.
            // ---------------------------------------------------------------

            // Tool 1: report. Il modello compila la richiesta, il tool la esegue sul DB.
            var buildReportTool = AIFunctionFactory.Create(
                async (
                    PipelineRequest request,
                    [Description(
                        "Breve spiegazione in italiano (1-2 frasi) di quali dati e campi sono stati scelti per rispondere alla richiesta."
                    )]
                        string explanation
                ) =>
                {
                    // contesto dell'invocazione, esposto dalla libreria (serve per Terminate)
                    var callContext = FunctionInvokingChatClient.CurrentContext!;
                    attempts++;

                    try
                    {
                        // validazione e traduzione della richiesta avvengono dentro il service
                        var rows = await _pipelineService.RunAsync(request);

                        response = new AskResponse
                        {
                            UserText = question,
                            Kind = ToolCatalog.BuildReportKind,
                            LlmText = explanation,
                            Data = new ReportData(request, rows),
                        };

                        // ferma il loop: i dati non tornano al modello
                        callContext.Terminate = true;
                        return "ok";
                    }
                    catch (ArgumentException ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Richiesta di report non valida (tentativo {Attempt}/{Max}).",
                            attempts,
                            MaxAttempts
                        );

                        if (attempts >= MaxAttempts)
                        {
                            // tentativi finiti: si chiedono chiarimenti all'utente
                            response = ClarificationResponse(question, ClarificationText);
                            callContext.Terminate = true;
                            return "errore: tentativi esauriti";
                        }

                        // niente Terminate: il modello legge l'errore e riprova
                        return $"Errore nella richiesta: {ex.Message} Correggi la richiesta e richiama il tool.";
                    }
                },
                name: ToolCatalog.BuildReportName,
                description: ToolCatalog.BuildReportDescription
            );

            // Tool 2: overview dei dati. Il modello scrive solo una breve frase, i dati li legge il tool.
            var overviewTool = AIFunctionFactory.Create(
                (
                    [Description(
                        "Breve frase in italiano per l'utente che introduce l'elenco dei dati disponibili."
                    )]
                        string explanation
                ) =>
                {
                    response = new AskResponse
                    {
                        UserText = question,
                        Kind = ToolCatalog.DataOverviewKind,
                        LlmText = explanation,
                        Data = _overviewService.GetAll(),
                    };

                    FunctionInvokingChatClient.CurrentContext!.Terminate = true;
                    return "ok";
                },
                name: ToolCatalog.DataOverviewName,
                description: ToolCatalog.DataOverviewDescription
            );

            // Tool 3: spiegazione di un report precedente. Il modello legge la richiesta nel contesto
            // e la descrive a parole. Nessun accesso al DB.
            var explainTool = AIFunctionFactory.Create(
                (
                    [Description(
                        "Spiegazione in italiano (3-6 frasi), comprensibile a un utente non tecnico, di come è stato costruito il report precedente: tabelle, calcoli, filtri, raggruppamenti e ordinamento."
                    )]
                        string explanation
                ) =>
                {
                    // senza report precedenti il modello non ha niente da spiegare: si evita che inventi
                    response = context is { Count: > 0 }
                        ? new AskResponse
                        {
                            UserText = question,
                            Kind = ToolCatalog.ExplainReportKind,
                            LlmText = explanation,
                            Data = null,
                        }
                        : ClarificationResponse(question, NothingToExplainText);

                    FunctionInvokingChatClient.CurrentContext!.Terminate = true;
                    return "ok";
                },
                name: ToolCatalog.ExplainReportName,
                description: ToolCatalog.ExplainReportDescription
            );

            // Tool 4: domanda fuori ambito. Il testo per l'utente è fisso;
            // il modello indica solo il motivo, che finisce nel log.
            var outOfScopeTool = AIFunctionFactory.Create(
                (
                    [Description(
                        "Motivo breve per cui la domanda non riguarda i dati (solo per il log)."
                    )]
                        string reason
                ) =>
                {
                    _logger.LogInformation(
                        "Domanda fuori ambito: {Question} ({Reason})",
                        question,
                        reason
                    );

                    response = new AskResponse
                    {
                        UserText = question,
                        Kind = ToolCatalog.OutOfScopeKind,
                        LlmText = OutOfScopeText,
                        Data = null,
                    };

                    FunctionInvokingChatClient.CurrentContext!.Terminate = true;
                    return "ok";
                },
                name: ToolCatalog.OutOfScopeName,
                description: ToolCatalog.OutOfScopeDescription
            );

            // Tool 5: descrizione di tabelle e campi. Il modello indica i nomi logici,
            // il tool li cerca in descriptions.json.
            var describeFieldsTool = AIFunctionFactory.Create(
                (
                    [Description(
                        "Nomi logici delle tabelle o dei campi da descrivere, presi dal catalogo: 'tabella' oppure 'tabella.campo' (es. 'orders', 'orders.freight'). Se l'utente indica etichette italiane con la tabella tra parentesi (es. 'Indirizzo (Clienti)'), ricava dal catalogo il nome logico corrispondente. Massimo 20."
                    )]
                        string[] names,
                    [Description(
                        "Breve frase in italiano per l'utente che introduce le descrizioni."
                    )]
                        string explanation
                ) =>
                {
                    var descriptions = _descriptionService.Describe(names);

                    // se non ne viene trovata nessuna si evita di mostrare una lista vuota
                    response = descriptions.Any(d => d.Found)
                        ? new AskResponse
                        {
                            UserText = question,
                            Kind = ToolCatalog.FieldDescriptionKind,
                            LlmText = explanation,
                            Data = descriptions,
                        }
                        : ClarificationResponse(question, NoFieldsFoundText);

                    FunctionInvokingChatClient.CurrentContext!.Terminate = true;
                    return "ok";
                },
                name: ToolCatalog.FieldDescriptionName,
                description: ToolCatalog.FieldDescriptionDescription
            );

            // ---------------------------------------------------------------
            // Opzioni della chiamata al modello
            // ---------------------------------------------------------------

            var options = new ChatOptions
            {
                Tools =
                [
                    buildReportTool,
                    overviewTool,
                    explainTool,
                    outOfScopeTool,
                    describeFieldsTool,
                ],
                // obbliga il modello a chiamare uno dei tool
                ToolMode = ChatToolMode.RequireAny,
                // risposte il più possibile ripetibili
                Temperature = 0,
            };

            // ---------------------------------------------------------------
            // Chiamata al modello
            // Qui parte la richiesta all'LLM. Il FunctionInvokingChatClient esegue il tool scelto
            // e si ferma al Terminate. Il valore di ritorno non serve: la risposta è in "response".
            // ---------------------------------------------------------------

            var messages = BuildMessages(question, context);

            await _chat.GetResponseAsync(messages, options, ct);

            // ---------------------------------------------------------------
            // Risultato
            // ---------------------------------------------------------------

            // se nessun tool ha prodotto una risposta, si chiedono chiarimenti invece di andare in errore
            if (response is null)
            {
                _logger.LogWarning("Il modello non ha prodotto nessuna risposta dai tool.");
                return ClarificationResponse(question, ClarificationText);
            }

            return response;
        }

        // =====================================================================
        // METODI DI SUPPORTO
        // =====================================================================

        /// <summary>
        /// Prompt di sistema + turni precedenti (ultimi MaxContextItems) + domanda attuale.
        /// Ogni report precedente diventa una coppia: domanda dell'utente / richiesta eseguita.
        /// </summary>
        private List<ChatMessage> BuildMessages(
            string question,
            IReadOnlyList<ContextItem>? context
        )
        {
            var messages = new List<ChatMessage> { new(ChatRole.System, _systemPrompt) };

            if (context is { Count: > 0 })
            {
                foreach (var item in context.TakeLast(MaxContextItems))
                {
                    messages.Add(new(ChatRole.User, item.Message));
                    messages.Add(
                        new(
                            ChatRole.Assistant,
                            "Report eseguito con questa richiesta: "
                                + JsonSerializer.Serialize(item.Request, ContextJson)
                        )
                    );
                }
            }

            messages.Add(new(ChatRole.User, question));
            return messages;
        }

        /// <summary>Risposta con cui si chiede all'utente di riformulare la domanda.</summary>
        private static AskResponse ClarificationResponse(string question, string text) =>
            new()
            {
                UserText = question,
                Kind = ToolCatalog.ClarificationKind,
                LlmText = text,
                Data = null,
            };
    }
}
