using FluentAssertions;
using MySqlConnector;
using POS500.Common;
using POS500.Data;
using POS500.Services;

namespace POS500.Data.Tests;

/// <summary>
/// La puerta de rescate del desarrollador (006, 2026-10-01).
///
/// Lo que se prueba acá es lo que no se puede probar a ojo en la pantalla:
///  * que la cuenta se siembre sola al poner la base al día, y que correrlo dos
///    veces no la duplique ni le pise la contraseña a quien se la cambió;
///  * que el wizard de cuenta inicial siga apareciendo AUNQUE la cuenta exista
///    —si esto se rompe, el cliente abre por primera vez y ve un login vacío
///    sin saber con qué entrar—;
///  * que la lista de usuarios la oculte;
///  * que volver a cero deje la instalación pidiendo la cuenta inicial, con la
///    cuenta de rescate todavía adentro.
/// </summary>
[Collection(ColeccionIntegracion.Nombre)]
public class RescateProgramadorTests : IAsyncLifetime
{
    private const string CadenaServidor = "Server=localhost;Port=3306;Uid=root;Pwd=root;";
    private const string Bd = "pos500_rescate_test";
    private const string CadenaTest = CadenaServidor + $"Database={Bd};";

    private UsuarioRepository _usuarios = null!;
    private RescateRepository _rescate = null!;
    private UsuarioService _servicio = null!;

    public async Task InitializeAsync()
    {
        await BorrarAsync();

        var verificador = new VerificadorBaseDatos(CadenaTest);
        await verificador.CrearEsquemaAsync();
        // Igual que en el arranque real: crear el esquema y después ponerlo al
        // día, que es donde se siembra la cuenta de rescate.
        (await verificador.ActualizarEsquemaAsync()).Should().BeNull();
        verificador.AvisoUltimaActualizacion.Should().BeNull();

        var fabrica = new ConexionFactory(CadenaTest);
        _usuarios = new UsuarioRepository(fabrica);
        _rescate = new RescateRepository(fabrica);
        _servicio = new UsuarioService(_usuarios, new AuditoriaService(new AuditoriaRepository(fabrica)));
    }

    public Task DisposeAsync()
    {
        SesionActual.Cerrar();
        return BorrarAsync();
    }

    /// <summary>Simula la sesión de un Admin del negocio (sin pasar por el login).</summary>
    private static void EntrarComoAdmin(long id) =>
        SesionActual.Iniciar(id, "dueño", "Dueño", Roles.Admin,
            ["usuarios", "configuracion"], DateTime.UtcNow, 1);

    private static async Task BorrarAsync()
    {
        await using var conexion = new MySqlConnection(CadenaServidor);
        await conexion.OpenAsync();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = $"DROP DATABASE IF EXISTS {Bd};";
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<T> EscalarAsync<T>(string sql)
    {
        await using var conexion = new MySqlConnection(CadenaTest);
        await conexion.OpenAsync();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        return (T)Convert.ChangeType(await cmd.ExecuteScalarAsync(), typeof(T))!;
    }

    private async Task<long> CrearAdminAsync(string username = "dueño")
    {
        var roles = await _usuarios.ObtenerRolesAsync();
        var admin = roles.First(r => r.Nombre == Roles.Admin).Id;
        return await _usuarios.CrearAsync(username, "hash-de-prueba", "Dueño", null, admin);
    }

    // =========================================================

    [Fact]
    public async Task LaCuentaDeRescate_SeSiembraConSusPermisos()
    {
        var cuantas = await EscalarAsync<long>(
            "SELECT COUNT(*) FROM usuario u JOIN rol r ON r.id = u.rol_id " +
            "WHERE r.nombre = 'Programador';");
        cuantas.Should().Be(1);

        // El trigger le copia los permisos del rol: si no, la cuenta entra pero
        // no ve ningún módulo, que es peor que no tenerla.
        var permisos = await EscalarAsync<long>(
            "SELECT COUNT(*) FROM usuario_permiso up " +
            "JOIN usuario u ON u.id = up.usuario_id WHERE u.username = 'Yu';");
        var catalogo = await EscalarAsync<long>("SELECT COUNT(*) FROM permiso;");
        permisos.Should().Be(catalogo);
    }

    [Fact]
    public async Task PonerAlDiaDosVeces_NoDuplicaNiPisaLaContrasena()
    {
        await using (var conexion = new MySqlConnection(CadenaTest))
        {
            await conexion.OpenAsync();
            await using var cmd = conexion.CreateCommand();
            cmd.CommandText = "UPDATE usuario SET password_hash = 'cambiada-por-el-dev' " +
                              "WHERE username = 'Yu';";
            await cmd.ExecuteNonQueryAsync();
        }

        await new VerificadorBaseDatos(CadenaTest).ActualizarEsquemaAsync();

        (await EscalarAsync<long>("SELECT COUNT(*) FROM usuario WHERE username = 'Yu';"))
            .Should().Be(1);
        (await EscalarAsync<string>("SELECT password_hash FROM usuario WHERE username = 'Yu';"))
            .Should().Be("cambiada-por-el-dev",
                "si se le pisa la contraseña al que ya la cambió, el blindaje por cliente no sirve");
    }

    [Fact]
    public async Task ConSoloLaCuentaDeRescate_ElWizardInicialSigueApareciendo()
    {
        (await _usuarios.ExisteAlgunUsuarioAsync()).Should().BeFalse(
            "el cliente tiene que ver el wizard como si la cuenta de rescate no existiera");

        await CrearAdminAsync();

        (await _usuarios.ExisteAlgunUsuarioAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task LaListaDeUsuarios_OcultaLaCuentaDeRescate()
    {
        await CrearAdminAsync();

        var comoAdmin = await _usuarios.ObtenerTodosAsync(incluirProgramadores: false);
        comoAdmin.Should().NotContain(u => u.Username == "Yu");
        comoAdmin.Should().ContainSingle();

        var comoProgramador = await _usuarios.ObtenerTodosAsync(incluirProgramadores: true);
        comoProgramador.Should().Contain(u => u.Username == "Yu");
    }

    [Fact]
    public async Task EsProgramador_DistingueLasCuentas()
    {
        var adminId = await CrearAdminAsync();
        var rescateId = (await _usuarios.ObtenerTodosAsync(incluirProgramadores: true))
            .First(u => u.Username == "Yu").Id;

        (await _usuarios.EsProgramadorAsync(adminId)).Should().BeFalse();
        (await _usuarios.EsProgramadorAsync(rescateId)).Should().BeTrue();
    }

    [Fact]
    public async Task VolverACero_BorraLosDelNegocioYDejaLaCuentaDeRescate()
    {
        await CrearAdminAsync();
        await CrearAdminAsync("cajera");

        var diagnostico = await _rescate.DiagnosticarAsync();
        diagnostico.UsuariosDelNegocio.Should().Be(2);
        diagnostico.SePuedeRestablecer.Should().BeTrue("la instalación no tiene facturas ni cuadres");

        (await _rescate.RestablecerUsuariosAsync()).Should().Be(2);

        (await _usuarios.ExisteAlgunUsuarioAsync()).Should().BeFalse(
            "al volver a abrir tiene que salir el wizard de cuenta inicial");
        (await EscalarAsync<long>("SELECT COUNT(*) FROM usuario WHERE username = 'Yu';"))
            .Should().Be(1, "la puerta de rescate tiene que sobrevivir al rescate");
        (await EscalarAsync<long>("SELECT COUNT(*) FROM usuario_permiso;"))
            .Should().BeGreaterThan(0, "los permisos del Programador siguen ahí");
    }

    /// <summary>
    /// El blindaje de verdad: un Admin que de algún modo consiguió el id de la
    /// cuenta de rescate tampoco puede tocarla. Si esto se rompe, el cliente
    /// puede cambiarle la contraseña a la puerta trasera y dejarnos afuera.
    /// </summary>
    [Fact]
    public async Task UnAdmin_NoPuedeTocarLaCuentaDeRescate()
    {
        var adminId = await CrearAdminAsync();
        var rescateId = (await _usuarios.ObtenerTodosAsync(incluirProgramadores: true))
            .First(u => u.Username == "Yu").Id;

        EntrarComoAdmin(adminId);

        // No la ve
        (await _servicio.ObtenerTodosAsync()).Should().NotContain(u => u.Username == "Yu");
        // Ni le ofrecen el rol para asignarlo
        (await _servicio.ObtenerRolesAsync()).Should().NotContain(r => r.Nombre == Roles.Programador);

        // Y con el id en la mano, tampoco
        var cambiarClave = async () => await _servicio.CambiarPasswordAsync(rescateId, "intento-de-robo-1");
        await cambiarClave.Should().ThrowAsync<InvalidOperationException>();

        var rolAdmin = (await _servicio.ObtenerRolesAsync()).First(r => r.Nombre == Roles.Admin).Id;
        var editar = async () =>
            await _servicio.ActualizarAsync(rescateId, "YuX", "Otro", null, rolAdmin, activo: false);
        await editar.Should().ThrowAsync<InvalidOperationException>();

        var permisos = async () => await _servicio.GuardarPermisosAsync(rescateId, ["vender"]);
        await permisos.Should().ThrowAsync<InvalidOperationException>();
    }
}
