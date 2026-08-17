using System.Text;
using FluentAssertions;
using MySqlConnector;
using POS500.Data;
using POS500.Models;
using POS500.Services;

namespace POS500.Data.Tests;

/// <summary>
/// El viaje completo del respaldo: mysqldump → archivo .sql → mysql → base.
///
/// Es el camino que se usa para MIGRAR DE PC, y hasta ahora tenía un fallo que
/// solo se veía del otro lado: la restauración leía el .sql línea por línea y
/// lo escribía con la codificación de consola de Windows (CP850 en español),
/// no UTF-8. mysqldump escribe UTF-8, así que cada acento se re-codificaba mal
/// y mysql.exe cortaba el texto en el primer byte inválido: "José Ángel"
/// entraba como "Jos". Sin error y sin aviso — el cliente lo descubría con los
/// nombres ya cargados.
///
/// Estos tests corren contra el MySQL de verdad porque el bug vivía justo en
/// la frontera entre los dos procesos: cualquier simulación se lo pierde.
/// </summary>
[Collection(ColeccionIntegracion.Nombre)]
public class RespaldoRestauracionTests : IAsyncLifetime
{
    private const string CadenaServidor = "Server=localhost;Port=3306;Uid=root;Pwd=root;";
    private const string CadenaTest = CadenaServidor + "Database=pos500_respaldo_test;";

    /// <summary>Lo que de verdad escribe un cajero dominicano.</summary>
    private const string NombreConAcentos = "José Ángel Muñoz Peña";

    private ConexionFactory _factory = null!;
    private ClienteRepository _clientes = null!;
    private RespaldoService _respaldo = null!;
    private string _carpeta = null!;

    public async Task InitializeAsync()
    {
        await BorrarBaseAsync();
        await new VerificadorBaseDatos(CadenaTest).CrearEsquemaAsync();

        _factory = new ConexionFactory(CadenaTest);
        _clientes = new ClienteRepository(_factory);
        _respaldo = new RespaldoService(CadenaTest);

        _carpeta = Path.Combine(Path.GetTempPath(), $"pos500_resp_{Guid.NewGuid():N}"[..28]);
        Directory.CreateDirectory(_carpeta);
    }

    public async Task DisposeAsync()
    {
        try { if (Directory.Exists(_carpeta)) Directory.Delete(_carpeta, recursive: true); }
        catch (IOException) { /* que no falle el test por un archivo trabado */ }
        await BorrarBaseAsync();
    }

    private static async Task BorrarBaseAsync()
    {
        await using var conexion = new MySqlConnection(CadenaServidor);
        await conexion.OpenAsync();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = "DROP DATABASE IF EXISTS pos500_respaldo_test;";
        await cmd.ExecuteNonQueryAsync();
    }

    // =========================================================
    // El caso que motiva todo esto
    // =========================================================

    /// <summary>
    /// El test que reproduce el fallo del cliente: guardar, borrar, restaurar,
    /// y comprobar que el nombre volvió ENTERO. Antes volvía como "Jos".
    /// </summary>
    [Fact]
    public async Task LosAcentosSobrevivenElViajeCompleto()
    {
        await _clientes.InsertarAsync(
            new ClienteDatos("001-1234567-8", NombreConAcentos, "809-555-0101", null, null));

        var archivo = Path.Combine(_carpeta, "respaldo.sql");
        await _respaldo.RespaldarAsync(archivo);

        await BorrarClientesAsync();
        (await _clientes.ObtenerTodosAsync()).Should().BeEmpty("el borrado es la premisa del test");

        await _respaldo.RestaurarAsync(archivo);

        var restaurados = await _clientes.ObtenerTodosAsync();
        restaurados.Should().ContainSingle()
            .Which.Nombre.Should().Be(NombreConAcentos,
                "si vuelve cortado en el primer acento, la restauración perdió el UTF-8");
    }

    /// <summary>
    /// El .sql en sí tiene que estar en UTF-8, no en la codificación que traiga
    /// el my.ini de la PC. Si el respaldo ya nace roto, no hay restauración que
    /// lo arregle.
    /// </summary>
    [Fact]
    public async Task ElArchivoDeRespaldoQuedaEnUtf8()
    {
        await _clientes.InsertarAsync(
            new ClienteDatos("001-2222222-2", NombreConAcentos, null, null, null));

        var archivo = Path.Combine(_carpeta, "respaldo.sql");
        await _respaldo.RespaldarAsync(archivo);

        // Leído como UTF-8 tiene que aparecer el nombre tal cual.
        var comoUtf8 = await File.ReadAllTextAsync(archivo, new UTF8Encoding(false));
        comoUtf8.Should().Contain(NombreConAcentos);
    }

    /// <summary>
    /// POS-500 sincroniza usuario_permiso con TRIGGERS. Un respaldo sin ellos
    /// restaura los datos y deja la base coja: el próximo usuario que se cree
    /// nace sin permisos, y eso no se nota hasta que alguien no puede entrar a
    /// una pantalla. (FAControl los había sacado del dump; acá no aplica.)
    /// </summary>
    [Fact]
    public async Task ElRespaldoSeLlevaLosTriggers()
    {
        var archivo = Path.Combine(_carpeta, "respaldo.sql");
        await _respaldo.RespaldarAsync(archivo);

        var contenido = await File.ReadAllTextAsync(archivo);
        contenido.Should().Contain("TRIGGER",
            "sin --triggers la base restaurada deja de sincronizar los permisos");
    }

    // =========================================================
    // Que un respaldo malo se note ANTES de romper nada
    // =========================================================

    /// <summary>
    /// Restaurar es destructivo. Elegir un Excel por error no puede terminar
    /// con la base a medio borrar: se rechaza antes de tocar MySQL.
    /// </summary>
    [Fact]
    public async Task UnArchivoQueNoEsSql_SeRechazaAntesDeTocarLaBase()
    {
        await _clientes.InsertarAsync(new ClienteDatos(null, "Cliente que no se debe perder", null, null, null));

        var falso = Path.Combine(_carpeta, "planilla.xlsx");
        await File.WriteAllTextAsync(falso, "PK esto es un zip, no un respaldo");

        var accion = async () => await _respaldo.RestaurarAsync(falso);

        await accion.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*no parece un respaldo*");
        (await _clientes.ObtenerTodosAsync()).Should().ContainSingle(
            "la base no se tocó siquiera");
    }

    [Fact]
    public async Task UnArchivoVacio_SeRechaza()
    {
        var vacio = Path.Combine(_carpeta, "vacio.sql");
        await File.WriteAllTextAsync(vacio, string.Empty);

        var accion = async () => await _respaldo.RestaurarAsync(vacio);

        await accion.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*vacío*");
    }

    [Fact]
    public async Task UnArchivoQueNoExiste_LoDiceClaro()
    {
        var accion = async () =>
            await _respaldo.RestaurarAsync(Path.Combine(_carpeta, "no-existe.sql"));

        await accion.Should().ThrowAsync<FileNotFoundException>();
    }

    /// <summary>
    /// SQL sintácticamente válido pero que MySQL rechaza. El mensaje tiene que
    /// traer lo que dijo MySQL: antes se perdía detrás de un IOException de
    /// "se está cerrando la canalización", que es el síntoma y no la causa.
    /// </summary>
    [Fact]
    public async Task SiMySqlRechazaElScript_ElMensajeTraeElMotivoReal()
    {
        var malo = Path.Combine(_carpeta, "malo.sql");
        await File.WriteAllTextAsync(malo,
            "SET NAMES utf8mb4;\nINSERT INTO tabla_que_no_existe (id) VALUES (1);\n");

        var accion = async () => await _respaldo.RestaurarAsync(malo);

        (await accion.Should().ThrowAsync<InvalidOperationException>())
            .Which.Message.Should().Contain("tabla_que_no_existe",
                "el usuario tiene que poder ver qué falló, no solo que falló");
    }

    // =========================================================
    // Que no quede un respaldo a medias con cara de bueno
    // =========================================================

    /// <summary>
    /// El .sql se arma en un temporal y se renombra al final: si mysqldump
    /// muere a la mitad, no queda un archivo truncado que parezca completo.
    /// Un respaldo malo que se ve bien solo se descubre el día que hace falta.
    /// </summary>
    [Fact]
    public async Task NoQuedaNingunParcialAlTerminar()
    {
        var archivo = Path.Combine(_carpeta, "respaldo.sql");
        await _respaldo.RespaldarAsync(archivo);

        File.Exists(archivo).Should().BeTrue();
        Directory.GetFiles(_carpeta, "*.parcial").Should().BeEmpty();
    }

    [Fact]
    public async Task RespaldarDosVecesSobreElMismoArchivo_LoReemplaza()
    {
        var archivo = Path.Combine(_carpeta, "respaldo.sql");
        await _respaldo.RespaldarAsync(archivo);
        await _clientes.InsertarAsync(new ClienteDatos(null, "Cliente nuevo", null, null, null));
        await _respaldo.RespaldarAsync(archivo);

        (await File.ReadAllTextAsync(archivo)).Should().Contain("Cliente nuevo");
    }

    // =========================================================

    private static async Task BorrarClientesAsync()
    {
        await using var conexion = new MySqlConnection(CadenaTest);
        await conexion.OpenAsync();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = "DELETE FROM cliente;";
        await cmd.ExecuteNonQueryAsync();
    }
}
