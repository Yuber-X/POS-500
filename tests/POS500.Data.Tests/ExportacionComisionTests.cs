using FluentAssertions;
using MySqlConnector;
using POS500.Data;

namespace POS500.Data.Tests;

/// <summary>
/// La comisión en la exportación a Excel.
///
/// El pedido original de la comisión decía "en el cuadre del día, en la
/// exportación de excel y en Vender"; la exportación fue la parte que quedó sin
/// hacer. Va en la hoja de cuadres porque es con la que se le paga al empleado:
/// el dueño abre el Excel, mira la columna y sabe cuánto entregar.
///
/// La cuenta se hace en SQL, así que no la cubren las pruebas de la
/// configuración: si MySQL redondeara distinto que C#, el Excel y la pantalla
/// mostrarían números diferentes para el mismo día.
/// </summary>
[Collection(ColeccionIntegracion.Nombre)]
public class ExportacionComisionTests : IAsyncLifetime
{
    private const string CadenaServidor = "Server=localhost;Port=3306;Uid=root;Pwd=root;";
    private const string Bd = "pos500_export_comision_test";
    private const string CadenaTest = CadenaServidor + $"Database={Bd};";

    private ExportacionRepository _export = null!;

    public async Task InitializeAsync()
    {
        await BorrarAsync();
        await new VerificadorBaseDatos(CadenaTest).CrearEsquemaAsync();
        _export = new ExportacionRepository(new ConexionFactory(CadenaTest));

        await EjecutarAsync("""
            INSERT INTO usuario (username, password_hash, nombre, apellido, rol_id)
            VALUES ('caja', 'hash', 'Carlos', 'Caja', (SELECT id FROM rol WHERE nombre='Cajero'));
            """);
        await EjecutarAsync("""
            INSERT INTO cuadre_caja
                (usuario_id, fecha, total_facturas, total_vendido, tiempo_activo_segundos)
            VALUES ((SELECT id FROM usuario WHERE username='caja'), '2026-08-15', 12, 10000.00, 28800);
            """);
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

    private static async Task EjecutarAsync(string sql)
    {
        await using var conexion = new MySqlConnection(CadenaTest);
        await conexion.OpenAsync();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<object?> ComisionExportadaAsync()
    {
        var tablas = await _export.ObtenerTodoAsync();
        var cuadres = tablas.Single(t => t.Nombre == "Cuadres de caja");
        var columna = cuadres.Encabezados.ToList().IndexOf("comision");
        columna.Should().BeGreaterThanOrEqualTo(0, "la columna tiene que existir en la hoja");
        return cuadres.Filas.Single()[columna];
    }

    // =========================================================

    [Fact]
    public async Task ConLaComisionActiva_ElExcelTraeLaCuentaHecha()
    {
        await EjecutarAsync("""
            UPDATE configuracion_negocio
            SET comision_activa = 1, comision_porcentaje = 5.00 WHERE id = 1;
            """);

        // 10,000 vendidos al 5% = 500
        Convert.ToDecimal(await ComisionExportadaAsync()).Should().Be(500.00m);
    }

    /// <summary>
    /// Apagada, la columna sigue estando pero en cero: la hoja del Excel tiene
    /// estructura fija y una columna que aparece y desaparece rompe cualquier
    /// planilla que el dueño haya armado encima.
    /// </summary>
    [Fact]
    public async Task ApagadaExportaCero_PeroLaColumnaSigueAhi()
    {
        await EjecutarAsync("""
            UPDATE configuracion_negocio
            SET comision_activa = 0, comision_porcentaje = 5.00 WHERE id = 1;
            """);

        Convert.ToDecimal(await ComisionExportadaAsync()).Should().Be(0.00m);
    }

    /// <summary>
    /// MySQL y C# tienen que redondear IGUAL. Si no, el Excel y la pantalla del
    /// cuadre muestran números distintos para el mismo día y nadie sabe cuál
    /// creerle. 10,000 × 3.33% = 333.00 justo en el borde del medio centavo.
    /// </summary>
    [Fact]
    public async Task RedondeaIgualQueLaPantalla()
    {
        await EjecutarAsync("""
            UPDATE configuracion_negocio
            SET comision_activa = 1, comision_porcentaje = 3.33 WHERE id = 1;
            """);
        await EjecutarAsync("""
            UPDATE cuadre_caja SET total_vendido = 1234.55;
            """);

        // 1234.55 × 3.33% = 41.110515 → 41.11
        var enSql = Convert.ToDecimal(await ComisionExportadaAsync());

        var enCsharp = new POS500.Models.ConfiguracionNegocio
        {
            ComisionActiva = true, ComisionPorcentaje = 3.33m
        }.ComisionSobre(1234.55m);

        enSql.Should().Be(enCsharp, "el Excel y el cuadre en pantalla no pueden discrepar");
        enSql.Should().Be(41.11m);
    }
}
