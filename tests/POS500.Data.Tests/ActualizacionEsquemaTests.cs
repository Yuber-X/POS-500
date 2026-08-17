using FluentAssertions;
using MySqlConnector;
using POS500.Data;
using POS500.Models;

namespace POS500.Data.Tests;

/// <summary>
/// Que actualizar POS-500 sobre una instalación vieja NO deje al cliente
/// afuera de sus propios datos.
///
/// El auto-aprovisionamiento solo corre cuando la base NO está; a una base que
/// ya existe nunca la tocaba nadie. Así que agregar una columna al esquema
/// —como la comisión del vendedor— bastaba para que el primer SELECT pidiera
/// algo inexistente y la aplicación no abriera: los datos intactos pero
/// inalcanzables, que para el dueño del colmado es lo mismo que perderlos.
///
/// Acá se simula esa base vieja quitándole las columnas nuevas, y se comprueba
/// que el arranque la pone al día sola.
/// </summary>
[Collection(ColeccionIntegracion.Nombre)]
public class ActualizacionEsquemaTests : IAsyncLifetime
{
    private const string CadenaServidor = "Server=localhost;Port=3306;Uid=root;Pwd=root;";
    private const string Bd = "pos500_actualizacion_test";
    private const string CadenaTest = CadenaServidor + $"Database={Bd};";

    public async Task InitializeAsync()
    {
        await BorrarAsync();
        await new VerificadorBaseDatos(CadenaTest).CrearEsquemaAsync();
    }

    public Task DisposeAsync() => BorrarAsync();

    private static async Task BorrarAsync()
    {
        await using var conexion = new MySqlConnection(CadenaServidor);
        await conexion.OpenAsync();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"DROP DATABASE IF EXISTS {Bd};";
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Deja la tabla como estaba antes de la comisión del vendedor.</summary>
    private static async Task EnvejecerBaseAsync()
    {
        await using var conexion = new MySqlConnection(CadenaTest);
        await conexion.OpenAsync();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = """
            ALTER TABLE configuracion_negocio
              DROP COLUMN comision_activa,
              DROP COLUMN comision_porcentaje,
              DROP COLUMN comision_en_factura;
            """;
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<bool> ExisteColumnaAsync(string columna)
    {
        await using var conexion = new MySqlConnection(CadenaTest);
        await conexion.OpenAsync();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*) FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE()
              AND TABLE_NAME = 'configuracion_negocio' AND COLUMN_NAME = @columna;
            """;
        cmd.Parameters.AddWithValue("@columna", columna);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync()) > 0;
    }

    // =========================================================

    /// <summary>
    /// El caso real: un cliente que venía usando POS-500 instala la versión
    /// nueva. Abre, y la app tiene que arrancar sola.
    /// </summary>
    [Fact]
    public async Task UnaBaseVieja_SePoneAlDiaSola()
    {
        await EnvejecerBaseAsync();
        (await ExisteColumnaAsync("comision_activa")).Should().BeFalse("es la premisa del test");

        var motivo = await new VerificadorBaseDatos(CadenaTest).ActualizarEsquemaAsync();

        motivo.Should().BeNull("no hubo nada que reportar");
        (await ExisteColumnaAsync("comision_activa")).Should().BeTrue();
        (await ExisteColumnaAsync("comision_porcentaje")).Should().BeTrue();
        (await ExisteColumnaAsync("comision_en_factura")).Should().BeTrue();
    }

    /// <summary>
    /// Lo que de verdad importa: que después de actualizar se pueda LEER la
    /// configuración. Es lo primero que hace la app al arrancar, y era
    /// exactamente lo que reventaba.
    /// </summary>
    [Fact]
    public async Task DespuesDeActualizar_LaConfiguracionSeLeeSinRomper()
    {
        await EnvejecerBaseAsync();
        await new VerificadorBaseDatos(CadenaTest).ActualizarEsquemaAsync();

        var cfg = await new ConfiguracionNegocioRepository(new ConexionFactory(CadenaTest))
            .ObtenerAsync();

        cfg.ComisionActiva.Should().BeFalse("un negocio que nunca la pidió no la estrena encendida");
        cfg.ComisionPorcentaje.Should().Be(0m);
        cfg.ComisionEnFactura.Should().BeFalse();
    }

    /// <summary>
    /// Los datos del cliente no se tocan al agregar columnas. Suena obvio, pero
    /// es la garantía que justifica correr esto sin preguntarle a nadie.
    /// </summary>
    [Fact]
    public async Task ActualizarNoPisaLoQueYaEstabaConfigurado()
    {
        await using (var conexion = new MySqlConnection(CadenaTest))
        {
            await conexion.OpenAsync();
            await using var cmd = conexion.CreateCommand();
            cmd.CommandText = """
                UPDATE configuracion_negocio
                SET nombre_negocio = 'Colmado La Esquina', itbis_tasa = 16.00,
                    factura_siguiente = 4821
                WHERE id = 1;
                """;
            await cmd.ExecuteNonQueryAsync();
        }
        await EnvejecerBaseAsync();

        await new VerificadorBaseDatos(CadenaTest).ActualizarEsquemaAsync();

        var cfg = await new ConfiguracionNegocioRepository(new ConexionFactory(CadenaTest))
            .ObtenerAsync();
        cfg.NombreNegocio.Should().Be("Colmado La Esquina");
        cfg.ItbisTasa.Should().Be(16.00m);
        cfg.FacturaSiguiente.Should().Be(4821, "la numeración de facturas no se reinicia jamás");
    }

    /// <summary>
    /// Corre en CADA arranque, así que tiene que poder correr de más sin hacer
    /// nada. Si no fuera idempotente, el segundo arranque fallaría con
    /// "duplicate column".
    /// </summary>
    [Fact]
    public async Task CorrerlaDeMas_NoHaceNada()
    {
        var verificador = new VerificadorBaseDatos(CadenaTest);

        (await verificador.ActualizarEsquemaAsync()).Should().BeNull();
        (await verificador.ActualizarEsquemaAsync()).Should().BeNull();
        (await verificador.ActualizarEsquemaAsync()).Should().BeNull();

        (await ExisteColumnaAsync("comision_activa")).Should().BeTrue();
    }

    /// <summary>
    /// Si MySQL no está, devuelve el motivo en vez de lanzar: quien llama
    /// decide qué mostrar. Tumbar el arranque con una excepción cruda sería
    /// peor que el problema que esto resuelve.
    /// </summary>
    [Fact]
    public async Task SinServidor_DevuelveElMotivo_NoLanza()
    {
        var verificador = new VerificadorBaseDatos(
            "Server=localhost;Port=3999;Uid=root;Pwd=root;Database=pos500_db;" +
            "ConnectionTimeout=3;");

        var motivo = await verificador.ActualizarEsquemaAsync();

        motivo.Should().NotBeNullOrWhiteSpace();
    }
}
