namespace esupplier.Models
{
    /// <summary>
    /// Estado del servicio leído de cfg_estado_servicio (una sola fila).
    /// Activo = false solo cuando la BD dice explícitamente servicio_activo = '0'.
    /// </summary>
    public sealed record EstadoServicio(bool Activo, string Mensaje, string Contacto)
    {
        /// <summary>Estado por defecto cuando no hay datos o no se pudo consultar: nunca bloquea.</summary>
        public static readonly EstadoServicio ActivoPorDefecto = new(true, null, null);
    }
}
