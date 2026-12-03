using System.ComponentModel;
using Microsoft.Extensions.AI;
using StatBuilder_be.ToolCalling.Models;

namespace StatBuilder_be.ToolCalling.Tools
{
    /// <summary>
    /// Tool per le domande fuori ambito.
    /// Il testo per l'utente è fisso; il modello indica solo il motivo, che finisce nel log.
    /// </summary>
    public sealed class OutOfScopeHandler : IToolHandler
    {
        private readonly ILogger<OutOfScopeHandler> _logger;

        /// <summary>Crea il tool con il logger per tracciare il motivo.</summary>
        public OutOfScopeHandler(ILogger<OutOfScopeHandler> logger) => _logger = logger;

        /// <summary>Nome del tool, uguale a quello definito in ToolCatalog.</summary>
        public string Name => ToolCatalog.OutOfScopeName;

        /// <summary>Crea la funzione fuori ambito con il solo parametro reason.</summary>
        public AIFunction CreateFunction(AskCall call) =>
            AIFunctionFactory.Create(
                (
                    [Description(
                        "Motivo breve per cui la domanda non riguarda i dati (solo per il log)."
                    )]
                        string reason
                ) =>
                {
                    call.Response = Execute(call, reason);
                    FunctionInvokingChatClient.CurrentContext!.Terminate = true;
                    return "ok";
                },
                name: Name,
                description: ToolCatalog.OutOfScopeDescription
            );

        /// <summary>Registra il motivo e restituisce la risposta fissa per l'utente.</summary>
        public AskResponse Execute(AskCall call, string reason)
        {
            _logger.LogInformation(
                "Domanda fuori ambito: {Question} ({Reason})",
                call.Question,
                reason
            );

            return new AskResponse
            {
                UserText = call.Question,
                Kind = ToolCatalog.OutOfScopeKind,
                LlmText = AskMessages.OutOfScopeText,
                Data = null,
            };
        }
    }
}
