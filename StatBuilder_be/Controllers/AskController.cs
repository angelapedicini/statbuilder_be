using Microsoft.AspNetCore.Mvc;
using StatBuilder_be.ToolCalling.Models;
using StatBuilder_be.ToolCalling.Services;

namespace StatBuilder_be.Controllers;

[Route("api/[controller]")]
[ApiController]
public class AskController : ControllerBase
{
    private readonly AskService _askService;

    public AskController(AskService askService)
    {
        _askService = askService;
    }

    /// <summary>
    /// Riceve la domanda dell'utente (con l'eventuale contesto) e restituisce la risposta prodotta da AskService.
    /// Il controller non sa quale tool è stato usato.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<AskResponse>> Ask([FromBody] AskRequest body, CancellationToken ct)
    {
        return Ok(await _askService.AskAsync(body.Question, body.Context, ct));
    }
}