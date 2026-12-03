using Microsoft.AspNetCore.Mvc;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;

namespace StatBuilder_be.Controllers
{
    /// <summary>
    /// Esegue i report direttamente, senza passare dal modello: riceve una richiesta di pipeline
    /// già costruita (stadi, filtri, raggruppamenti) e restituisce le righe risultanti.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class ReportsController : ControllerBase
    {
        private readonly PipelineReportingService _pipelineService;

        /// <summary>Crea il controller con il service che valida ed esegue la pipeline.</summary>
        public ReportsController(PipelineReportingService pipelineService)
        {
            _pipelineService = pipelineService;
        }

        /// <summary>
        /// Valida ed esegue la richiesta di pipeline e restituisce le righe prodotte.
        /// Gli errori di validazione (ArgumentException) diventano un 400 tramite ErrorHandlerMiddleware.
        /// </summary>
        /// <param name="request">Pipeline da eseguire: tabelle, calcoli, filtri, raggruppamenti, ordinamento e limite.</param>
        [HttpPost("pipeline")]
        public async Task<IActionResult> Pipeline([FromBody] PipelineRequest request) =>
            Ok(await _pipelineService.RunAsync(request));
    }
}
