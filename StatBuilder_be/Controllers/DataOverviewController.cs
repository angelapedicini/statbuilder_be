using Microsoft.AspNetCore.Mvc;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;

namespace StatBuilder_be.Controllers
{
    /// <summary>
    /// Espone l'elenco dei dati disponibili (aree e campi con le loro etichette),
    /// usato dalla UI per mostrare all'utente cosa può chiedere.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class DataOverviewController : ControllerBase
    {
        private readonly DataOverviewService _service;

        /// <summary>Crea il controller con il service che fornisce le aree di dati.</summary>
        public DataOverviewController(DataOverviewService service)
        {
            _service = service;
        }

        /// <summary>Elenco delle aree di dati (tabelle) con le etichette dei campi, per la UI.</summary>
        [HttpGet]
        [ProducesResponseType(typeof(IReadOnlyList<DataAreaDto>), StatusCodes.Status200OK)]
        public ActionResult<IReadOnlyList<DataAreaDto>> GetAll()
        {
            return Ok(_service.GetAll());
        }
    }
}
