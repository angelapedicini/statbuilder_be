using System.Net;
using Npgsql;

namespace StatBuilder_be.Middleware
{
    public class ErrorHandlerMiddleware : IMiddleware
    {
        private readonly ILogger<ErrorHandlerMiddleware> _logger;

        public ErrorHandlerMiddleware(ILogger<ErrorHandlerMiddleware> logger)
        {
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            try
            {
                await next(context);
            }
            // Il client ha chiuso la connessione: non è un errore vero
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                _logger.LogInformation("Richiesta annullata dal client: {Method} {Path}",
                    context.Request.Method, context.Request.Path);
            }
            catch (Exception ex)
            {
                var (status, message, level) = Map(ex);

                // Passando "ex" il logger scrive tipo, messaggio, stack trace e inner exception
                _logger.Log(level, ex, "Errore su {Method} {Path} -> {StatusCode}",
                    context.Request.Method, context.Request.Path, (int)status);

                await WriteErrorAsync(context, status, message);
            }
        }

        private static (HttpStatusCode Status, string Message, LogLevel Level) Map(Exception ex) => ex switch
        {
            // Input non valido dell'utente
            ArgumentException =>
                (HttpStatusCode.BadRequest, ex.Message, LogLevel.Warning),

            // 42xxx = SQL errato (colonna/tabella inesistente), 22xxx = dati non validi
            PostgresException pg when pg.SqlState.StartsWith("42") || pg.SqlState.StartsWith("22") =>
                (HttpStatusCode.BadRequest, pg.MessageText, LogLevel.Warning),

            // Qualsiasi altro errore Postgres (connessione, timeout, deadlock...): dettaglio solo nel log
            PostgresException =>
                (HttpStatusCode.InternalServerError, "Errore durante l'accesso al database.", LogLevel.Error),

            // Gemini: errore 5xx lato Google (es. "high demand"), temporaneo
            Google.GenAI.ServerError =>
                (HttpStatusCode.ServiceUnavailable,
                 "Il modello AI è momentaneamente sovraccarico. Riprova tra qualche istante.",
                 LogLevel.Warning),

            // Altri provider / chiamate HTTP: sovraccarico o rate limit
            HttpRequestException http when http.StatusCode is HttpStatusCode.ServiceUnavailable
                                                           or HttpStatusCode.TooManyRequests =>
                (HttpStatusCode.ServiceUnavailable,
                 "Il servizio esterno è momentaneamente sovraccarico. Riprova tra qualche istante.",
                 LogLevel.Warning),

            HttpRequestException =>
                (HttpStatusCode.BadGateway,
                 "Errore nella comunicazione con il servizio esterno.", LogLevel.Error),

            // ATTENZIONE: .NET lancia InvalidOperationException anche per bug interni
            // (es. chiave API mancante). Meglio sostituirla con ArgumentException
            // dove l'errore dipende dall'utente, e togliere questo ramo.
            InvalidOperationException =>
                (HttpStatusCode.BadRequest, ex.Message, LogLevel.Warning),

            _ =>
                (HttpStatusCode.InternalServerError, "Si è verificato un errore interno.", LogLevel.Error)
        };

        private static async Task WriteErrorAsync(HttpContext context, HttpStatusCode statusCode, string message)
        {
            if (context.Response.HasStarted)
                return;

            context.Response.Clear();
            context.Response.StatusCode = (int)statusCode;

            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                error = message
            });
        }
    }
}