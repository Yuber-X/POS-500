namespace POS500.Services.Asistente;

/// <summary>
/// El "guión" del asistente offline: todo el contenido que el bot sabe responder
/// sin internet. Se carga desde un JSON embebido (<c>guion-es-do.json</c>) para
/// poder editar textos y pasos sin recompilar. Es contenido, no lógica: la lógica
/// de búsqueda vive en <see cref="CoincididorTemas"/> y <see cref="AsistenteService"/>.
///
/// Es el respaldo de "Chispa" cuando la inteligencia de Claude no está activada
/// (o no hay internet): el POS-500 nunca se queda sin un asistente que responda
/// las preguntas más comunes.
/// </summary>
public sealed record GuionAsistente
{
    public IReadOnlyList<TemaAsistente> Temas { get; init; } = [];
}

/// <summary>
/// Un tema que el asistente conoce: una pregunta frecuente con su respuesta y,
/// opcionalmente, una guía de pasos.
/// </summary>
public sealed record TemaAsistente
{
    /// <summary>Identificador estable (kebab-case).</summary>
    public string Id { get; init; } = "";

    /// <summary>Título corto que se muestra como sugerencia.</summary>
    public string Titulo { get; init; } = "";

    /// <summary>Agrupador opcional ("Ventas", "Inventario", "Caja"...).</summary>
    public string? Categoria { get; init; }

    /// <summary>Palabras clave y sinónimos con los que la persona podría preguntar.</summary>
    public IReadOnlyList<string> Claves { get; init; } = [];

    /// <summary>Respuesta en una o dos frases, en español dominicano claro.</summary>
    public string Respuesta { get; init; } = "";

    /// <summary>Pasos guiados "muéstrame cómo" (opcional).</summary>
    public IReadOnlyList<PasoGuia> Pasos { get; init; } = [];

    /// <summary>¿Este tema aparece entre las sugerencias iniciales del panel?</summary>
    public bool Destacado { get; init; }
}

/// <summary>Un paso de una guía, numerado, con una pista opcional.</summary>
public sealed record PasoGuia(int Numero, string Texto, string? Pista = null);
