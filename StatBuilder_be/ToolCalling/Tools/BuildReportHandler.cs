using System.ComponentModel;
using Microsoft.Extensions.AI;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;
using StatBuilder_be.ToolCalling.Models;

namespace StatBuilder_be.ToolCalling.Tools
{
    /// <summary>
    /// Tool che costruisce ed esegue un report.
    /// Se la richiesta non è valida, l'errore viene rimandato al modello per un secondo tentativo.
    /// </summary>
    public sealed class BuildReportHandler : IToolHandler
    {
        /// <summary>Numero massimo di tentativi per costruire il report (il primo incluso).</summary>
        private const int MaxAttempts = 2;

        private readonly PipelineReportingService _pipelineService;
        private readonly ILogger<BuildReportHandler> _logger;

        /// <summary>Crea il tool con il service che valida ed esegue la richiesta.</summary>
        public BuildReportHandler(
            PipelineReportingService pipelineService,
            ILogger<BuildReportHandler> logger
        )
        {
            _pipelineService = pipelineService;
            _logger = logger;
        }

        /// <summary>Nome del tool, uguale a quello definito in ToolCatalog.</summary>
        public string Name => ToolCatalog.BuildReportName;

        /// <summary>Crea la funzione di report con lo schema di PipelineRequest e il parametro explanation.</summary>
        public AIFunction CreateFunction(AskCall call) =>
            AIFunctionFactory.Create(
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

                    var result = await ExecuteAsync(call, request, explanation);

                    if (result.Response is not null)
                        call.Response = result.Response;

                    if (result.Terminate)
                        callContext.Terminate = true;

                    return result.ToolText;
                },
                name: Name,
                description: ToolCatalog.BuildReportDescription
            );

        /// <summary>
        /// Esegue il report. Se la richiesta è invalida e ci sono ancora tentativi,
        /// restituisce un messaggio d'errore al modello senza terminare il loop.
        /// </summary>
        public async Task<ToolResult> ExecuteAsync(
            AskCall call,
            PipelineRequest request,
            string explanation
        )
        {
            call.ReportAttempts++;

            try
            {
                // validazione e traduzione della richiesta avvengono dentro il service
                var rows = await _pipelineService.RunAsync(request);

                var response = new AskResponse
                {
                    UserText = call.Question,
                    Kind = ToolCatalog.BuildReportKind,
                    LlmText = explanation,
                    Data = new ReportData(request, rows),
                };

                return new ToolResult(response, "ok", true);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Richiesta di report non valida (tentativo {Attempt}/{Max}).",
                    call.ReportAttempts,
                    MaxAttempts
                );

                if (call.ReportAttempts >= MaxAttempts)
                {
                    // tentativi finiti: si chiedono chiarimenti all'utente
                    return new ToolResult(
                        AskMessages.Clarification(call.Question, AskMessages.ClarificationText),
                        "errore: tentativi esauriti",
                        true
                    );
                }

                // niente Terminate: il modello legge l'errore e riprova
                return new ToolResult(
                    null,
                    $"Errore nella richiesta: {ex.Message} Correggi la richiesta e richiama il tool.",
                    false
                );
            }
        }
    }
}
