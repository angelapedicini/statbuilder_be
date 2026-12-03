using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;
using StatBuilder_be.ToolCalling.Models;
using StatBuilder_be.ToolCalling.Tools;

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
        /// <summary>Quanti report precedenti al massimo vengono passati al modello.</summary>
        private const int MaxContextItems = 3;

        /// <summary>Serializzazione delle richieste precedenti nel contesto: camelCase e senza null, per risparmiare token.</summary>
        private static readonly JsonSerializerOptions ContextJson = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        private readonly IChatClient _chat; // client LLM (primario + fallback, da Program.cs)
        private readonly IEnumerable<IToolHandler> _handlers; // un handler per tool
        private readonly ILogger<AskService> _logger;
        private readonly string _systemPrompt; // costruito una sola volta

        /// <summary>Crea il service con il client LLM, gli handler dei tool e il prompt di sistema.</summary>
        public AskService(
            IChatClient chat,
            IWebHostEnvironment env,
            IEnumerable<IToolHandler> handlers,
            ILogger<AskService> logger
        )
        {
            _chat = chat;
            _handlers = handlers;
            _logger = logger;

            // northwind_llm.json: tabelle, campi, operazioni
            var catalog = File.ReadAllText(Path.Combine(env.ContentRootPath, "northwind_llm.json"));

            // il testo del prompt vive in PipelinePrompt.cs
            _systemPrompt = PipelinePrompt.BuildSystemPrompt(catalog);
        }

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
            // stato condiviso dai tool durante questa chiamata
            var call = new AskCall(question, context);

            // AIFunctionFactory.Create non chiama il modello: crea nome, descrizione e schema JSON
            // del tool. Il corpo della funzione viene eseguito solo se il modello sceglie quel tool.
            var options = new ChatOptions
            {
                Tools = _handlers.Select(h => (AITool)h.CreateFunction(call)).ToList(),
                // obbliga il modello a chiamare uno dei tool
                ToolMode = ChatToolMode.RequireAny,
                // risposte il più possibile ripetibili
                Temperature = 0,
            };

            // Qui parte la richiesta all'LLM. Il FunctionInvokingChatClient esegue il tool scelto
            // e si ferma al Terminate. Il valore di ritorno non serve: la risposta è in call.Response.
            var messages = BuildMessages(question, context);

            await _chat.GetResponseAsync(messages, options, ct);

            // se nessun tool ha prodotto una risposta, si chiedono chiarimenti invece di andare in errore
            if (call.Response is null)
            {
                _logger.LogWarning("Il modello non ha prodotto nessuna risposta dai tool.");
                return AskMessages.Clarification(question, AskMessages.ClarificationText);
            }

            return call.Response;
        }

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
    }
}
