using esupplier.Models;

namespace esupplier.Services.IServices
{
    public interface IEstadoServicioService
    {
        /// <summary>
        /// Indica si el control de estado está habilitado (appsettings EstadoServicio:Habilitado).
        /// </summary>
        bool Habilitado { get; }

        /// <summary>
        /// Estado actual con caché en memoria. Nunca lanza excepción: ante cualquier error
        /// devuelve el último estado conocido o, si no hay, ACTIVO.
        /// </summary>
        Task<EstadoServicio> obtenerEstadoAsync(string idioma, CancellationToken cancellationToken = default);
    }
}
