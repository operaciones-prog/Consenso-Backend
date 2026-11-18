using esupplier.Config;
using esupplier.Services.IServices;
using Microsoft.Extensions.Options;

namespace esupplier.Services
{
    /// <summary>
    /// Factory para obtener el servicio de almacenamiento según configuración (Storage:Provider y Storage:FallbackProvider).
    /// </summary>
    public class FileStorageFactory
    {
        public const string OneDrive = "ONEDRIVE";
        public const string S3 = "S3";

        private readonly IServiceProvider _serviceProvider;
        private readonly StorageSettings _storageSettings;

        public FileStorageFactory(
            IServiceProvider serviceProvider,
            IOptions<StorageSettings> storageSettings)
        {
            _serviceProvider = serviceProvider;
            _storageSettings = storageSettings.Value;
        }

        /// <summary>
        /// Servicio configurado: el principal, envuelto con el respaldo si Storage:FallbackProvider
        /// está definido y es distinto del principal.
        /// </summary>
        public IFileStorageService GetStorageService()
        {
            IFileStorageService principal = GetStorageService(_storageSettings.Provider);

            string respaldo = Normalizar(_storageSettings.FallbackProvider);
            if (respaldo.Length == 0 || respaldo == Normalizar(_storageSettings.Provider))
            {
                return principal;
            }

            return new FileStorageConRespaldo(
                principal,
                GetStorageService(respaldo),
                _serviceProvider.GetRequiredService<ILogger<FileStorageConRespaldo>>());
        }

        public IFileStorageService GetStorageService(string provider)
        {
            return Normalizar(provider) switch
            {
                S3 => _serviceProvider.GetRequiredService<S3StorageService>(),
                OneDrive => _serviceProvider.GetRequiredService<OneDriveStorageService>(),
                _ => throw new NotSupportedException($"Storage provider '{provider}' no está soportado")
            };
        }

        public string GetCurrentProvider()
        {
            return _storageSettings.Provider;
        }

        /// <summary>Lanza excepción al arrancar si Provider o FallbackProvider tienen un valor no soportado.</summary>
        public static void ValidarConfiguracion(StorageSettings settings)
        {
            string principal = Normalizar(settings.Provider);
            if (principal != S3 && principal != OneDrive)
            {
                throw new InvalidOperationException($"Storage:Provider '{settings.Provider}' no está soportado (use OneDrive o S3).");
            }

            string respaldo = Normalizar(settings.FallbackProvider);
            if (respaldo.Length > 0 && respaldo != S3 && respaldo != OneDrive)
            {
                throw new InvalidOperationException($"Storage:FallbackProvider '{settings.FallbackProvider}' no está soportado (use OneDrive, S3 o vacío).");
            }
        }

        private static string Normalizar(string? provider)
        {
            return (provider ?? "").Trim().ToUpperInvariant();
        }
    }
}
