using Microsoft.AspNetCore.Mvc;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;

namespace StatBuilder_be.Controllers
{
    /// <summary>
    /// Espone le descrizioni di tabelle e campi (cosa contengono e come si usano),
    /// cercate per nome logico.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class FieldDescriptionController : ControllerBase
    {
        private readonly FieldDescriptionService _service;

        /// <summary>Crea il controller con il service che fornisce le descrizioni.</summary>
        public FieldDescriptionController(FieldDescriptionService service)
        {
            _service = service;
        }

        /// <summary>Descrizione e note di tabelle o campi, dati i nomi logici (es. "orders", "orders.freight").</summary>
        /// <param name="request">Nomi logici da descrivere; deve contenerne almeno uno.</param>
        [HttpPost]
        [ProducesResponseType(typeof(IReadOnlyList<FieldDescriptionDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public ActionResult<IReadOnlyList<FieldDescriptionDto>> Describe(
            [FromBody] DescribeFieldsRequest request
        )
        {
            if (request.Names == null || request.Names.Count == 0)
                return BadRequest("Indica almeno un nome.");

            return Ok(_service.Describe(request.Names));
        }
    }

    /// <summary>Corpo della richiesta a /api/fielddescription.</summary>
    /// <param name="Names">Nomi logici di tabelle o campi: 'tabella' oppure 'tabella.campo'.</param>
    public record DescribeFieldsRequest(List<string>? Names);
}
