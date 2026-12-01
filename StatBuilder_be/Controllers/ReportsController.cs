using Microsoft.AspNetCore.Mvc;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;

namespace StatBuilder_be.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ReportsController : ControllerBase
    {
        private readonly PipelineReportingService _pipelineService;

        public ReportsController(PipelineReportingService pipelineService)
        {
            _pipelineService = pipelineService;
        }

        [HttpPost("pipeline")]
        public async Task<IActionResult> Pipeline([FromBody] PipelineRequest request) =>
            Ok(await _pipelineService.RunAsync(request));
    }
}