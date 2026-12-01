using esupplier.Models;
using esupplier.Repositorys.IRepositorys;
using Microsoft.Data.SqlClient;
using System.Data;

namespace esupplier.Repositorys
{
    /// <summary>
    /// Acceso a cfg_estado_servicio. Solo depende de IConfiguration para poder registrarse como singleton.
    /// </summary>
    public class EstadoServicioRepository : IEstadoServicioRepository
    {
        private const int TimeoutSegundos = 5;
        private readonly IConfiguration _configuration;

        public EstadoServicioRepository(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task<EstadoServicio> obtenerEstadoAsync(string idioma, CancellationToken cancellationToken = default)
        {
            await using var bdSql = new SqlConnection(_configuration.GetConnectionString("esupplier"));
            await bdSql.OpenAsync(cancellationToken);

            await using var bdComando = new SqlCommand("sp_obtenerEstadoServicio", bdSql)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = TimeoutSegundos
            };
            bdComando.Parameters.Add(new SqlParameter("@idioma", SqlDbType.VarChar, 2) { Value = idioma });

            await using var lector = await bdComando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
            {
                return null;
            }

            string activo = lector["servicio_activo"]?.ToString()?.Trim() ?? "1";
            string mensaje = lector["mensaje"] as string;
            string contacto = lector["contacto"] as string;

            // Solo '0' bloquea; cualquier otro valor se considera activo.
            return new EstadoServicio(activo != "0", mensaje, contacto);
        }
    }
}
