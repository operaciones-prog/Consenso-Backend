using esupplier.Models;
using esupplier.Services.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace esupplier.ResControllers
{
    /// <summary>
    /// Consulta pública (sin login) del estado del servicio. El front la llama antes de mostrar el login.
    /// Siempre responde 200: el bloqueo real lo aplica EstadoServicioMiddleware sobre el resto de la API.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [AllowAnonymous]
    public class EstadoServicioController : ControllerBase
    {
        private readonly IEstadoServicioService _estadoServicio;
        private readonly IHeaderService _headerService;

        public EstadoServicioController(IEstadoServicioService estadoServicio, IHeaderService headerService)
        {
            _estadoServicio = estadoServicio;
            _headerService = headerService;
        }

        [HttpGet]
        public async Task<ActionResult> obtenerEstado()
        {
            EstadoServicio estado = await _estadoServicio.obtenerEstadoAsync(_headerService.obtenerIdioma(), HttpContext.RequestAborted);

            string respuesta = new JObject
            {
                ["type"] = "S",
                ["data"] = new JObject
                {
                    ["activo"] = estado.Activo,
                    // Mensaje y contacto solo se exponen cuando está bloqueado.
                    ["mensaje"] = estado.Activo ? null : estado.Mensaje,
                    ["contacto"] = estado.Activo ? null : estado.Contacto
                }
            }.ToString(Formatting.None);

            return Content(respuesta, "application/json; charset=utf-8");
        }
    }
}
