using Microsoft.AspNetCore.Mvc;
using StatBuilder_be.Report.Services;
using StatBuilder_be.Report.Models;


namespace StatBuilder_be.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DataOverviewController : ControllerBase
    {
        private readonly DataOverviewService _service;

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

