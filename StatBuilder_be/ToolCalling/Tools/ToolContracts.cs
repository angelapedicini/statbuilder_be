using Microsoft.Extensions.AI;
using StatBuilder_be.ToolCalling.Models;

namespace StatBuilder_be.ToolCalling.Tools
{
    /// <summary>
    /// Un tool del modello: sa creare la funzione che il function calling può invocare.
    /// Ogni tool ha la sua classe, così la logica è separata da AskService.
    /// </summary>
    public interface IToolHandler
    {
        /// <summary>Nome del tool, uguale a quello definito in ToolCatalog.</summary>
        string Name { get; }

        /// <summary>
        /// Crea la funzione da passare al modello. Lo stato della chiamata è condiviso tramite <paramref name="call"/>.
        /// </summary>
        AIFunction CreateFunction(AskCall call);
    }

    /// <summary>
    /// Stato di una singola richiesta a /api/ask, condiviso da tutti i tool.
    /// Contiene la domanda, il contesto, i tentativi del report e la risposta prodotta.
    /// </summary>
    public sealed class AskCall
    {
        /// <summary>Crea lo stato della chiamata con la domanda e i report precedenti.</summary>
        public AskCall(string question, IReadOnlyList<ContextItem>? context)
        {
            Question = question;
            Context = context;
        }

        /// <summary>Domanda originale dell'utente.</summary>
        public string Question { get; }

        /// <summary>Report precedenti della sessione (può essere null).</summary>
        public IReadOnlyList<ContextItem>? Context { get; }

        /// <summary>Tentativi di costruzione del report già eseguiti.</summary>
        public int ReportAttempts { get; set; }

        /// <summary>Risposta prodotta dal tool scelto, se il tool è andato a buon fine.</summary>
        public AskResponse? Response { get; set; }
    }

    /// <summary>
    /// Esito dell'esecuzione di un tool che può aver bisogno di un secondo tentativo.
    /// ToolText è ciò che il modello legge come risultato della funzione.
    /// </summary>
    public sealed record ToolResult(AskResponse? Response, string ToolText, bool Terminate);
}
