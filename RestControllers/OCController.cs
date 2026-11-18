using System.Globalization;
using System.IO.Compression;
using esupplier.Models;
using esupplier.Models.Response;
using esupplier.Services;
using esupplier.Services.IServices;
using esupplier.Utils;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;

namespace esupplier.RestControllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class OCController : ControllerBase
    {
        // Lambda/API Gateway no puede devolver respuestas mayores (~6 MB con base64)
        private const long TamanoMaximoDescargaMasivaBytes = 4 * 1024 * 1024;

        private readonly IOCService _OCService;
        private readonly IConfiguracionService _ConfiguracionService;
        private readonly IConfiguration _configuration;
        private readonly IProveedorService _proveedorService;
        private readonly IFileStorageService _storage;
        private readonly ILogger<OCController> _logger;

        public OCController(IOCService ocService, IConfiguracionService configuracionService, IConfiguration configuration,
            IProveedorService proveedorService, IFileStorageService storage, ILogger<OCController> logger)
        {
            _OCService = ocService;
            _ConfiguracionService = configuracionService;
            _configuration = configuration;
            _proveedorService = proveedorService;
            // OneDrive o S3 según Storage:Provider (con respaldo de lectura si Storage:FallbackProvider está definido)
            _storage = storage;
            _logger = logger;
        }

        [HttpPost("buscarOC")]
        public async Task<ActionResult> buscarOC()
        {
            try
            {
                JObject jObject = await JsonUtil.LeerBodyAsync(Request);
                Mensaje msj = _OCService.buscarOC(jObject);
                return Ok(ApiRespuesta.DesdeMensajeConObjeto(msj));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/buscarOC"));
            }
        }

        [HttpPost("registrarOCHistorico")]
        public async Task<ActionResult> registrarOCHistorico()
        {
            try
            {
                JObject jObject = await JsonUtil.LeerBodyAsync(Request);
                Mensaje msj = _OCService.registrarOCHistorico(jObject);
                return Ok(ApiRespuesta.DesdeMensaje(msj));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/registrarOCHistorico"));
            }
        }

        [HttpPost("registrarOC")]
        public async Task<ActionResult> registrarOC()
        {
            try
            {
                JObject jObject = await JsonUtil.LeerBodyAsync(Request);
                Mensaje msj = _OCService.registrarOC(jObject);
                return Ok(ApiRespuesta.DesdeMensaje(msj));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/registrarOC"));
            }
        }

        [HttpPost("leerOC")]
        public async Task<ActionResult> leerOC()
        {
            try
            {
                JObject jObject = await JsonUtil.LeerBodyAsync(Request);
                Mensaje msj = _OCService.leerOC(jObject);
                return Ok(ApiRespuesta.DesdeMensaje(msj));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/leerOC"));
            }
        }

        [HttpGet("obtenerTipoOC")]
        public ActionResult obtenerTipoOC()
        {
            try
            {
                Mensaje msj = _OCService.obtenerTipoOC();
                return Ok(ApiRespuesta.DesdeMensajeConObjeto(msj));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/obtenerTipoOC"));
            }
        }

        [HttpPost("subirOneDriveOc")]
        public async Task<ActionResult> SubirOneDriveOc()
        {
            try
            {
                JObject jObject = await JsonUtil.LeerBodyAsync(Request);

                if (jObject["file"] is not JObject file)
                {
                    throw new CampoRequeridoException("file");
                }

                string fileName = ArchivoUtil.NombreSeguro(JsonUtil.Requerido(file, "fileName"));
                byte[] byteArray = ArchivoUtil.DecodificarBase64(JsonUtil.Requerido(file, "fileContent"));

                string proveedor = ArchivoUtil.SegmentoSeguro(JsonUtil.Requerido(jObject, "proveedor").Trim());
                string indicador = JsonUtil.Requerido(jObject, "indicador").Trim();
                string oc = ArchivoUtil.SegmentoSeguro(JsonUtil.Requerido(jObject, "oc").Trim());
                string sociedad = ArchivoUtil.SegmentoSeguro(JsonUtil.Requerido(jObject, "sociedad").Trim());

                string formattedDate = FechaUtil.AhoraEcuador().ToString("ddMMyyyyHHmmss", CultureInfo.InvariantCulture);
                string nombre_registro = oc + "_" + formattedDate + "_" + fileName;

                // Carpeta base por sociedad e indicador (constante RUTA_{sociedad})
                JObject jObjectConstantes = new JObject();
                jObjectConstantes["adm_cliente_id"] = Constantes.ADM_CLIENTE;
                jObjectConstantes["tipo_constante"] = "RUTA_" + sociedad;
                jObjectConstantes["codigo_constante"] = indicador;

                string ruta = _configuration["OneDrive:temporal"];
                foreach (JObject item in ListarDesdeMensaje(_ConfiguracionService.listarConstantes(jObjectConstantes), "constantes"))
                {
                    ruta = (string)item["valor_constante"];
                }

                JObject jObjectProv = new JObject();
                jObjectProv["adm_cliente_id"] = Constantes.ADM_CLIENTE;
                jObjectProv["sociedad"] = sociedad;
                jObjectProv["codigo_proveedor"] = proveedor;
                jObjectProv["identificacion_fiscal"] = "";
                jObjectProv["denominacion_fiscal"] = "";

                string nombProv = "";
                foreach (JObject item in ListarDesdeMensaje(_proveedorService.buscarProveedor(jObjectProv), "proveedores"))
                {
                    nombProv = (string)item["denominacion_fiscal"];
                }

                ruta += proveedor + " " + nombProv + "/";
                if (indicador.ToUpperInvariant() == "EXT")
                {
                    ruta += oc + "/";
                }

                FileUploadResult subida = await _storage.UploadFileAsync(byteArray, nombre_registro, ruta);
                if (!subida.Success)
                {
                    _logger.LogWarning("No se pudo subir el archivo {Archivo} de la OC {Oc}: {Error}", nombre_registro, oc, subida.ErrorMessage);
                    return Ok(ApiRespuesta.Error("error al subir el archivo"));
                }

                Mensaje msj = _OCService.registrarArchivoOc(oc, ruta, fileName, nombre_registro, indicador, sociedad, Constantes.ADM_CLIENTE);
                if (msj.tipo.Equals("S"))
                {
                    return Ok(ApiRespuesta.ExitoConObjeto("Se subio el archivo correctamente", msj.data));
                }

                // No quedó registrado en BD: se elimina del almacenamiento para no dejar huérfanos
                if (!await _storage.DeleteFileAsync(ruta, nombre_registro))
                {
                    _logger.LogError("No se pudo eliminar el archivo huérfano {Ruta}{Archivo}", ruta, nombre_registro);
                }
                return Ok(ApiRespuesta.Error(msj.mensaje));
            }
            catch (CampoRequeridoException ex)
            {
                return Ok(ApiRespuesta.Error(ex.Message));
            }
            catch (ArgumentException ex)
            {
                return Ok(ApiRespuesta.Error(ex.Message));
            }
            catch (FormatException)
            {
                return Ok(ApiRespuesta.Error("El contenido del archivo no es un base64 válido."));
            }
            catch (Exception ex)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, ex, "OC/subirOneDriveOc"));
            }
        }

        [HttpGet("descargarArchivo/{id}")]
        public async Task<IActionResult> DescargarArchivo([FromRoute] int id)
        {
            try
            {
                Mensaje msj = _OCService.buscarArchivoOc(id);
                string ruta = "";
                string nombre = "";
                foreach (JObject item in ListarDesdeMensaje(msj, "archivo"))
                {
                    ruta = (string)item["ruta"];
                    nombre = (string)item["nombre"];
                }

                if (string.IsNullOrEmpty(nombre) || !DividirRuta(ruta, out string carpeta, out string archivo))
                {
                    return NotFound();
                }

                FileDownloadResult descarga = await _storage.DownloadFileAsync(carpeta, archivo);
                if (descarga.Success && descarga.FileStream != null)
                {
                    // FileStreamResult libera el stream al terminar la respuesta
                    return File(descarga.FileStream, "application/octet-stream", nombre);
                }

                if (descarga.NotFound)
                {
                    // No existe en ningún almacenamiento configurado: se depura el registro
                    _logger.LogWarning("El archivo {Id} ({Ruta}) no existe en el almacenamiento; se elimina el registro", id, ruta);
                    _OCService.eliminarArchivoOc(id, Constantes.ADM_CLIENTE);
                }
                else
                {
                    _logger.LogWarning("No se pudo descargar el archivo {Id} ({Ruta}): {Error}", id, ruta, descarga.ErrorMessage);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al descargar el archivo de OC {Id}", id);
            }

            // Si no se puede descargar el archivo, devolver un error
            return NotFound();
        }

        [HttpGet("descargarMasiva/{sociedad}/{oc}")]
        public async Task<IActionResult> DescargarMasiva([FromRoute] string sociedad, [FromRoute] string oc)
        {
            try
            {
                Mensaje msj = _OCService.listarArchivoOc(oc, sociedad, true);
                if (msj == null || msj.tipo != "S")
                {
                    return NotFound();
                }

                var archivos = new List<(string Carpeta, string Archivo, string Nombre)>();
                long tamanoTotal = 0;

                foreach (JObject item in ListarDesdeMensaje(msj, "archivo"))
                {
                    string ruta = (string)item["ruta"];
                    string nombre = (string)item["nombre"];
                    int id = (int)item["reg_id"];
                    if (!DividirRuta(ruta, out string carpeta, out string archivo))
                    {
                        _logger.LogWarning("Ruta inválida para el archivo {Id}: {Ruta}", id, ruta);
                        continue;
                    }

                    try
                    {
                        FileItem info = await _storage.GetFileInfoAsync(carpeta, archivo);
                        if (info == null)
                        {
                            _logger.LogWarning("El archivo {Id} ({Ruta}) no existe en el almacenamiento; se elimina el registro", id, ruta);
                            _OCService.eliminarArchivoOc(id, Constantes.ADM_CLIENTE);
                            continue;
                        }
                        archivos.Add((carpeta, archivo, nombre));
                        tamanoTotal += info.Size ?? 0;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error al obtener el archivo {Id} ({Ruta}) del almacenamiento", id, ruta);
                    }
                }

                if (tamanoTotal > TamanoMaximoDescargaMasivaBytes)
                {
                    return ExcedeTamanoMasiva(oc, tamanoTotal);
                }

                var contenidos = new List<byte[]>(archivos.Count);
                tamanoTotal = 0;
                foreach (var (carpeta, archivo, _) in archivos)
                {
                    FileDownloadResult descarga = await _storage.DownloadFileAsync(carpeta, archivo);
                    if (!descarga.Success || descarga.FileStream == null)
                    {
                        throw new InvalidOperationException($"No se pudo descargar {carpeta}{archivo}: {descarga.ErrorMessage}");
                    }

                    using (var fileStream = descarga.FileStream)
                    using (var memoryStream = new MemoryStream())
                    {
                        await fileStream.CopyToAsync(memoryStream);
                        contenidos.Add(memoryStream.ToArray());
                    }

                    // Control adicional por si el almacenamiento no informó el tamaño
                    tamanoTotal += contenidos[^1].LongLength;
                    if (tamanoTotal > TamanoMaximoDescargaMasivaBytes)
                    {
                        return ExcedeTamanoMasiva(oc, tamanoTotal);
                    }
                }

                byte[] byteZip;
                using (var memoryStream = new MemoryStream())
                {
                    using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
                    {
                        for (int i = 0; i < archivos.Count; i++)
                        {
                            // Solo el nombre, sin rutas, para que el zip no extraiga fuera de su carpeta
                            string nombreEntrada = Path.GetFileName((archivos[i].Nombre ?? "archivo").Replace('\\', '/'));
                            var zipEntry = archive.CreateEntry((i + 1) + "_" + nombreEntrada);
                            using (var entryStream = zipEntry.Open())
                            {
                                entryStream.Write(contenidos[i], 0, contenidos[i].Length);
                            }
                        }
                    }
                    byteZip = memoryStream.ToArray();
                }

                return File(byteZip, "application/octet-stream", oc + "_files.zip");
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    ApiRespuesta.ErrorInesperado(_logger, ex, "OC/descargarMasiva"));
            }
        }

        [HttpGet("listarArchivo/{sociedad}/{oc}")]
        public ActionResult listarArchivo([FromRoute] string sociedad, [FromRoute] string oc)
        {
            try
            {
                Mensaje msj = _OCService.listarArchivoOc(oc, sociedad, false);
                return Ok(ApiRespuesta.DesdeMensajeConObjeto(msj));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/listarArchivo"));
            }
        }

        // "elimnarArchivo" (con la errata) lo usa el frontend actual; "eliminarArchivo" con DELETE es el alias correcto
        [HttpGet("elimnarArchivo/{id}")]
        [HttpDelete("eliminarArchivo/{id}")]
        public async Task<ActionResult> EliminarArchivo([FromRoute] int id)
        {
            try
            {
                Mensaje msj = _OCService.buscarArchivoOc(id);
                string ruta = "";
                foreach (JObject item in ListarDesdeMensaje(msj, "archivo"))
                {
                    ruta = (string)item["ruta"];
                }

                if (!DividirRuta(ruta, out string carpeta, out string archivo))
                {
                    return Ok(ApiRespuesta.Error("archivo no encontrado"));
                }

                // Primero BD: si luego falla el almacenamiento solo queda un archivo sin referencia (se registra en log)
                Mensaje eliminarM = _OCService.eliminarArchivoOc(id, Constantes.ADM_CLIENTE);
                if (!eliminarM.tipo.Equals("S"))
                {
                    return Ok(ApiRespuesta.Error(eliminarM.mensaje));
                }

                if (!await _storage.DeleteFileAsync(carpeta, archivo))
                {
                    _logger.LogWarning("El archivo {Ruta} no se eliminó del almacenamiento (no existía o hubo error); queda sin referencia en BD", ruta);
                }

                return Ok(ApiRespuesta.Exito(eliminarM.mensaje));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/eliminarArchivo"));
            }
        }

        [HttpGet("notificarOCPendiente")]
        [HttpPost("notificarOCPendiente")]
        public ActionResult notificarOCPendiente()
        {
            try
            {
                Mensaje msj = _OCService.notificarOCPendiente();
                return Ok(ApiRespuesta.DesdeMensaje(msj));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/notificarOCPendiente"));
            }
        }

        [HttpPost("obtenerOC")]
        public async Task<ActionResult> obtenerOC()
        {
            try
            {
                JObject jObject = await JsonUtil.LeerBodyAsync(Request);
                Mensaje msj = await _OCService.obtenerOC(jObject);
                return Ok(ApiRespuesta.DesdeMensajeConObjeto(msj));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/obtenerOC"));
            }
        }

        [HttpPost("obtenerOCHistorico")]
        public async Task<ActionResult> obtenerOCHistorico()
        {
            try
            {
                JObject jObject = await JsonUtil.LeerBodyAsync(Request);
                Mensaje msj = await _OCService.obtenerOCHistorico(jObject);
                return Ok(ApiRespuesta.DesdeMensajeConObjeto(msj));
            }
            catch (Exception e)
            {
                return Ok(ApiRespuesta.ErrorInesperado(_logger, e, "OC/obtenerOCHistorico"));
            }
        }

        // ===== Utilitarios =====

        /// <summary>Devuelve el arreglo <paramref name="propiedad"/> de msj.data, o vacío si el mensaje es de error o no trae datos.</summary>
        private static IEnumerable<JObject> ListarDesdeMensaje(Mensaje msj, string propiedad)
        {
            if (msj == null || msj.tipo != "S" || string.IsNullOrWhiteSpace(msj.data))
            {
                return Enumerable.Empty<JObject>();
            }
            JArray arreglo = JObject.Parse("{" + msj.data + "}")[propiedad] as JArray;
            return arreglo?.OfType<JObject>() ?? Enumerable.Empty<JObject>();
        }

        /// <summary>
        /// Divide la ruta completa guardada en BD (carpeta + nombre registrado, la misma que usaba OneDrive) en carpeta y archivo.
        /// Devuelve false si la ruta está vacía o termina en '/', es decir, si no apunta a un archivo.
        /// </summary>
        private static bool DividirRuta(string ruta, out string carpeta, out string archivo)
        {
            carpeta = "";
            archivo = "";
            if (string.IsNullOrWhiteSpace(ruta)) return false;

            string normalizada = ruta.Replace('\\', '/');
            int ultima = normalizada.LastIndexOf('/');
            carpeta = ultima >= 0 ? normalizada.Substring(0, ultima + 1) : "";
            archivo = normalizada.Substring(ultima + 1);
            return archivo.Length > 0;
        }

        private ObjectResult ExcedeTamanoMasiva(string oc, long tamano)
        {
            _logger.LogWarning("Descarga masiva de la OC {Oc} excede el límite ({Tamano} bytes)", oc, tamano);
            string mensaje = $"Los archivos de la OC superan el tamaño máximo de descarga masiva ({TamanoMaximoDescargaMasivaBytes / (1024 * 1024)} MB). Descárguelos individualmente.";
            return StatusCode(StatusCodes.Status413PayloadTooLarge, ApiRespuesta.Error(mensaje));
        }
    }
}
