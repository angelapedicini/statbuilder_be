using Microsoft.AspNetCore.Mvc;

namespace StatBuilder_be.Controllers
{
    /// <summary>
    /// Endpoint leggero usato dal frontend per risvegliare l'applicazione quando il servizio
    /// è andato in sospensione (per esempio sul piano gratuito di Render).
    /// Non usa database né modelli: serve solo a far partire il processo web.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class PingController : ControllerBase
    {
        /// <summary>Risponde appena il processo è in ascolto, senza dipendenze esterne.</summary>
        [HttpGet]
        public IActionResult Ping()
        {
            return Ok(new { status = "ok" });
        }
    }
}
