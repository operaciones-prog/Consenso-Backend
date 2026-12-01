using esupplier.Models;

namespace esupplier.Repositorys.IRepositorys
{
    public interface IEstadoServicioRepository
    {
        /// <summary>
        /// Ejecuta sp_obtenerEstadoServicio. Devuelve null si la tabla no tiene filas.
        /// Lanza excepción si la BD no responde o el SP/tabla no existe.
        /// </summary>
        Task<EstadoServicio> obtenerEstadoAsync(string idioma, CancellationToken cancellationToken = default);
    }
}
