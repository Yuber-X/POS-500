using System.Text.RegularExpressions;
using MySqlConnector;

namespace POS500.Data;

/// <summary>Resultado del diagnóstico de conexión al arrancar la app.</summary>
public enum EstadoBaseDatos
{
    /// <summary>Conecta y el esquema existe: se puede operar.</summary>
    Lista,

    /// <summary>El servidor responde pero la base de datos (o sus tablas) no existe.</summary>
    FaltaBaseDatos,

    /// <summary>Usuario/contraseña de la cadena de conexión rechazados.</summary>
    CredencialesInvalidas,

    /// <summary>MySQL no responde (servicio detenido, puerto o host incorrectos).</summary>
    SinServidor
}

/// <summary>
/// Diagnostica el estado de la base de datos al arrancar y permite crear el
/// esquema completo (patrón v1.0.1 de PrestControl). Diferencias POS-500:
///  - también ejecuta el seed de roles/permisos (002), obligatorio para operar;
///  - el esquema tiene TRIGGERS: los bloques DELIMITER $$ ... $$ se ejecutan
///    como comandos individuales (el protocolo no acepta DELIMITER).
/// Ambos scripts viajan embebidos: única fuente de verdad con scripts/db/.
/// </summary>
public class VerificadorBaseDatos
{
    private readonly string _cadenaConexion;

    public VerificadorBaseDatos(ConexionFactory fabrica) => _cadenaConexion = fabrica.CadenaConexion;

    /// <summary>Permite inyectar la cadena directamente (tests de integración).</summary>
    public VerificadorBaseDatos(string cadenaConexion) => _cadenaConexion = cadenaConexion;

    /// <summary>
    /// Advertencia de la última puesta al día que NO justifica cerrar la app
    /// (hoy: la cuenta de rescate que no se pudo sembrar). null si todo fue
    /// bien. Quien llama decide qué hacer con esto — normalmente, loguearlo.
    /// </summary>
    public string? AvisoUltimaActualizacion { get; private set; }

    public async Task<EstadoBaseDatos> VerificarAsync(CancellationToken ct = default)
    {
        try
        {
            await using var conexion = new MySqlConnection(_cadenaConexion);
            await conexion.OpenAsync(ct);

            await using var cmd = conexion.CreateCommand();
            cmd.CommandText = "SHOW TABLES LIKE 'usuario';";
            var tabla = await cmd.ExecuteScalarAsync(ct);
            return tabla is null ? EstadoBaseDatos.FaltaBaseDatos : EstadoBaseDatos.Lista;
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.UnknownDatabase)
        {
            return EstadoBaseDatos.FaltaBaseDatos;
        }
        catch (MySqlException ex) when (
            ex.ErrorCode == MySqlErrorCode.AccessDenied ||
            ex.ErrorCode == MySqlErrorCode.DatabaseAccessDenied)
        {
            return EstadoBaseDatos.CredencialesInvalidas;
        }
        catch (MySqlException)
        {
            return EstadoBaseDatos.SinServidor;
        }
    }

    /// <summary>
    /// Crea la base de datos (nombre tomado de la cadena de conexión), ejecuta el
    /// esquema (con triggers) y el seed de roles/permisos. Requiere un usuario
    /// MySQL con permisos CREATE y TRIGGER (root sí; el dedicado no, por diseño).
    /// </summary>
    public async Task CrearEsquemaAsync(CancellationToken ct = default)
    {
        var constructor = new MySqlConnectionStringBuilder(_cadenaConexion);
        var nombreBd = constructor.Database;
        if (string.IsNullOrEmpty(nombreBd) || !Regex.IsMatch(nombreBd, @"^[0-9A-Za-z$_]+$"))
            throw new InvalidOperationException(
                $"Nombre de base de datos no válido en la cadena de conexión: '{nombreBd}'.");

        constructor.Database = string.Empty;
        await using var conexion = new MySqlConnection(constructor.ConnectionString);
        await conexion.OpenAsync(ct);

        await using (var crear = conexion.CreateCommand())
        {
            // El nombre no puede parametrizarse en DDL; viene del App.config
            // local (no de entrada del usuario) y ya fue validado arriba.
            crear.CommandText =
                $"CREATE DATABASE IF NOT EXISTS `{nombreBd}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
            await crear.ExecuteNonQueryAsync(ct);
        }

        await conexion.ChangeDatabaseAsync(nombreBd, ct);

        foreach (var bloque in ObtenerBloquesEjecutables())
        {
            await using var cmd = conexion.CreateCommand();
            cmd.CommandText = bloque;
            cmd.CommandTimeout = 120;
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    /// <summary>
    /// Pone al día una base que YA existe, agregando las columnas que el
    /// esquema fue ganando después de crearla.
    ///
    /// <b>Por qué hace falta:</b> <see cref="CrearEsquemaAsync"/> solo corre
    /// cuando la base NO está. Sin esto, actualizar la aplicación sobre una
    /// instalación vieja hace que el primer <c>SELECT</c> pida una columna que
    /// no existe y la app no abra — con los datos intactos pero inalcanzables,
    /// que para el cliente es lo mismo que haberlos perdido.
    ///
    /// No es un sistema de migraciones: no lleva registro de versiones. Cada
    /// paso mira si la columna está y la agrega si falta, así que correrlo de
    /// más no hace nada. El día que esto crezca, conviene la tabla de
    /// migraciones de verdad.
    ///
    /// Nunca lanza: si el usuario de MySQL no puede hacer ALTER, se devuelve
    /// el motivo y quien llama decide. Tumbar el arranque acá sería peor que
    /// el problema que resuelve.
    /// </summary>
    /// <returns>null si todo quedó al día; el motivo si algo no se pudo aplicar.</returns>
    public async Task<string?> ActualizarEsquemaAsync(CancellationToken ct = default)
    {
        try
        {
            await using var conexion = new MySqlConnection(_cadenaConexion);
            await conexion.OpenAsync(ct);

            // 005 — comisión del vendedor. Las dos primeras van juntas porque
            // el porcentaje sin el interruptor no significa nada.
            await AsegurarColumnasAsync(conexion, "configuracion_negocio", "comision_activa",
                """
                ALTER TABLE configuracion_negocio
                  ADD COLUMN comision_activa     TINYINT(1)   NOT NULL DEFAULT 0 AFTER itbis_tasa,
                  ADD COLUMN comision_porcentaje DECIMAL(5,2) NOT NULL DEFAULT 0.00 AFTER comision_activa;
                """, ct);

            await AsegurarColumnasAsync(conexion, "configuracion_negocio", "comision_en_factura",
                """
                ALTER TABLE configuracion_negocio
                  ADD COLUMN comision_en_factura TINYINT(1) NOT NULL DEFAULT 0 AFTER comision_porcentaje;
                """, ct);

            // 006 — rol y cuenta de rescate del desarrollador.
            await AsegurarProgramadorAsync(conexion, ct);

            // 007 — precio de costo del producto (venta y costo separados).
            // 'precio' sigue siendo el precio de VENTA; 'precio_costo' es nuevo y
            // nullable (los productos viejos quedan con costo desconocido).
            await AsegurarColumnasAsync(conexion, "producto", "precio_costo",
                """
                ALTER TABLE producto
                  ADD COLUMN precio_costo DECIMAL(15,2) NULL AFTER precio;
                """, ct);

            // 008 — historial de reportes al técnico. CREATE TABLE IF NOT EXISTS
            // es idempotente por sí mismo, así que no necesita columna testigo.
            await AsegurarTablaAsync(conexion,
                """
                CREATE TABLE IF NOT EXISTS reporte_bug (
                  id              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
                  fecha_utc       DATETIME        NOT NULL DEFAULT (UTC_TIMESTAMP()),
                  usuario_id      BIGINT UNSIGNED NULL,
                  usuario_nombre  VARCHAR(120)    NOT NULL,
                  rol             VARCHAR(60)     NOT NULL,
                  origen          ENUM('cliente','programador') NOT NULL DEFAULT 'cliente',
                  pantalla        VARCHAR(80)     NOT NULL,
                  seccion         VARCHAR(120)    NOT NULL,
                  descripcion     TEXT            NOT NULL,
                  app_version     VARCHAR(20)     NOT NULL,
                  metadatos       MEDIUMTEXT      NULL,
                  enviado         TINYINT(1)      NOT NULL DEFAULT 0,
                  created_at      TIMESTAMP       NOT NULL DEFAULT CURRENT_TIMESTAMP,
                  PRIMARY KEY (id),
                  KEY ix_reporte_fecha (fecha_utc),
                  CONSTRAINT fk_reporte_usuario FOREIGN KEY (usuario_id)
                    REFERENCES usuario (id) ON DELETE SET NULL
                ) ENGINE=InnoDB;
                """, ct);

            return null;
        }
        catch (MySqlException ex)
        {
            return ex.Message;
        }
    }

    /// <summary>
    /// Siembra el rol Programador y la cuenta de rescate en una base que ya
    /// existía (006, 2026-10-01). Las bases nuevas lo reciben desde el seed 002.
    ///
    /// Es el mismo SQL de scripts/db/006_rol_y_usuario_programador.sql, acá sin
    /// USE ni SET NAMES —la base la decide la cadena de conexión— y escrito
    /// para poder correrse mil veces sin duplicar nada.
    ///
    /// NO TUMBA EL ARRANQUE SI FALLA: esto es una puerta de rescate, no algo
    /// que el cliente necesite para vender. Si el usuario de MySQL no puede
    /// insertar, queda un Warning en el log y la aplicación abre igual; sin
    /// este try/catch, un permiso faltante dejaría al cliente sin sistema por
    /// una comodidad nuestra.
    /// </summary>
    private async Task AsegurarProgramadorAsync(MySqlConnection conexion, CancellationToken ct)
    {
        // El hash es BCrypt cost 12 y la contraseña en claro NO está en el
        // repositorio: vive en "Claude Save\docs\Done\POS500_CodigosYAccesos_*.md".
        const string sql = """
            INSERT INTO rol (nombre, descripcion)
            SELECT 'Programador',
                   'Autoridad total del sistema — reservado al desarrollador. Solo otro Programador puede verlo o modificarlo.'
            FROM DUAL
            WHERE NOT EXISTS (
              SELECT 1 FROM (SELECT id FROM rol WHERE nombre = 'Programador') AS existente
            );

            INSERT IGNORE INTO rol_permiso (rol_id, permiso_id)
            SELECT r.id, p.id FROM rol r CROSS JOIN permiso p
            WHERE r.nombre = 'Programador';

            INSERT INTO usuario (username, password_hash, nombre, apellido, rol_id, activo)
            SELECT 'Yu',
                   '$2a$12$3K8yYsrCRdgaMSOGpnx9Ue7kFEP9128V9dDrdN3hdDMkHQN5JsVyi',
                   'Yuber', 'Santana',
                   (SELECT id FROM rol WHERE nombre = 'Programador' LIMIT 1),
                   1
            FROM DUAL
            WHERE EXISTS (SELECT 1 FROM rol WHERE nombre = 'Programador')
              AND NOT EXISTS (
                SELECT 1 FROM (SELECT id FROM usuario WHERE username = 'Yu') AS existente
              );
            """;

        try
        {
            await using var cmd = conexion.CreateCommand();
            cmd.CommandText = sql;
            cmd.CommandTimeout = 60;
            await cmd.ExecuteNonQueryAsync(ct);
        }
        catch (MySqlException ex)
        {
            // POS500.Data no referencia Serilog a propósito (la capa de datos no
            // escribe logs): se deja el aviso y lo registra App al arrancar.
            AvisoUltimaActualizacion =
                "No se pudo sembrar la cuenta de rescate del desarrollador " +
                $"(scripts/db/006): {ex.Message}";
        }
    }

    /// <summary>
    /// Ejecuta un DDL idempotente (CREATE TABLE IF NOT EXISTS / CREATE INDEX IF
    /// NOT EXISTS). No lleva testigo: el propio IF NOT EXISTS lo hace repetible.
    /// </summary>
    private static async Task AsegurarTablaAsync(MySqlConnection conexion, string ddl, CancellationToken ct)
    {
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = ddl;
        cmd.CommandTimeout = 120;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>
    /// Ejecuta el ALTER solo si la columna testigo falta. La columna testigo es
    /// la primera del bloque: o entran todas o no entró ninguna, porque el
    /// ALTER es un solo comando.
    /// </summary>
    private static async Task AsegurarColumnasAsync(MySqlConnection conexion,
        string tabla, string columnaTestigo, string alter, CancellationToken ct)
    {
        await using (var existe = conexion.CreateCommand())
        {
            existe.CommandText = """
                SELECT COUNT(*) FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = @tabla AND COLUMN_NAME = @columna;
                """;
            existe.Parameters.AddWithValue("@tabla", tabla);
            existe.Parameters.AddWithValue("@columna", columnaTestigo);
            if (Convert.ToInt64(await existe.ExecuteScalarAsync(ct)) > 0)
                return;
        }

        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = alter;
        cmd.CommandTimeout = 120;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>
    /// Prepara los scripts embebidos para ejecución por protocolo:
    ///  - retira CREATE DATABASE y USE (la BD la decide la cadena de conexión);
    ///  - la parte normal va en un solo batch multi-statement;
    ///  - cada trigger (entre DELIMITER $$ y DELIMITER ;) va como comando aparte.
    /// </summary>
    internal static List<string> ObtenerBloquesEjecutables()
    {
        var bloques = new List<string>();
        foreach (var recurso in new[] { "POS500.Data.001_create_schema.sql", "POS500.Data.002_seed_data.sql" })
        {
            var sql = LeerRecurso(recurso);
            sql = Regex.Replace(sql, @"CREATE DATABASE[^;]+;", string.Empty, RegexOptions.IgnoreCase);
            sql = Regex.Replace(sql, @"^\s*USE\s+[0-9A-Za-z$_]+\s*;", string.Empty,
                RegexOptions.IgnoreCase | RegexOptions.Multiline);

            // Separar la zona de triggers: DELIMITER $$ ... DELIMITER ;
            var partes = Regex.Split(sql, @"^\s*DELIMITER\s+\$\$\s*$", RegexOptions.Multiline);
            AgregarSiTieneContenido(bloques, partes[0]);

            for (var i = 1; i < partes.Length; i++)
            {
                var zona = Regex.Split(partes[i], @"^\s*DELIMITER\s+;\s*$", RegexOptions.Multiline);
                foreach (var trigger in zona[0].Split("$$", StringSplitOptions.RemoveEmptyEntries))
                    AgregarSiTieneContenido(bloques, trigger);
                if (zona.Length > 1)
                    AgregarSiTieneContenido(bloques, zona[1]);
            }
        }
        return bloques;
    }

    private static void AgregarSiTieneContenido(List<string> bloques, string sql)
    {
        // Un bloque de solo comentarios/espacios no es ejecutable
        var sinComentarios = Regex.Replace(sql, @"^\s*--.*$", string.Empty, RegexOptions.Multiline);
        if (!string.IsNullOrWhiteSpace(sinComentarios))
            bloques.Add(sql.Trim());
    }

    private static string LeerRecurso(string nombre)
    {
        var ensamblado = typeof(VerificadorBaseDatos).Assembly;
        using var flujo = ensamblado.GetManifestResourceStream(nombre)
            ?? throw new InvalidOperationException($"Recurso embebido '{nombre}' no encontrado.");
        using var lector = new StreamReader(flujo);
        return lector.ReadToEnd();
    }
}
