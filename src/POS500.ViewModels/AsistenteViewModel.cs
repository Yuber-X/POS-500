using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS500.Common;
using POS500.Services;
using POS500.Services.Asistente;
using POS500.Services.IA;

namespace POS500.ViewModels;

/// <summary>Una opción (botón) dentro de un mensaje de Chispa.</summary>
public sealed record OpcionChispa(string Titulo, IRelayCommand Comando);

/// <summary>Un mensaje en la ventana del asistente.</summary>
public partial class MensajeVista : ObservableObject
{
    public bool EsUsuario { get; init; }
    public string Texto { get; init; } = string.Empty;
    public bool EsAsistente => !EsUsuario;

    /// <summary>Botones de respuesta (solo Chispa offline, que sigue guion).</summary>
    public IReadOnlyList<OpcionChispa> Opciones { get; init; } = [];
    public bool TieneOpciones => Opciones.Count > 0;
}

/// <summary>
/// ViewModel del asistente ("Chispa"). Maneja el chat, el estado del personaje y
/// el flujo de "Aumentar / Mantener inteligencia".
///
/// Dos modos:
///  • CHISPA OFFLINE (sin inteligencia): responde con el guion embebido por medio
///    de BOTONES (menú → temas). No hay texto libre: así siempre responde dentro
///    del guion.
///  • CLAUDE (inteligencia activada o en prueba): habilita el CHAT DE TEXTO, que
///    Claude necesita para interactuar libremente con el usuario.
///
/// La seguridad real vive en los Services (RBAC); aquí solo coordinamos UI. Nunca
/// bloquea el POS: si la IA no está disponible, cae a Chispa offline con amabilidad.
/// </summary>
public partial class AsistenteViewModel : ObservableObject
{
    // Página de la API de Claude (donde se crean las API keys y se recarga crédito).
    private const string UrlApiKeys = "https://platform.claude.com/";

    private readonly AsistenteClaudeService _asistente;
    private readonly AsistenteService _guion;
    private readonly AjustesLocales _ajustes;
    private readonly EmailService _email;
    private readonly ConfiguracionNegocioService _config;

    public AsistenteViewModel(AsistenteClaudeService asistente, AsistenteService guion,
        AjustesLocales ajustes, EmailService email, ConfiguracionNegocioService config)
    {
        _asistente = asistente;
        _guion = guion;
        _ajustes = ajustes;
        _email = email;
        _config = config;
    }

    public ObservableCollection<MensajeVista> Mensajes { get; } = [];

    /// <summary>Lo escribe App para abrir el navegador en la página de la API.</summary>
    public Action<string>? AbrirUrlSolicitado { get; set; }

    [ObservableProperty] private string _entrada = string.Empty;
    [ObservableProperty] private bool _abierto;
    [ObservableProperty] private bool _ocupado;
    [ObservableProperty] private EstadoPersonaje _estadoPersonaje = EstadoPersonaje.Quieto;

    /// <summary>True si la inteligencia de Claude puede operar (key + activada + prueba vigente).</summary>
    public bool Disponible => _asistente.EstaDisponible;

    /// <summary>True mientras corre la versión de prueba (contador vigente).</summary>
    public bool EnPrueba => _ajustes.EnPruebaInteligencia;

    /// <summary>Días que le quedan a la prueba.</summary>
    public int DiasRestantesPrueba => _ajustes.DiasRestantesPrueba;

    /// <summary>Texto del botón: "Mantener" durante la prueba, "Aumentar" si no.</summary>
    public string TextoBotonInteligencia =>
        EnPrueba ? "💛  Mantener Inteligencia" : "✨  Aumentar inteligencia";

    /// <summary>
    /// El botón se muestra cuando Claude NO está activo (para aumentar) o cuando
    /// corre la prueba (para mantener). Oculto si la inteligencia es permanente.
    /// </summary>
    public bool MostrarBotonInteligencia => !Disponible || EnPrueba;

    /// <summary>Leyenda del contador de prueba (vacía si no hay prueba).</summary>
    public string TextoPrueba =>
        EnPrueba ? $"Prueba activa — {DiasRestantesPrueba} día(s) restante(s)" : string.Empty;

    public bool MostrarTextoPrueba => EnPrueba;

    /// <summary>El chat de texto libre solo se habilita con la inteligencia de Claude.</summary>
    public bool ChatDeTextoHabilitado => Disponible;

    /// <summary>Recalcula las propiedades de estado (al abrir el panel o tras cambios).</summary>
    public void RefrescarEstado()
    {
        OnPropertyChanged(nameof(Disponible));
        OnPropertyChanged(nameof(EnPrueba));
        OnPropertyChanged(nameof(DiasRestantesPrueba));
        OnPropertyChanged(nameof(TextoBotonInteligencia));
        OnPropertyChanged(nameof(MostrarBotonInteligencia));
        OnPropertyChanged(nameof(TextoPrueba));
        OnPropertyChanged(nameof(MostrarTextoPrueba));
        OnPropertyChanged(nameof(ChatDeTextoHabilitado));
    }

    [RelayCommand]
    private void Abrir()
    {
        Abierto = true;
        RefrescarEstado();
        if (Mensajes.Count == 0)
            Saludar();
    }

    [RelayCommand]
    private void Cerrar() => Abierto = false;

    private void Saludar()
    {
        var nombre = SesionActual.HaySesionActiva ? SesionActual.Nombre : "";
        var hola = string.IsNullOrWhiteSpace(nombre) ? "¡Hola!" : $"¡Hola, {nombre}!";

        if (Disponible)
        {
            // Modo Claude: chat de texto libre.
            Mensajes.Add(new MensajeVista
            {
                EsUsuario = false,
                Texto = $"{hola} Soy Chispa, con la inteligencia de Claude activada. " +
                        "Escríbeme lo que necesites: puedo buscar precios, revisar el resumen del " +
                        "día o guiarte paso a paso."
            });
            return;
        }

        // Modo Chispa offline: todo por botones (sigue un guion).
        Mensajes.Add(new MensajeVista
        {
            EsUsuario = false,
            Texto = $"{hola} Soy Chispa, el asistente de POS-500, ¿en qué te puedo ayudar?",
            Opciones = [new OpcionChispa("📋  Menú", new RelayCommand(MostrarMenu))]
        });
    }

    /// <summary>Despliega los temas del guion como botones.</summary>
    private void MostrarMenu()
    {
        var opciones = _guion.Temas
            .Select(t => new OpcionChispa(t.Titulo, new RelayCommand(() => ResponderTema(t))))
            .ToList();

        if (opciones.Count == 0)
        {
            Mensajes.Add(new MensajeVista
            {
                EsUsuario = false,
                Texto = "Por ahora no tengo temas cargados en mi guía."
            });
            return;
        }

        Mensajes.Add(new MensajeVista
        {
            EsUsuario = false,
            Texto = "Estos son los temas en los que te puedo guiar. Toca uno:",
            Opciones = opciones
        });
        EstadoPersonaje = EstadoPersonaje.Feliz;
    }

    /// <summary>Responde un tema del guion (la elección del botón hace de "pregunta").</summary>
    private void ResponderTema(TemaAsistente tema)
    {
        Mensajes.Add(new MensajeVista { EsUsuario = true, Texto = tema.Titulo });
        Mensajes.Add(new MensajeVista { EsUsuario = false, Texto = FormatearTema(tema) });
        Mensajes.Add(new MensajeVista
        {
            EsUsuario = false,
            Texto = "¿Te ayudo con algo más?",
            Opciones = [new OpcionChispa("📋  Menú", new RelayCommand(MostrarMenu))]
        });
        EstadoPersonaje = EstadoPersonaje.Quieto;
    }

    [RelayCommand(CanExecute = nameof(PuedeEnviar))]
    private async Task EnviarAsync()
    {
        var texto = Entrada.Trim();
        if (texto.Length == 0) return;

        Mensajes.Add(new MensajeVista { EsUsuario = true, Texto = texto });
        Entrada = string.Empty;

        // Sin inteligencia activada: respondemos con el guión offline.
        if (!Disponible)
        {
            ResponderConGuion(texto);
            return;
        }

        Ocupado = true;
        EstadoPersonaje = EstadoPersonaje.Pensando;
        EnviarCommand.NotifyCanExecuteChanged();
        try
        {
            var historial = Mensajes
                .Where(m => !m.TieneOpciones)   // los mensajes de menú no van al modelo
                .Select(m => new MensajeChat(m.EsUsuario ? "user" : "assistant", m.Texto))
                .ToList();

            var resp = await _asistente.PreguntarAsync(historial);
            if (!resp.Ok)
            {
                // Claude no pudo (sin internet, sin saldo): caemos al guión offline.
                // Si el guión tampoco tiene nada, mostramos el mensaje de Claude.
                if (ResponderConGuion(texto, mensajeSiVacio: resp.Texto)) return;
            }
            else
            {
                Mensajes.Add(new MensajeVista { EsUsuario = false, Texto = resp.Texto });
            }
            EstadoPersonaje = resp.Ok ? EstadoPersonaje.Quieto : EstadoPersonaje.Preocupado;
        }
        finally
        {
            Ocupado = false;
            EnviarCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    /// Responde con el guión offline (coincidencia por palabras clave). Devuelve
    /// true si encontró y respondió algo. Si no encontró nada, muestra
    /// <paramref name="mensajeSiVacio"/> (o un texto amable por defecto) y
    /// devuelve false.
    /// </summary>
    private bool ResponderConGuion(string consulta, string? mensajeSiVacio = null)
    {
        var encontrados = _guion.Buscar(consulta);
        if (encontrados.Count == 0)
        {
            Mensajes.Add(new MensajeVista
            {
                EsUsuario = false,
                Texto = mensajeSiVacio ??
                    "No encontré nada sobre eso en mi guía básica. Toca el Menú y elige un tema.",
                Opciones = [new OpcionChispa("📋  Menú", new RelayCommand(MostrarMenu))]
            });
            EstadoPersonaje = EstadoPersonaje.Preocupado;
            return false;
        }

        Mensajes.Add(new MensajeVista { EsUsuario = false, Texto = FormatearTema(encontrados[0]) });

        // Si hubo varias coincidencias, ofrecemos las otras como botones.
        if (encontrados.Count > 1)
        {
            var otras = encontrados.Skip(1).Take(3)
                .Select(t => new OpcionChispa(t.Titulo, new RelayCommand(() => ResponderTema(t))))
                .ToList();
            Mensajes.Add(new MensajeVista
            {
                EsUsuario = false,
                Texto = "También te puedo ayudar con:",
                Opciones = otras
            });
        }

        EstadoPersonaje = EstadoPersonaje.Quieto;
        return true;
    }

    /// <summary>Arma el texto de un tema del guión: respuesta + pasos numerados.</summary>
    private static string FormatearTema(TemaAsistente tema)
    {
        var sb = new StringBuilder();
        sb.Append(tema.Respuesta);
        if (tema.Pasos.Count > 0)
        {
            sb.Append("\n");
            foreach (var paso in tema.Pasos)
            {
                sb.Append($"\n{paso.Numero}. {paso.Texto}");
                if (!string.IsNullOrWhiteSpace(paso.Pista))
                    sb.Append($"\n   💡 {paso.Pista}");
            }
        }
        return sb.ToString();
    }

    private bool PuedeEnviar() => !Ocupado;

    /// <summary>
    /// Flujo del botón de inteligencia. Si corre la prueba, explica cómo
    /// MANTENERLA; si no, cómo AUMENTARLA. En ambos casos muestra los precios por
    /// API key, abre platform.claude.com y (si hay correo) avisa a Yuber una vez.
    /// </summary>
    [RelayCommand]
    private async Task AumentarInteligenciaAsync()
    {
        Abierto = true;
        EstadoPersonaje = EstadoPersonaje.Feliz;

        Mensajes.Add(new MensajeVista { EsUsuario = false, Texto = EnPrueba ? TextoMantener() : TextoAumentar() });

        try { AbrirUrlSolicitado?.Invoke(UrlApiKeys); } catch { /* sin navegador, no pasa nada */ }

        await AvisarAYuberAsync();
    }

    private string TextoAumentar() =>
        "¡Gracias por querer activarme! 🧡\n\n" +
        "Para ser un asistente de verdad uso la inteligencia de Claude. Se paga por uso con una " +
        "API key (NO es la suscripción de claude.ai):\n\n" +
        "• La clave se crea en platform.claude.com y se recarga desde US$5 de crédito.\n" +
        "• Para el POS lo mejor es el modelo Haiku: el más barato y rápido (cada consulta cuesta " +
        "centavos; con US$5 rinde muchísimo).\n" +
        "• Si se quiere más calidad: Sonnet (más caro) u Opus (el más caro).\n\n" +
        "Te abro platform.claude.com. Después el técnico (Yuber) coloca la clave en este equipo " +
        "de forma remota (AnyDesk) y quedo activado. Ya le estoy avisando.";

    private string TextoMantener() =>
        $"¡Qué bueno que te sirvo! 💛\n\nEstás en la versión de PRUEBA: te quedan " +
        $"{DiasRestantesPrueba} día(s).\n\n" +
        "Para MANTENER la inteligencia cuando termine la prueba hace falta una API key de Claude " +
        "(se paga por uso, desde US$5 de crédito en platform.claude.com; con el modelo Haiku rinde " +
        "muchísimo). Si no se mantiene, al terminar vuelvo a mi guía básica por botones.\n\n" +
        "Te abro platform.claude.com. El técnico (Yuber) la deja fija por AnyDesk. Ya le aviso.";

    private async Task AvisarAYuberAsync()
    {
        if (_ajustes.SolicitudInteligenciaAvisada) return;       // ya se avisó
        var destino = _ajustes.CorreoDesarrollador?.Trim();
        if (string.IsNullOrWhiteSpace(destino) || !_email.EstaConfigurado) return;

        var negocio = _config.Actual.NombreNegocio;
        var accion = EnPrueba ? "Mantener inteligencia" : "Aumentar inteligencia";
        var asunto = $"[POS-500] {negocio} quiere {accion}";
        var cuerpo =
            $"El cliente \"{negocio}\" pulsó \"{accion}\" en el POS-500.\n\n" +
            "Posiblemente esté pensando en usar la inteligencia de Claude. Tómate el tiempo de " +
            "escribirle para explicarle y, cuando tenga el crédito/clave, coloca la API key por " +
            "AnyDesk (Configuración → Inteligencia) y pruébala.\n\n" +
            $"Fecha: {FechaNegocio.AhoraLocal():yyyy-MM-dd HH:mm} (hora RD)\n" +
            "— Aviso automático del POS-500.";

        try
        {
            await _email.EnviarAsync(destino, asunto, cuerpo);
            _ajustes.SolicitudInteligenciaAvisada = true;
            _ajustes.Guardar();
        }
        catch { /* el aviso es "nice to have"; no romper el flujo del cliente */ }
    }
}
