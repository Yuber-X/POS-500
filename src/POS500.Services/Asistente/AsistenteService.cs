using System.Reflection;
using System.Text.Json;

namespace POS500.Services.Asistente;

/// <summary>
/// El cerebro del asistente OFFLINE del POS-500: carga el guión embebido y
/// responde consultas (preguntas frecuentes + guías de pasos). Sin IA, sin
/// internet — solo coincidencia por palabras clave sobre contenido pre-escrito.
///
/// Es el respaldo de "Chispa" cuando la inteligencia de Claude no está activada
/// o no hay internet. El guión se carga una sola vez (perezoso) y se cachea.
/// </summary>
public sealed class AsistenteService
{
    // El JSON va embebido en el ensamblado (ver .csproj). Este es su nombre
    // lógico; si se renombra el archivo o la carpeta, actualizar aquí.
    private const string RecursoGuion = "POS500.Services.Asistente.guion-es-do.json";

    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly Lazy<GuionAsistente> _guion;

    public AsistenteService()
    {
        _guion = new Lazy<GuionAsistente>(CargarGuion);
    }

    /// <summary>Permite inyectar un guión en pruebas, sin tocar el recurso embebido.</summary>
    public AsistenteService(GuionAsistente guion)
    {
        _guion = new Lazy<GuionAsistente>(() => guion);
    }

    /// <summary>Todos los temas del guión (para pruebas y para soporte).</summary>
    public IReadOnlyList<TemaAsistente> Temas => _guion.Value.Temas;

    /// <summary>
    /// Busca los temas que mejor responden a lo que escribió la persona.
    /// Vacío = no se encontró nada.
    /// </summary>
    public IReadOnlyList<TemaAsistente> Buscar(string? consulta, int max = 5) =>
        CoincididorTemas.Buscar(_guion.Value.Temas, consulta, max);

    /// <summary>
    /// Temas sugeridos al abrir el panel: los marcados como destacados. Si no hay
    /// destacados, los primeros del guión.
    /// </summary>
    public IReadOnlyList<TemaAsistente> Sugerencias(int max = 6)
    {
        var destacados = _guion.Value.Temas.Where(t => t.Destacado).ToList();
        var fuente = destacados.Count > 0 ? destacados : _guion.Value.Temas.ToList();
        return fuente.Take(max).ToList();
    }

    private static GuionAsistente CargarGuion()
    {
        var ensamblado = Assembly.GetExecutingAssembly();
        using var flujo = ensamblado.GetManifestResourceStream(RecursoGuion);
        if (flujo is null)
            return new GuionAsistente();   // sin guión: el asistente dirá que no encontró nada
        using var lector = new StreamReader(flujo);
        var json = lector.ReadToEnd();
        return JsonSerializer.Deserialize<GuionAsistente>(json, OpcionesJson) ?? new GuionAsistente();
    }
}
