using System.ComponentModel;
using Microsoft.Extensions.AI;
using StatBuilder_be.Report.Services;
using StatBuilder_be.ToolCalling.Models;

namespace StatBuilder_be.ToolCalling.Tools
{
    /// <summary>
    /// Tool che mostra una panoramica dei dati disponibili.
    /// Il modello scrive solo una breve frase, i dati li legge il tool.
    /// </summary>
    public sealed class DataOverviewHandler : IToolHandler
    {
        private readonly DataOverviewService _overviewService;

        /// <summary>Crea il tool con il service che elenca le aree di dati.</summary>
        public DataOverviewHandler(DataOverviewService overviewService) =>
            _overviewService = overviewService;

        /// <summary>Nome del tool, uguale a quello definito in ToolCatalog.</summary>
        public string Name => ToolCatalog.DataOverviewName;

        /// <summary>Crea la funzione di overview con il solo parametro explanation.</summary>
        public AIFunction CreateFunction(AskCall call) =>
            AIFunctionFactory.Create(
                (
                    [Description(
                        "Breve frase in italiano per l'utente che introduce l'elenco dei dati disponibili."
                    )]
                        string explanation
                ) =>
                {
                    call.Response = Execute(call, explanation);
                    FunctionInvokingChatClient.CurrentContext!.Terminate = true;
                    return "ok";
                },
                name: Name,
                description: ToolCatalog.DataOverviewDescription
            );

        /// <summary>Costruisce la risposta con l'elenco delle aree di dati.</summary>
        public AskResponse Execute(AskCall call, string explanation) =>
            new()
            {
                UserText = call.Question,
                Kind = ToolCatalog.DataOverviewKind,
                LlmText = explanation,
                Data = _overviewService.GetAll(),
            };
    }
}
