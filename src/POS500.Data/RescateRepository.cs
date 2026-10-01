using MySqlConnector;
using POS500.Common;
using POS500.Models;

namespace POS500.Data;

/// <summary>
/// Las consultas del rescate del desarrollador (006, pedido de Yuber
/// 2026-10-01): mirar si la instalación está virgen y, si lo está, dejarla sin
/// usuarios para que vuelva a salir el wizard de cuenta inicial.
///
/// Corre SIN sesión abierta a propósito: existe justamente para cuando nadie
/// puede entrar. Por eso no pasa por los servicios que exigen Admin. La puerta
/// la cuida el código de rescate, no la sesión.
/// </summary>
public class RescateRepository
{
    private readonly ConexionFactory _factory;

    public RescateRepository(ConexionFactory factory) => _factory = factory;

    /// <summary>
    /// Cuenta lo que haría imposible —o ilegal— borrar los usuarios: facturas
    /// emitidas y cuadres de caja cerrados. Las dos cosas apuntan al usuario
    /// con FK RESTRICT, así que no es una opinión: con una sola factura, el
    /// DELETE falla.
    /// </summary>
    public async Task<DiagnosticoRescate> DiagnosticarAsync(CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"""
            SELECT
              (SELECT COUNT(*) FROM {DbNames.Factura})    AS facturas,
              (SELECT COUNT(*) FROM {DbNames.CuadreCaja}) AS cuadres,
              (SELECT COUNT(*) FROM {DbNames.Usuario} u
                 LEFT JOIN {DbNames.Rol} r ON r.id = u.rol_id
                WHERE COALESCE(r.nombre, '') <> @programador) AS usuarios;
            """;
        cmd.Parameters.AddWithValue("@programador", Roles.Programador);

        using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return new DiagnosticoRescate(0, 0, 0);

        return new DiagnosticoRescate(
            reader.GetInt32("facturas"),
            reader.GetInt32("cuadres"),
            reader.GetInt32("usuarios"));
    }

    /// <summary>
    /// Deja la instalación sin usuarios del negocio. Devuelve cuántos borró.
    ///
    /// EN UNA TRANSACCIÓN y EN ESTE ORDEN:
    ///  1. auditoría — apunta al usuario con FK RESTRICT. Se va completa: en una
    ///     instalación sin facturas lo único que hay son los logins de prueba.
    ///  2. sesiones — ídem, y no tienen ningún valor histórico.
    ///  3. usuarios, MENOS los Programadores: la cuenta de rescate tiene que
    ///     sobrevivir al rescate. `usuario_permiso` se va sola (FK CASCADE).
    ///
    /// Quien llama ya comprobó con <see cref="DiagnosticarAsync"/> que no hay
    /// facturas ni cuadres. Si aun así los hubiera, el DELETE falla por la FK y
    /// la transacción vuelve atrás sin dejar nada a medias.
    /// </summary>
    public async Task<int> RestablecerUsuariosAsync(CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var transaccion = await conexion.BeginTransactionAsync(ct);

        await EjecutarAsync(conexion, transaccion, $"DELETE FROM {DbNames.Auditoria};", ct);
        await EjecutarAsync(conexion, transaccion, $"DELETE FROM {DbNames.Sesion};", ct);

        int borrados;
        using (var cmd = conexion.CreateCommand())
        {
            cmd.Transaction = transaccion;
            cmd.CommandText = $"""
                DELETE u FROM {DbNames.Usuario} u
                LEFT JOIN {DbNames.Rol} r ON r.id = u.rol_id
                WHERE COALESCE(r.nombre, '') <> @programador;
                """;
            cmd.Parameters.AddWithValue("@programador", Roles.Programador);
            borrados = await cmd.ExecuteNonQueryAsync(ct);
        }

        await transaccion.CommitAsync(ct);
        return borrados;
    }

    private static async Task EjecutarAsync(MySqlConnection conexion,
        MySqlTransaction transaccion, string sql, CancellationToken ct)
    {
        using var cmd = conexion.CreateCommand();
        cmd.Transaction = transaccion;
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
