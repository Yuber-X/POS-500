namespace POS500.Common;

/// <summary>
/// Estados/ánimos del personaje de Claude ("Chispa"). Cada uno tiene su
/// animación en PersonajeClaudeControl. Ver docs/personaje/.
///
/// En reposo la boca es NEUTRA (inexpresiva), no triste. Las reacciones vivas
/// (asombrado, riéndose, feliz, hablando, pensando) solo aplican con la
/// inteligencia de Claude activa. <see cref="Triste"/> es exclusivo de cuando
/// se acaban los tokens y se mantiene hasta que se repongan.
/// </summary>
public enum EstadoPersonaje
{
    /// <summary>Flota tranquilo, parpadea de vez en cuando, boca neutra (😐).</summary>
    Quieto,
    /// <summary>La chispa pulsa; está consultando/razonando.</summary>
    Pensando,
    /// <summary>Boca en movimiento; está respondiendo.</summary>
    Hablando,
    /// <summary>Saltito y destellos; algo salió bien.</summary>
    Feliz,
    /// <summary>Ojos grandes y boca en "o"; algo lo sorprendió.</summary>
    Asombrado,
    /// <summary>Se ríe por algo simple: rebota con sonrisa grande.</summary>
    Riendo,
    /// <summary>Se inclina y el brillo se vuelve azul; algo falló (recuperable).</summary>
    Preocupado,
    /// <summary>Triste: SOLO cuando se agotan los tokens. Persiste hasta reponerlos.</summary>
    Triste
}
