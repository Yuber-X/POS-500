using MySqlConnector;
using POS500.Common;
using POS500.Models;

namespace POS500.Data;

/// <summary>
/// Escritura de facturas. Los métodos transaccionales reciben la conexión y
/// transacción del VentaService: la emisión es UN solo commit (spec §9.2/§9.4).
/// Las facturas JAMÁS se borran (solo estado anulada, Fase 4).
/// </summary>
public class FacturaRepository
{
    private readonly ConexionFactory _factory;

    public FacturaRepository(ConexionFactory factory) => _factory = factory;

    public async Task<MySqlConnection> AbrirConexionAsync(CancellationToken ct = default) =>
        await _factory.AbrirAsync(ct);

    /// <summary>
    /// Descuenta stock validando disponibilidad EN LA MISMA sentencia
    /// (cantidad >= @cantidad): si otro cajero vendió el mismo producto a la
    /// vez, afecta 0 filas y la venta completa se revierte (spec §9.5).
    /// </summary>
    public static async Task<bool> DescontarStockAsync(
        MySqlConnection conexion, MySqlTransaction transaccion,
        long productoId, int cantidad, CancellationToken ct = default)
    {
        using var cmd = conexion.CreateCommand();
        cmd.Transaction = transaccion;
        cmd.CommandText = $"""
            UPDATE {DbNames.Producto}
            SET cantidad = cantidad - @cantidad, updated_at = UTC_TIMESTAMP()
            WHERE id = @id AND deleted_at IS NULL AND cantidad >= @cantidad;
            """;
        cmd.Parameters.AddWithValue("@cantidad", cantidad);
        cmd.Parameters.AddWithValue("@id", productoId);
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }

    public static async Task<long> InsertarFacturaAsync(
        MySqlConnection conexion, MySqlTransaction transaccion,
        string numeroFactura, long? clienteId, long usuarioId, DateTime fechaEmisionUtc,
        VentaTotales totales, MetodoPagoFactura metodoPago,
        decimal? efectivoRecibido, decimal? cambio, CancellationToken ct = default)
    {
        using var cmd = conexion.CreateCommand();
        cmd.Transaction = transaccion;
        cmd.CommandText = $"""
            INSERT INTO {DbNames.Factura}
                (numero_factura, cliente_id, usuario_id, fecha_emision,
                 subtotal, itbis_tasa, itbis, total, metodo_pago,
                 efectivo_recibido, cambio, estado)
            VALUES
                (@numero, @clienteId, @usuarioId, @fecha,
                 @subtotal, @itbisTasa, @itbis, @total, @metodoPago,
                 @efectivo, @cambio, 'emitida');
            SELECT LAST_INSERT_ID();
            """;
        cmd.Parameters.AddWithValue("@numero", numeroFactura);
        cmd.Parameters.AddWithValue("@clienteId", (object?)clienteId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@usuarioId", usuarioId);
        cmd.Parameters.AddWithValue("@fecha", fechaEmisionUtc);
        cmd.Parameters.AddWithValue("@subtotal", totales.Subtotal);
        cmd.Parameters.AddWithValue("@itbisTasa", totales.ItbisTasa);
        cmd.Parameters.AddWithValue("@itbis", totales.Itbis);
        cmd.Parameters.AddWithValue("@total", totales.Total);
        cmd.Parameters.AddWithValue("@metodoPago", EnumMap.ADb(metodoPago));
        cmd.Parameters.AddWithValue("@efectivo", (object?)efectivoRecibido ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@cambio", (object?)cambio ?? DBNull.Value);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
    }

    public static async Task InsertarDetalleAsync(
        MySqlConnection conexion, MySqlTransaction transaccion,
        long facturaId, VentaLinea linea, CancellationToken ct = default)
    {
        using var cmd = conexion.CreateCommand();
        cmd.Transaction = transaccion;
        cmd.CommandText = $"""
            INSERT INTO {DbNames.Detalle}
                (factura_id, producto_id, cantidad, precio_unitario, subtotal)
            VALUES (@facturaId, @productoId, @cantidad, @precio, @subtotal);
            """;
        cmd.Parameters.AddWithValue("@facturaId", facturaId);
        cmd.Parameters.AddWithValue("@productoId", linea.ProductoId);
        cmd.Parameters.AddWithValue("@cantidad", linea.Cantidad);
        cmd.Parameters.AddWithValue("@precio", linea.PrecioUnitario);
        cmd.Parameters.AddWithValue("@subtotal", linea.Subtotal);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
