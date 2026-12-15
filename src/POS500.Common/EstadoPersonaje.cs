namespace POS500.Common;

/// <summary>
/// Estados/ánimos del personaje de Claude ("Chispa"). Cada uno tiene su
/// animación en PersonajeClaudeControl. Ver docs/personaje/.
/// </summary>
public enum EstadoPersonaje
{
    /// <summary>Flota tranquilo, parpadea de vez en cuando.</summary>
    Quieto,
    /// <summary>La chispa pulsa; está consultando/razonando.</summary>
    Pensando,
    /// <summary>Boca en movimiento; está respondiendo.</summary>
    Hablando,
    /// <summary>Saltito y destellos; algo salió bien.</summary>
    Feliz,
    /// <summary>Se inclina y el brillo se vuelve azul; algo falló.</summary>
    Preocupado
}
