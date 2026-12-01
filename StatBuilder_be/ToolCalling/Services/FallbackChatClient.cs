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
        private readonly IChatClient _fallback;
        private readonly ILogger<FallbackChatClient> _logger;

        public FallbackChatClient(IChatClient primary, IChatClient fallback, ILogger<FallbackChatClient> logger)
            : base(primary)
        {
            _fallback = fallback;
            _logger = logger;
        }

        public override async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await base.GetResponseAsync(messages, options, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested && IsServiceFailure(ex))
            {
                _logger.LogWarning(ex, "Provider primario non disponibile: uso il fallback.");
                return await _fallback.GetResponseAsync(messages, options, cancellationToken);
            }
        }

        /// <summary>
        /// Solo guasti del servizio esterno. Non rientrano qui gli errori prodotti dai tool
        /// o dalla validazione della pipeline, che devono gestirsi dentro AskService.
        /// </summary>
        private static bool IsServiceFailure(Exception ex) => ex switch
        {
            ServerError when ex is not ClientError => true,
            HttpRequestException http => http.StatusCode is null ||
                                        (int)http.StatusCode >= 500 ||
                                        http.StatusCode == HttpStatusCode.TooManyRequests,
            TimeoutException => true,
            OperationCanceledException => true,
            _ => false
        };
    }
}
