using MySqlConnector;
using POS500.Common;
using POS500.Models;

namespace POS500.Data;

/// <summary>
/// Historial de reportes al técnico. La tabla es inmutable: solo INSERT y
/// SELECT (igual que auditoría). El apartado oculto del programador la lee
/// completa; el cliente nunca la ve.
/// </summary>
public class ReporteBugRepository
{
    private readonly ConexionFactory _factory;

    public ReporteBugRepository(ConexionFactory factory) => _factory = factory;

    /// <summary>Inserta el reporte y devuelve su id.</summary>
    public async Task<long> InsertarAsync(ReporteBug r, CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"""
            INSERT INTO {DbNames.ReporteBug}
                (fecha_utc, usuario_id, usuario_nombre, rol, origen, pantalla, seccion,
                 descripcion, app_version, metadatos, enviado)
            VALUES
                (@fecha, @usuarioId, @usuarioNombre, @rol, @origen, @pantalla, @seccion,
                 @descripcion, @appVersion, @metadatos, @enviado);
            SELECT LAST_INSERT_ID();
            """;
        cmd.Parameters.AddWithValue("@fecha", r.FechaUtc);
        cmd.Parameters.AddWithValue("@usuarioId", (object?)r.UsuarioId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@usuarioNombre", r.UsuarioNombre);
        cmd.Parameters.AddWithValue("@rol", r.Rol);
        cmd.Parameters.AddWithValue("@origen", OrigenADb(r.Origen));
        cmd.Parameters.AddWithValue("@pantalla", r.Pantalla);
        cmd.Parameters.AddWithValue("@seccion", r.Seccion);
        cmd.Parameters.AddWithValue("@descripcion", r.Descripcion);
        cmd.Parameters.AddWithValue("@appVersion", r.AppVersion);
        cmd.Parameters.AddWithValue("@metadatos", (object?)r.Metadatos ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@enviado", r.Enviado ? 1 : 0);
        var id = Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
        r.Id = id;
        return id;
    }

    /// <summary>Marca un reporte como enviado (tras confirmar que el correo salió).</summary>
    public async Task MarcarEnviadoAsync(long id, CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"UPDATE {DbNames.ReporteBug} SET enviado = 1 WHERE id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Historial completo (más reciente primero) para el apartado del programador.</summary>
    public async Task<IReadOnlyList<ReporteBug>> ObtenerTodosAsync(int limite = 500, CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"""
            SELECT id, fecha_utc, usuario_id, usuario_nombre, rol, origen, pantalla,
                   seccion, descripcion, app_version, metadatos, enviado
            FROM {DbNames.ReporteBug}
            ORDER BY id DESC
            LIMIT @limite;
            """;
        cmd.Parameters.AddWithValue("@limite", limite);

        var lista = new List<ReporteBug>();
        using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            lista.Add(Mapear(reader));
        return lista;
    }

    private static ReporteBug Mapear(MySqlDataReader r) => new()
    {
        Id = r.GetInt64("id"),
        FechaUtc = DateTime.SpecifyKind(r.GetDateTime("fecha_utc"), DateTimeKind.Utc),
        UsuarioId = r.IsDBNull(r.GetOrdinal("usuario_id")) ? null : r.GetInt64("usuario_id"),
        UsuarioNombre = r.GetString("usuario_nombre"),
        Rol = r.GetString("rol"),
        Origen = OrigenDeDb(r.GetString("origen")),
        Pantalla = r.GetString("pantalla"),
        Seccion = r.GetString("seccion"),
        Descripcion = r.GetString("descripcion"),
        AppVersion = r.GetString("app_version"),
        Metadatos = r.IsDBNull(r.GetOrdinal("metadatos")) ? null : r.GetString("metadatos"),
        Enviado = r.GetInt32("enviado") == 1
    };

    private static string OrigenADb(OrigenReporte o) => o switch
    {
        OrigenReporte.Cliente => "cliente",
        OrigenReporte.Programador => "programador",
        _ => throw new ArgumentOutOfRangeException(nameof(o))
    };

    private static OrigenReporte OrigenDeDb(string v) => v switch
    {
        "cliente" => OrigenReporte.Cliente,
        "programador" => OrigenReporte.Programador,
        _ => throw new ArgumentOutOfRangeException(nameof(v), v, "Origen desconocido en BD.")
    };
}
