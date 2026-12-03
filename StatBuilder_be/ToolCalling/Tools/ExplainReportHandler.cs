using System.ComponentModel;
using Microsoft.Extensions.AI;
using StatBuilder_be.ToolCalling.Models;

namespace StatBuilder_be.ToolCalling.Tools
{
    /// <summary>
    /// Tool che spiega come è stato costruito un report precedente.
    /// Senza report nel contesto non inventa: chiede all'utente di produrne prima uno.
    /// </summary>
    public sealed class ExplainReportHandler : IToolHandler
    {
        /// <summary>Nome del tool, uguale a quello definito in ToolCatalog.</summary>
        public string Name => ToolCatalog.ExplainReportName;

        /// <summary>Crea la funzione di spiegazione con il solo parametro explanation.</summary>
        public AIFunction CreateFunction(AskCall call) =>
            AIFunctionFactory.Create(
                (
                    [Description(
                        "Spiegazione in italiano (3-6 frasi), comprensibile a un utente non tecnico, di come è stato costruito il report precedente: tabelle, calcoli, filtri, raggruppamenti e ordinamento."
                    )]
                        string explanation
                ) =>
                {
                    call.Response = Execute(call, explanation);
                    FunctionInvokingChatClient.CurrentContext!.Terminate = true;
                    return "ok";
                },
                name: Name,
                description: ToolCatalog.ExplainReportDescription
            );

        /// <summary>Restituisce la spiegazione del modello oppure un chiarimento se il contesto è vuoto.</summary>
        public AskResponse Execute(AskCall call, string explanation) =>
            call.Context is { Count: > 0 }
                ? new AskResponse
                {
                    UserText = call.Question,
                    Kind = ToolCatalog.ExplainReportKind,
                    LlmText = explanation,
                    Data = null,
                }
                : AskMessages.Clarification(call.Question, AskMessages.NothingToExplainText);
    }
}
