using System.Globalization;
using System.Text;

namespace POS500.Services.Asistente;

/// <summary>
/// Motor de coincidencia por palabras clave del asistente offline. Es PURO (sin
/// BD, sin estado): recibe los temas y una consulta y devuelve los más parecidos,
/// ordenados. Sin IA y sin internet.
///
/// La búsqueda ignora mayúsculas y acentos (la persona escribe "como hago una
/// factura", sin tildes), y puntúa por coincidencia con las claves y el título
/// de cada tema.
/// </summary>
public static class CoincididorTemas
{
    // Palabras vacías que no aportan a la intención (no se puntúan).
    private static readonly HashSet<string> Vacias = new(StringComparer.Ordinal)
    {
        "el", "la", "los", "las", "un", "una", "unos", "unas", "de", "del", "a",
        "en", "y", "o", "que", "como", "cual", "cuales", "para", "por", "con",
        "se", "mi", "su", "le", "lo", "al", "es", "esta", "este", "esto", "hay",
        "me", "te", "ya", "si", "no", "quiero", "puedo", "necesito", "ayuda"
    };

    /// <summary>
    /// Normaliza para comparar: minúsculas, sin acentos, sin signos. Deja solo
    /// letras, números y espacios.
    /// </summary>
    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "";

        var descompuesto = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesto.Length);
        foreach (var c in descompuesto)
        {
            var categoria = CharUnicodeInfo.GetUnicodeCategory(c);
            if (categoria == UnicodeCategory.NonSpacingMark) continue; // la tilde
            if (char.IsLetterOrDigit(c)) sb.Append(c);
            else if (char.IsWhiteSpace(c)) sb.Append(' ');
            // cualquier otro signo se descarta
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Parte una consulta en palabras significativas (sin vacías ni duplicados).</summary>
    public static IReadOnlyList<string> Tokenizar(string? texto)
    {
        var normal = Normalizar(texto);
        if (normal.Length == 0) return [];

        return normal.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Length >= 2 && !Vacias.Contains(p))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Puntúa qué tanto responde <paramref name="tema"/> a los <paramref name="tokens"/>.
    /// 0 = no tiene nada que ver. Mientras más alto, mejor.
    /// </summary>
    public static int Puntuar(TemaAsistente tema, IReadOnlyList<string> tokens)
    {
        if (tokens.Count == 0) return 0;

        var claves = tema.Claves.Select(Normalizar).Where(c => c.Length > 0).ToList();
        var palabrasTitulo = Tokenizar(tema.Titulo).ToHashSet(StringComparer.Ordinal);

        var puntos = 0;
        foreach (var token in tokens)
        {
            // Coincidencia exacta con una clave: la señal más fuerte.
            if (claves.Contains(token)) { puntos += 3; continue; }

            // Coincidencia parcial con una clave (singular/plural, raíz común).
            if (token.Length >= 4 && claves.Any(c => c.Contains(token) || token.Contains(c)))
            {
                puntos += 2;
                continue;
            }

            // La palabra aparece en el título.
            if (palabrasTitulo.Contains(token)) puntos += 1;
        }
        return puntos;
    }

    /// <summary>
    /// Busca los temas más parecidos a la consulta, ordenados de mejor a peor.
    /// Devuelve a lo sumo <paramref name="max"/>.
    /// </summary>
    public static IReadOnlyList<TemaAsistente> Buscar(
        IEnumerable<TemaAsistente> temas, string? consulta, int max = 5)
    {
        var tokens = Tokenizar(consulta);
        if (tokens.Count == 0) return [];

        return temas
            .Select(t => (Tema: t, Puntos: Puntuar(t, tokens)))
            .Where(x => x.Puntos > 0)
            .OrderByDescending(x => x.Puntos)
            .ThenBy(x => x.Tema.Titulo, StringComparer.CurrentCulture)
            .Take(max)
            .Select(x => x.Tema)
            .ToList();
    }
}
