using MySqlConnector;
using POS500.Common;
using POS500.Models;

namespace POS500.Data;

/// <summary>
/// Acceso a la fila única de configuracion_negocio. La numeración de
/// facturas NO se lee desde aquí: se reserva con FOR UPDATE dentro de la
/// transacción de venta (VentaService).
/// </summary>
public class ConfiguracionNegocioRepository
{
    private readonly ConexionFactory _factory;

    public ConfiguracionNegocioRepository(ConexionFactory factory) => _factory = factory;

    public async Task<ConfiguracionNegocio> ObtenerAsync(CancellationToken ct = default)
    {
        using var conexion = await _factory.AbrirAsync(ct);
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"""
            SELECT nombre_negocio, rnc, direccion, telefono, email, logo_ruta,
                   itbis_tasa, redondeo, moneda_simbolo, formato_miles,
                   factura_prefijo, factura_siguiente, factura_formato,
                   mostrar_cliente_en_venta
            FROM {DbNames.ConfiguracionNegocio}
            WHERE id = 1;
            """;
        using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            throw new InvalidOperationException(
                "configuracion_negocio está vacía. ¿Se ejecutó 001_create_schema.sql completo?");

        return new ConfiguracionNegocio
        {
            NombreNegocio = reader.GetString("nombre_negocio"),
            Rnc = Nulable(reader, "rnc"),
            Direccion = Nulable(reader, "direccion"),
            Telefono = Nulable(reader, "telefono"),
            Email = Nulable(reader, "email"),
            LogoRuta = Nulable(reader, "logo_ruta"),
            ItbisTasa = reader.GetDecimal("itbis_tasa"),
            Redondeo = reader.GetString("redondeo") switch
            {
                "peso" => ModoRedondeo.Peso,
                "arriba" => ModoRedondeo.Arriba,
                _ => ModoRedondeo.Centavo
            },
            MonedaSimbolo = reader.GetString("moneda_simbolo"),
            FormatoMiles = reader.GetString("formato_miles"),
            FacturaPrefijo = reader.GetString("factura_prefijo"),
            FacturaSiguiente = reader.GetInt64("factura_siguiente"),
            FacturaFormato = reader.GetString("factura_formato") == "con_anio"
                ? FormatoFactura.ConAnio : FormatoFactura.Simple,
            MostrarClienteEnVenta = reader.GetBoolean("mostrar_cliente_en_venta")
        };
    }

    /// <summary>
    /// Reserva atómica del siguiente número de factura (spec §9.2):
    /// SELECT ... FOR UPDATE + incremento en la MISMA transacción de la venta.
    /// </summary>
    public static async Task<long> ReservarNumeroFacturaAsync(
        MySqlConnection conexion, MySqlTransaction transaccion, CancellationToken ct = default)
    {
        long numero;
        using (var leer = conexion.CreateCommand())
        {
            leer.Transaction = transaccion;
            leer.CommandText =
                $"SELECT factura_siguiente FROM {DbNames.ConfiguracionNegocio} WHERE id = 1 FOR UPDATE;";
            numero = Convert.ToInt64(await leer.ExecuteScalarAsync(ct));
        }

        using var incrementar = conexion.CreateCommand();
        incrementar.Transaction = transaccion;
        incrementar.CommandText =
            $"UPDATE {DbNames.ConfiguracionNegocio} SET factura_siguiente = factura_siguiente + 1 WHERE id = 1;";
        await incrementar.ExecuteNonQueryAsync(ct);

        return numero;
    }

    private static string? Nulable(MySqlDataReader reader, string columna) =>
        reader.IsDBNull(reader.GetOrdinal(columna)) ? null : reader.GetString(columna);
}
