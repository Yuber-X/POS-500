using MySqlConnector;
using POS500.Common;
using POS500.Models;

namespace POS500.Data;

/// <summary>Acceso a usuario + sus permisos efectivos (multiusuario con roles).</summary>
public class UsuarioRepository
{
    private readonly ConexionFactory _factory;

    public UsuarioRepository(ConexionFactory factory) => _factory = factory;

    /// <summary>True si ya existe al menos un usuario (decide wizard inicial vs login).</summary>
    public async Task<bool> ExisteAlgunUsuarioAsync(CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM {DbNames.Usuario};";
        var total = Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
        return total > 0;
    }

    public async Task<Usuario?> ObtenerPorUsernameAsync(string username, CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"""
            SELECT u.id, u.username, u.password_hash, u.nombre, u.apellido,
                   u.rol_id, r.nombre AS rol_nombre, u.activo, u.created_at, u.last_login_at
            FROM {DbNames.Usuario} u
            LEFT JOIN {DbNames.Rol} r ON r.id = u.rol_id
            WHERE u.username = @username AND u.activo = 1;
            """;
        cmd.Parameters.AddWithValue("@username", username);

        using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return null;

        return new Usuario
        {
            Id = reader.GetInt64("id"),
            Username = reader.GetString("username"),
            PasswordHash = reader.GetString("password_hash"),
            Nombre = reader.GetString("nombre"),
            Apellido = reader.IsDBNull(reader.GetOrdinal("apellido")) ? null : reader.GetString("apellido"),
            RolId = reader.IsDBNull(reader.GetOrdinal("rol_id")) ? null : reader.GetInt32("rol_id"),
            RolNombre = reader.IsDBNull(reader.GetOrdinal("rol_nombre")) ? null : reader.GetString("rol_nombre"),
            Activo = reader.GetBoolean("activo"),
            CreatedAtUtc = DateTime.SpecifyKind(reader.GetDateTime("created_at"), DateTimeKind.Utc),
            LastLoginAtUtc = reader.IsDBNull(reader.GetOrdinal("last_login_at"))
                ? null
                : DateTime.SpecifyKind(reader.GetDateTime("last_login_at"), DateTimeKind.Utc)
        };
    }

    /// <summary>
    /// Permisos efectivos del usuario (tabla usuario_permiso, que los triggers
    /// sincronizan con el rol y admite overrides individuales).
    /// </summary>
    public async Task<List<string>> ObtenerPermisosAsync(long usuarioId, CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"""
            SELECT p.codigo
            FROM {DbNames.UsuarioPermiso} up
            JOIN {DbNames.Permiso} p ON p.id = up.permiso_id
            WHERE up.usuario_id = @usuarioId;
            """;
        cmd.Parameters.AddWithValue("@usuarioId", usuarioId);

        var permisos = new List<string>();
        using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            permisos.Add(reader.GetString("codigo"));
        return permisos;
    }

    /// <summary>
    /// Crea un usuario. El trigger trg_usuario_after_insert asigna los permisos
    /// del rol automáticamente.
    /// </summary>
    public async Task<long> CrearAsync(string username, string passwordHash, string nombre,
        string? apellido, int rolId, CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"""
            INSERT INTO {DbNames.Usuario} (username, password_hash, nombre, apellido, rol_id)
            VALUES (@username, @passwordHash, @nombre, @apellido, @rolId);
            SELECT LAST_INSERT_ID();
            """;
        cmd.Parameters.AddWithValue("@username", username);
        cmd.Parameters.AddWithValue("@passwordHash", passwordHash);
        cmd.Parameters.AddWithValue("@nombre", nombre);
        cmd.Parameters.AddWithValue("@apellido", (object?)apellido ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@rolId", rolId);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
    }

    public async Task<int> ObtenerRolIdPorNombreAsync(string nombreRol, CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"SELECT id FROM {DbNames.Rol} WHERE nombre = @nombre;";
        cmd.Parameters.AddWithValue("@nombre", nombreRol);
        var id = await cmd.ExecuteScalarAsync(ct)
            ?? throw new InvalidOperationException(
                $"No existe el rol '{nombreRol}'. ¿Se ejecutó 002_seed_data.sql?");
        return Convert.ToInt32(id);
    }

    public async Task ActualizarUltimoLoginAsync(long usuarioId, DateTime loginAtUtc, CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"UPDATE {DbNames.Usuario} SET last_login_at = @loginAt WHERE id = @id;";
        cmd.Parameters.AddWithValue("@loginAt", loginAtUtc);
        cmd.Parameters.AddWithValue("@id", usuarioId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task CambiarPasswordAsync(long usuarioId, string nuevoHash, CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"UPDATE {DbNames.Usuario} SET password_hash = @hash, updated_at = UTC_TIMESTAMP() WHERE id = @id;";
        cmd.Parameters.AddWithValue("@hash", nuevoHash);
        cmd.Parameters.AddWithValue("@id", usuarioId);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
