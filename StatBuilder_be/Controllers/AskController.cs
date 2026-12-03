using Microsoft.AspNetCore.Mvc;
using StatBuilder_be.ToolCalling.Models;
using StatBuilder_be.ToolCalling.Services;

namespace StatBuilder_be.Controllers;

/// <summary>
/// Endpoint principale dell'applicazione: riceve una domanda in linguaggio naturale
/// e la passa ad AskService, che sceglie il tool giusto (report, overview, descrizioni,
/// spiegazione, fuori ambito) e prepara la risposta.
/// </summary>
[Route("api/[controller]")]
[ApiController]
public class AskController : ControllerBase
{
    private readonly AskService _askService;

    /// <summary>Crea il controller con il service che gestisce le domande.</summary>
    public AskController(AskService askService)
    {
        _askService = askService;
    }

    /// <summary>
    /// Riceve la domanda dell'utente (con l'eventuale contesto) e restituisce la risposta prodotta da AskService.
    /// Il controller non sa quale tool è stato usato.
    /// </summary>
    /// <param name="body">Domanda dell'utente e report precedenti della sessione (opzionali).</param>
    /// <param name="ct">Token di cancellazione: si attiva se il client chiude la richiesta.</param>
    [HttpPost]
    public async Task<ActionResult<AskResponse>> Ask(
        [FromBody] AskRequest body,
        CancellationToken ct
    )
    {
        return Ok(await _askService.AskAsync(body.Question, body.Context, ct));
    }
}
