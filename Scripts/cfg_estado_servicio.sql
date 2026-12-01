/* =============================================================================
   ESTADO DEL SERVICIO (bloqueo de la aplicación por falta de pago)
   -----------------------------------------------------------------------------
   - Tabla de UNA sola fila que controla toda la aplicación.
   - servicio_activo = '1' -> la aplicación funciona normal.
   - servicio_activo = '0' -> el backend responde 402 y el front muestra el aviso.
   - Independiente: no modifica ni referencia tablas/SP existentes.
   - Idempotente: se puede ejecutar más de una vez sin error ni duplicados.
   ============================================================================= */

USE DBESUPPLIER;
GO

/* -----------------------------------------------------------------------------
   1. TABLA
   ----------------------------------------------------------------------------- */
IF OBJECT_ID('dbo.cfg_estado_servicio', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.cfg_estado_servicio (
        reg_id                   INT          NOT NULL
            CONSTRAINT PK_cfg_estado_servicio PRIMARY KEY
            CONSTRAINT CK_cfg_estado_servicio_unica_fila CHECK (reg_id = 1),   -- garantiza una sola fila
        servicio_activo          CHAR(1)      NOT NULL
            CONSTRAINT DF_cfg_estado_servicio_activo DEFAULT ('1')
            CONSTRAINT CK_cfg_estado_servicio_activo CHECK (servicio_activo IN ('0', '1')),
        mensaje                  VARCHAR(500) NULL,   -- texto del aviso (español)
        mensaje_en               VARCHAR(500) NULL,   -- texto del aviso (inglés); si es NULL se usa el español
        contacto                 VARCHAR(200) NULL,   -- correo / teléfono que se muestra en el aviso
        reg_fecha_creacion       DATETIME     NOT NULL
            CONSTRAINT DF_cfg_estado_servicio_fec_crea DEFAULT (GETDATE()),
        reg_usuario_creacion     VARCHAR(50)  NOT NULL
            CONSTRAINT DF_cfg_estado_servicio_usu_crea DEFAULT ('admin'),
        reg_fecha_modificacion   DATETIME     NULL,
        reg_usuario_modificacion VARCHAR(50)  NULL
    );
END
GO

/* -----------------------------------------------------------------------------
   2. FILA INICIAL (ACTIVO) — solo si no existe
   ----------------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM dbo.cfg_estado_servicio WHERE reg_id = 1)
BEGIN
    INSERT INTO dbo.cfg_estado_servicio (reg_id, servicio_activo, mensaje, mensaje_en, contacto)
    VALUES (
        1,
        '1',
        'El servicio se encuentra suspendido temporalmente por un pago pendiente. Comuníquese con el área de soporte para regularizarlo.',
        'The service is temporarily suspended due to a pending payment. Please contact support to resolve it.',
        NULL
    );
END
GO

/* -----------------------------------------------------------------------------
   3. STORED PROCEDURE
   - Devuelve 1 fila. Si la tabla está vacía devuelve 0 filas: el backend
     lo interpreta como ACTIVO (nunca bloquea por ausencia de datos).
   ----------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.sp_obtenerEstadoServicio (
    @idioma VARCHAR(2) = 'ES'
)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        servicio_activo,
        CASE WHEN @idioma = 'EN' THEN COALESCE(mensaje_en, mensaje)
             ELSE mensaje END AS mensaje,
        contacto
    FROM dbo.cfg_estado_servicio
    WHERE reg_id = 1;
END
GO

/* -----------------------------------------------------------------------------
   4. VERIFICACIÓN
   ----------------------------------------------------------------------------- */
EXEC dbo.sp_obtenerEstadoServicio @idioma = 'ES';
EXEC dbo.sp_obtenerEstadoServicio @idioma = 'EN';
GO


/* =============================================================================
   USO MANUAL (no se ejecuta; copiar y correr cuando se necesite)
   =============================================================================

-- BLOQUEAR
UPDATE dbo.cfg_estado_servicio
   SET servicio_activo = '0',
       reg_fecha_modificacion = GETDATE(),
       reg_usuario_modificacion = 'admin'
 WHERE reg_id = 1;

-- DESBLOQUEAR
UPDATE dbo.cfg_estado_servicio
   SET servicio_activo = '1',
       reg_fecha_modificacion = GETDATE(),
       reg_usuario_modificacion = 'admin'
 WHERE reg_id = 1;

-- CAMBIAR MENSAJE / CONTACTO
UPDATE dbo.cfg_estado_servicio
   SET mensaje   = '...',
       contacto  = 'soporte@dominio.com / +51 999 999 999',
       reg_fecha_modificacion = GETDATE(),
       reg_usuario_modificacion = 'admin'
 WHERE reg_id = 1;

-- REVERTIR TODO (elimina la funcionalidad de la BD)
DROP PROCEDURE IF EXISTS dbo.sp_obtenerEstadoServicio;
DROP TABLE     IF EXISTS dbo.cfg_estado_servicio;

============================================================================= */
