using FluentAssertions;
using MySqlConnector;
using POS500.Common;
using POS500.Data;
using POS500.Services;

namespace POS500.Data.Tests;

/// <summary>
/// Los nombres dominicanos llevan tildes y ñ (Sofía, Peña, Muñoz). Este test
/// fija que sobrevivan el viaje completo app → MySQL → app sin convertirse
/// en símbolos (mojibake).
/// </summary>
[Collection(ColeccionIntegracion.Nombre)]
public class AcentosTests : IAsyncLifetime
{
    private const string CadenaServidor = "Server=localhost;Port=3306;Uid=root;Pwd=root;";
    private const string CadenaTest = CadenaServidor + "Database=pos500_acentos_test;";

    private UsuarioService _usuarios = null!;
    private ClienteService _clientes = null!;

    public async Task InitializeAsync()
    {
        await using (var conexion = new MySqlConnection(CadenaServidor))
        {
            await conexion.OpenAsync();
            await using var cmd = conexion.CreateCommand();
            cmd.CommandText = "DROP DATABASE IF EXISTS pos500_acentos_test;";
            await cmd.ExecuteNonQueryAsync();
        }
        await new VerificadorBaseDatos(CadenaTest).CrearEsquemaAsync();

        var factory = new ConexionFactory(CadenaTest);
        var auditoria = new AuditoriaService(new AuditoriaRepository(factory));
        var repo = new UsuarioRepository(factory);
        _usuarios = new UsuarioService(repo, auditoria);
        _clientes = new ClienteService(new ClienteRepository(factory), auditoria);

        var auth = new AuthService(repo, new SesionRepository(factory), auditoria);
        await auth.CrearCuentaInicialAsync("admin", "Admin", "clave-admin-123");
        await auth.LoginAsync("admin", "clave-admin-123");
    }

    public Task DisposeAsync()
    {
        SesionActual.Cerrar();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Usuario_ConTildesYEnie_SeGuardaYSeLeeIgual()
    {
        var roles = await _usuarios.ObtenerRolesAsync();
        var cajero = roles.First(r => r.Nombre == "Cajero").Id;

        var id = await _usuarios.CrearAsync("sofia", "Sofía", "Peña Muñoz", cajero, "clave-sofia-1");

        var guardado = (await _usuarios.ObtenerTodosAsync()).First(u => u.Id == id);
        guardado.Nombre.Should().Be("Sofía");
        guardado.Apellido.Should().Be("Peña Muñoz");
        guardado.NombreCompleto.Should().Be("Sofía Peña Muñoz");
    }

    [Fact]
    public async Task Cliente_ConAcentos_SeGuardaYSeLeeIgual()
    {
        var id = await _clientes.CrearAsync(
            new POS500.Models.ClienteDatos(null, "José Ramón Núñez", null, "Av. España", "Ñoño"));

        var guardado = await _clientes.ObtenerPorIdAsync(id);
        guardado!.Nombre.Should().Be("José Ramón Núñez");
        guardado.Direccion.Should().Be("Av. España");
        guardado.Notas.Should().Be("Ñoño");
    }
}
