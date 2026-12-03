using System.ComponentModel;
using Microsoft.Extensions.AI;
using StatBuilder_be.Report.Services;
using StatBuilder_be.ToolCalling.Models;

namespace StatBuilder_be.ToolCalling.Tools
{
    /// <summary>
    /// Tool che descrive tabelle e campi.
    /// Il modello indica i nomi logici, il tool li cerca in descriptions.json.
    /// </summary>
    public sealed class FieldDescriptionHandler : IToolHandler
    {
        private readonly FieldDescriptionService _descriptionService;

        /// <summary>Crea il tool con il service che legge le descrizioni.</summary>
        public FieldDescriptionHandler(FieldDescriptionService descriptionService) =>
            _descriptionService = descriptionService;

        /// <summary>Nome del tool, uguale a quello definito in ToolCatalog.</summary>
        public string Name => ToolCatalog.FieldDescriptionName;

        /// <summary>Crea la funzione con l'elenco dei nomi e la frase introduttiva.</summary>
        public AIFunction CreateFunction(AskCall call) =>
            AIFunctionFactory.Create(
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
                    call.Response = Execute(call, names, explanation);
                    FunctionInvokingChatClient.CurrentContext!.Terminate = true;
                    return "ok";
                },
                name: Name,
                description: ToolCatalog.FieldDescriptionDescription
            );

        /// <summary>Cerca le descrizioni e, se non ne trova nessuna, chiede un chiarimento.</summary>
        public AskResponse Execute(AskCall call, string[] names, string explanation)
        {
            var descriptions = _descriptionService.Describe(names);

            // se non ne viene trovata nessuna si evita di mostrare una lista vuota
            if (!descriptions.Any(d => d.Found))
                return AskMessages.Clarification(call.Question, AskMessages.NoFieldsFoundText);

            return new AskResponse
            {
                UserText = call.Question,
                Kind = ToolCatalog.FieldDescriptionKind,
                LlmText = explanation,
                Data = descriptions,
            };
        }
    }
}
