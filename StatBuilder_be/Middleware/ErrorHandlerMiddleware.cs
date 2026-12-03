using System.Net;
using System.Text.Json;
using Google.GenAI;
using Npgsql;

namespace StatBuilder_be.Middleware
{
    /// <summary>
    /// Middleware globale per la gestione degli errori. Intercetta le eccezioni non gestite,
    /// le scrive nel log con il livello adatto e risponde al client con uno status HTTP
    /// e un JSON { success: false, error: "..." }. Le richieste annullate dal client
    /// non sono considerate errori. I dettagli interni (database, provider esterni)
    /// non vengono mai mostrati al client: restano solo nel log.
    /// </summary>
    public class ErrorHandlerMiddleware : IMiddleware
    {
        private readonly ILogger<ErrorHandlerMiddleware> _logger;

        /// <summary>Crea il middleware con il logger per tracciare gli errori.</summary>
        public ErrorHandlerMiddleware(ILogger<ErrorHandlerMiddleware> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Esegue il resto della pipeline e, se lancia un'eccezione, la traduce in una risposta di errore.
        /// Se il client ha chiuso la connessione registra solo un'informazione e non risponde.
        /// </summary>
        /// <param name="context">Contesto HTTP della richiesta.</param>
        /// <param name="next">Prossimo passaggio della pipeline.</param>
        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            try
            {
                await next(context);
            }
            // Il client ha chiuso la connessione: non è un errore vero
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                _logger.LogInformation(
                    "Richiesta annullata dal client: {Method} {Path}",
                    context.Request.Method,
                    context.Request.Path
                );
            }
            catch (Exception ex)
            {
                var (status, message, level) = Map(ex);

                // Passando "ex" il logger scrive tipo, messaggio, stack trace e inner exception
                _logger.Log(
                    level,
                    ex,
                    "Errore su {Method} {Path} -> {StatusCode}",
                    context.Request.Method,
                    context.Request.Path,
                    (int)status
                );

                await WriteErrorAsync(context, status, message);
            }
        }

        /// <summary>
        /// Associa a ogni tipo di eccezione lo status HTTP, il messaggio da mostrare al client
        /// e il livello di log. L'ordine dei rami conta: i più specifici vanno prima
        /// (PostgresException deriva da NpgsqlException).
        /// </summary>
        /// <param name="ex">Eccezione da classificare.</param>
        /// <returns>Status HTTP, messaggio per il client e livello di log.</returns>
        private static (HttpStatusCode Status, string Message, LogLevel Level) Map(Exception ex) =>
            ex switch
            {
                // Input non valido dell'utente
                ArgumentException => (HttpStatusCode.BadRequest, ex.Message, LogLevel.Warning),

                // Body della richiesta malformato (JSON non valido, richiesta HTTP errata)
                JsonException => (
                    HttpStatusCode.BadRequest,
                    "Richiesta non valida.",
                    LogLevel.Warning
                ),

                BadHttpRequestException bad => (
                    bad.StatusCode >= 400 && bad.StatusCode < 500
                        ? (HttpStatusCode)bad.StatusCode
                        : HttpStatusCode.BadRequest,
                    "Richiesta non valida.",
                    LogLevel.Warning
                ),

                // 42xxx = SQL errato (colonna/tabella inesistente), 22xxx = dati non validi.
                // Il messaggio di Postgres può contenere nomi di tabelle e colonne: resta solo nel log.
                PostgresException pg
                    when pg.SqlState.StartsWith("42") || pg.SqlState.StartsWith("22") => (
                    HttpStatusCode.BadRequest,
                    "La richiesta non può essere eseguita sui dati.",
                    LogLevel.Warning
                ),

                // Qualsiasi altro errore Postgres (deadlock, vincoli...): dettaglio solo nel log
                PostgresException => (
                    HttpStatusCode.InternalServerError,
                    "Errore durante l'accesso al database.",
                    LogLevel.Error
                ),

                // Database non raggiungibile, connessione rifiutata, timeout dei comandi
                NpgsqlException => (
                    HttpStatusCode.ServiceUnavailable,
                    "Il database è momentaneamente non disponibile. Riprova tra qualche istante.",
                    LogLevel.Error
                ),

                // Gemini: errore 5xx lato Google (es. "high demand"), temporaneo
                ServerError => (
                    HttpStatusCode.ServiceUnavailable,
                    "Il modello AI è momentaneamente sovraccarico. Riprova tra qualche istante.",
                    LogLevel.Warning
                ),

                // Gemini: 429, quota o rate limit esaurito
                ClientError ce when ce.StatusCode == 429 => (
                    HttpStatusCode.ServiceUnavailable,
                    "Il modello AI è momentaneamente sovraccarico. Riprova tra qualche istante.",
                    LogLevel.Warning
                ),

                // Gemini: altri 4xx (chiave errata, modello inesistente...): problema di configurazione, non dell'utente
                ClientError => (
                    HttpStatusCode.BadGateway,
                    "Errore nella comunicazione con il modello AI.",
                    LogLevel.Error
                ),

                // Altri provider / chiamate HTTP: sovraccarico o rate limit
                HttpRequestException http
                    when http.StatusCode
                        is HttpStatusCode.ServiceUnavailable
                            or HttpStatusCode.TooManyRequests => (
                    HttpStatusCode.ServiceUnavailable,
                    "Il servizio esterno è momentaneamente sovraccarico. Riprova tra qualche istante.",
                    LogLevel.Warning
                ),

                HttpRequestException => (
                    HttpStatusCode.BadGateway,
                    "Errore nella comunicazione con il servizio esterno.",
                    LogLevel.Error
                ),

                // Timeout (es. HttpClient verso il modello). Le cancellazioni volute dal client
                // sono già state gestite in InvokeAsync, qui arrivano solo quelle non volute.
                TimeoutException or OperationCanceledException => (
                    HttpStatusCode.GatewayTimeout,
                    "Il servizio ha impiegato troppo tempo a rispondere. Riprova tra qualche istante.",
                    LogLevel.Warning
                ),

                // Tutto il resto, compresa InvalidOperationException (bug interni, configurazione mancante):
                // dettaglio solo nel log
                _ => (
                    HttpStatusCode.InternalServerError,
                    "Si è verificato un errore interno.",
                    LogLevel.Error
                ),
            };

        /// <summary>
        /// Scrive la risposta di errore in JSON { success: false, error: "..." }.
        /// Non fa nulla se la risposta è già iniziata, perché lo status non si può più cambiare.
        /// </summary>
        /// <param name="context">Contesto HTTP della richiesta.</param>
        /// <param name="statusCode">Status HTTP da restituire.</param>
        /// <param name="message">Messaggio di errore per il client.</param>
        private static async Task WriteErrorAsync(
            HttpContext context,
            HttpStatusCode statusCode,
            string message
        )
        {
            if (context.Response.HasStarted)
                return;

            context.Response.Clear();
            context.Response.StatusCode = (int)statusCode;

            await context.Response.WriteAsJsonAsync(new { success = false, error = message });
        }
    }
}
