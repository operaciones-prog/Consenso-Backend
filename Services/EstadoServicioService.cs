using esupplier.Models;
using esupplier.Repositorys.IRepositorys;
using esupplier.Services.IServices;
using System.Collections.Concurrent;

namespace esupplier.Services
{
    /// <summary>
    /// Estado del servicio con caché en memoria (singleton).
    /// - Consulta la BD como máximo una vez cada EstadoServicio:CacheSegundos por idioma.
    /// - Si la consulta falla, usa el último estado conocido; si nunca se obtuvo, ACTIVO.
    /// - Solo bloquea cuando la BD dice explícitamente servicio_activo = '0'.
    /// </summary>
    public class EstadoServicioService : IEstadoServicioService
    {
        private sealed record Entrada(EstadoServicio Estado, DateTime ExpiraUtc);

        private readonly IEstadoServicioRepository _repository;
        private readonly ILogger<EstadoServicioService> _logger;
        private readonly TimeSpan _duracionCache;
        private readonly ConcurrentDictionary<string, Entrada> _cache = new(StringComparer.OrdinalIgnoreCase);
        private readonly SemaphoreSlim _refrescando = new(1, 1);

        public bool Habilitado { get; }

        public EstadoServicioService(IEstadoServicioRepository repository, IConfiguration configuration, ILogger<EstadoServicioService> logger)
        {
            _repository = repository;
            _logger = logger;
            Habilitado = configuration.GetValue("EstadoServicio:Habilitado", true);
            int segundos = configuration.GetValue("EstadoServicio:CacheSegundos", 60);
            _duracionCache = TimeSpan.FromSeconds(Math.Max(5, segundos));
        }

        public async Task<EstadoServicio> obtenerEstadoAsync(string idioma, CancellationToken cancellationToken = default)
        {
            if (!Habilitado)
            {
                return EstadoServicio.ActivoPorDefecto;
            }

            idioma = NormalizarIdioma(idioma);

            _cache.TryGetValue(idioma, out Entrada anterior);
            if (anterior != null && anterior.ExpiraUtc > DateTime.UtcNow)
            {
                return anterior.Estado;
            }

            // Un solo refresco a la vez; el resto usa el valor anterior mientras tanto (si existe).
            if (!await _refrescando.WaitAsync(anterior != null ? TimeSpan.Zero : TimeSpan.FromSeconds(6), cancellationToken))
            {
                return anterior?.Estado ?? EstadoServicio.ActivoPorDefecto;
            }

            try
            {
                // Otro hilo pudo haberlo refrescado mientras esperábamos.
                if (_cache.TryGetValue(idioma, out Entrada actual) && actual.ExpiraUtc > DateTime.UtcNow)
                {
                    return actual.Estado;
                }

                EstadoServicio estado = await _repository.obtenerEstadoAsync(idioma, cancellationToken)
                                        ?? EstadoServicio.ActivoPorDefecto;

                _cache[idioma] = new Entrada(estado, DateTime.UtcNow.Add(_duracionCache));
                return estado;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "No se pudo consultar el estado del servicio; se usa el último estado conocido o ACTIVO.");

                EstadoServicio respaldo = anterior?.Estado ?? EstadoServicio.ActivoPorDefecto;
                // Reintenta pronto, sin martillar la BD en cada petición.
                _cache[idioma] = new Entrada(respaldo, DateTime.UtcNow.AddSeconds(15));
                return respaldo;
            }
            finally
            {
                _refrescando.Release();
            }
        }

        private static string NormalizarIdioma(string idioma)
        {
            return string.Equals(idioma?.Trim(), "EN", StringComparison.OrdinalIgnoreCase) ? "EN" : "ES";
        }
    }
}
