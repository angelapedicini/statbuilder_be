using System.Net;
using Google.GenAI;
using Microsoft.Extensions.AI;

namespace StatBuilder_be.ToolCalling.Services
{
    /// <summary>
    /// Client di chat con fallback. Usa il provider primario per tutte le chiamate e passa a quello
    /// di riserva solo quando il primario è fuori servizio: errori di connessione, timeout,
    /// 5xx o 429. Un errore di validazione o una risposta incompleta del modello non attiva
    /// il fallback: in quei casi risponde il primario, secondo le regole di AskService.
    /// </summary>
    public sealed class FallbackChatClient : DelegatingChatClient
    {
        /// <summary>Client di riserva, usato solo quando il primario è fuori servizio.</summary>
        private readonly IChatClient _fallback;

        private readonly ILogger<FallbackChatClient> _logger;

        /// <summary>
        /// Crea il client con fallback.
        /// </summary>
        /// <param name="primary">Provider primario, usato per tutte le chiamate.</param>
        /// <param name="fallback">Provider di riserva, usato solo se il primario ha un guasto di servizio.</param>
        /// <param name="logger">Logger per segnalare il passaggio al fallback.</param>
        public FallbackChatClient(
            IChatClient primary,
            IChatClient fallback,
            ILogger<FallbackChatClient> logger
        )
            : base(primary)
        {
            _fallback = fallback;
            _logger = logger;
        }

        /// <summary>
        /// Invia la richiesta al provider primario. Se il primario ha un guasto di servizio
        /// (vedi <see cref="IsServiceFailure"/>) e il client non ha annullato la richiesta,
        /// la ripete sul provider di riserva. Qualsiasi altra eccezione viene propagata.
        /// </summary>
        /// <param name="messages">Messaggi da inviare al modello.</param>
        /// <param name="options">Opzioni della chiamata (tool, temperatura, ecc.).</param>
        /// <param name="cancellationToken">Token di cancellazione della richiesta.</param>
        /// <returns>La risposta del primario o, in caso di guasto, quella del fallback.</returns>
        public override async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default
        )
        {
            try
            {
                return await base.GetResponseAsync(messages, options, cancellationToken);
            }
            catch (Exception ex)
                when (!cancellationToken.IsCancellationRequested && IsServiceFailure(ex))
            {
                _logger.LogWarning(ex, "Provider primario non disponibile: uso il fallback.");
                return await _fallback.GetResponseAsync(messages, options, cancellationToken);
            }
        }

        /// <summary>
        /// Solo guasti del servizio esterno (5xx, 429, rete, timeout). Non rientrano qui gli errori
        /// prodotti dai tool o dalla validazione della pipeline, che devono gestirsi dentro AskService.
        /// </summary>
        private static bool IsServiceFailure(Exception ex) =>
            ex switch
            {
                ServerError => true,
                ClientError ce => ce.StatusCode == 429,
                HttpRequestException http => http.StatusCode is null
                    || (int)http.StatusCode >= 500
                    || http.StatusCode == HttpStatusCode.TooManyRequests,
                TimeoutException => true,
                OperationCanceledException => true,
                _ => false,
            };
    }
}
