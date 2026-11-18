using esupplier.Models;
using esupplier.Services.IServices;

namespace esupplier.Services
{
    /// <summary>
    /// Almacenamiento con proveedor de respaldo para la migración (p. ej. principal S3, respaldo OneDrive).
    /// - Escritura: siempre en el principal.
    /// - Lectura (descargar, info, existe, URL): primero el principal; solo si confirma que el archivo no existe, el respaldo.
    /// - Eliminación: en ambos, para que un archivo antiguo no quede vivo en el respaldo.
    /// Un error del principal (red, permisos) no se enmascara buscando en el respaldo.
    /// </summary>
    public class FileStorageConRespaldo : IFileStorageService
    {
        private readonly IFileStorageService _principal;
        private readonly IFileStorageService _respaldo;
        private readonly ILogger<FileStorageConRespaldo> _logger;

        public FileStorageConRespaldo(IFileStorageService principal, IFileStorageService respaldo, ILogger<FileStorageConRespaldo> logger)
        {
            _principal = principal;
            _respaldo = respaldo;
            _logger = logger;
        }

        public Task<FileUploadResult> UploadFileAsync(byte[] fileContent, string fileName, string folderPath)
        {
            return _principal.UploadFileAsync(fileContent, fileName, folderPath);
        }

        public async Task<FileDownloadResult> DownloadFileAsync(string filePath, string fileName)
        {
            FileDownloadResult resultado = await _principal.DownloadFileAsync(filePath, fileName);
            if (!resultado.NotFound)
            {
                return resultado;
            }

            _logger.LogInformation("{Archivo} no está en el almacenamiento principal; se busca en el respaldo", fileName);
            return await _respaldo.DownloadFileAsync(filePath, fileName);
        }

        public async Task<FileItem?> GetFileInfoAsync(string filePath, string fileName)
        {
            return await _principal.GetFileInfoAsync(filePath, fileName)
                ?? await _respaldo.GetFileInfoAsync(filePath, fileName);
        }

        public async Task<bool> FileExistsAsync(string filePath, string fileName)
        {
            return await GetFileInfoAsync(filePath, fileName) != null;
        }

        public async Task<string> GenerateDownloadUrlAsync(string filePath, string fileName, int expirationMinutes = 60)
        {
            if (await _principal.GetFileInfoAsync(filePath, fileName) != null)
            {
                return await _principal.GenerateDownloadUrlAsync(filePath, fileName, expirationMinutes);
            }
            return await _respaldo.GenerateDownloadUrlAsync(filePath, fileName, expirationMinutes);
        }

        public async Task<List<FileItem>> ListFilesAsync(string folderPath)
        {
            var lista = await _principal.ListFilesAsync(folderPath);
            var nombres = new HashSet<string>(lista.Select(x => x.Name), StringComparer.OrdinalIgnoreCase);
            try
            {
                lista.AddRange((await _respaldo.ListFilesAsync(folderPath)).Where(x => !nombres.Contains(x.Name)));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo listar {Carpeta} en el almacenamiento de respaldo", folderPath);
            }
            return lista;
        }

        public async Task<bool> DeleteFileAsync(string filePath, string fileName)
        {
            bool enPrincipal = await _principal.DeleteFileAsync(filePath, fileName);
            bool enRespaldo = await _respaldo.DeleteFileAsync(filePath, fileName);
            return enPrincipal || enRespaldo;
        }
    }
}
