using esupplier.Models;
using esupplier.Services.IServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace esupplier.Middleware
{
    /// <summary>
    /// Bloquea toda la API con HTTP 402 cuando cfg_estado_servicio.servicio_activo = '0'.
    /// Excepciones: preflight CORS (OPTIONS), el endpoint de consulta del estado y Swagger.
    /// Va después de UseCors para que la respuesta 402 lleve las cabeceras CORS y el navegador pueda leerla.
    /// </summary>
    public class EstadoServicioMiddleware
    {
        public const string CodigoBloqueo = "SERVICIO_SUSPENDIDO";

        private static readonly PathString[] RutasLibres =
        {
            new("/api/EstadoServicio"),
            new("/swagger")
        };

        private readonly RequestDelegate _next;

        public EstadoServicioMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, IEstadoServicioService estadoServicio)
        {
            if (!estadoServicio.Habilitado || EsLibre(context.Request))
            {
                await _next(context);
                return;
            }

            string idioma = context.Request.Headers["Idioma"].ToString();
            EstadoServicio estado = await estadoServicio.obtenerEstadoAsync(idioma, context.RequestAborted);

            if (estado.Activo)
            {
                await _next(context);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status402PaymentRequired;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsync(CrearRespuestaBloqueo(estado));
        }

        public static string CrearRespuestaBloqueo(EstadoServicio estado)
        {
            return new JObject
            {
                ["message"] = estado.Mensaje ?? "",
                ["type"] = "E",
                ["code"] = CodigoBloqueo,
                ["data"] = new JObject
                {
                    ["activo"] = false,
                    ["mensaje"] = estado.Mensaje,
                    ["contacto"] = estado.Contacto
                }
            }.ToString(Formatting.None);
        }

        private static bool EsLibre(HttpRequest request)
        {
            if (HttpMethods.IsOptions(request.Method))
            {
                return true;
            }

            foreach (var ruta in RutasLibres)
            {
                if (request.Path.StartsWithSegments(ruta, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
