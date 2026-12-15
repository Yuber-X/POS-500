using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS500.Common;
using POS500.Services;
using POS500.Services.Asistente;
using POS500.Services.IA;

namespace POS500.ViewModels;

/// <summary>Un mensaje en la ventana del asistente.</summary>
public partial class MensajeVista : ObservableObject
{
    public bool EsUsuario { get; init; }
    public string Texto { get; init; } = string.Empty;
    public bool EsAsistente => !EsUsuario;
}

/// <summary>
/// ViewModel del asistente de Claude ("Chispa"). Maneja el chat, el estado del
/// personaje y el flujo de "Aumentar inteligencia". La seguridad real vive en los
/// Services (RBAC); aquí solo coordinamos UI. Nunca bloquea el POS: si la IA no
/// está disponible, lo dice con amabilidad.
/// </summary>
public partial class AsistenteViewModel : ObservableObject
{
    // Página de planes de Claude (Yuber: "enviarlo a los planes de claude").
    private const string UrlPlanes = "https://claude.ai/upgrade";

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

    /// <summary>Lo escribe App para abrir el navegador en la página de planes.</summary>
    public Action<string>? AbrirUrlSolicitado { get; set; }

    [ObservableProperty] private string _entrada = string.Empty;
    [ObservableProperty] private bool _abierto;
    [ObservableProperty] private bool _ocupado;
    [ObservableProperty] private EstadoPersonaje _estadoPersonaje = EstadoPersonaje.Quieto;

    /// <summary>True si hay key colocada y la inteligencia está activada.</summary>
    public bool Disponible => _asistente.EstaDisponible;

    [RelayCommand]
    private void Abrir()
    {
        Abierto = true;
        if (Mensajes.Count == 0)
            Saludar();
    }

    [RelayCommand]
    private void Cerrar() => Abierto = false;

    private void Saludar()
    {
        var nombre = SesionActual.HaySesionActiva ? SesionActual.Nombre : "";
        var hola = string.IsNullOrWhiteSpace(nombre) ? "¡Hola!" : $"¡Hola, {nombre}!";
        Mensajes.Add(new MensajeVista
        {
            EsUsuario = false,
            Texto = Disponible
                ? $"{hola} Soy Chispa, tu asistente. ¿En qué te ayudo? Puedo buscar precios, " +
                  "revisar el resumen del día o guiarte paso a paso."
                : $"{hola} Soy Chispa. Ahora mismo te respondo con mi guía básica (sin internet): " +
                  "pregúntame cómo hacer una factura, buscar un producto o cerrar la caja. Para que " +
                  "entienda mejor y revise datos del negocio, pulsa \"Aumentar inteligencia\"."
        });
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
                    "No encontré nada sobre eso en mi guía básica. Pruébalo con otras palabras " +
                    "(por ejemplo: factura, producto, caja), o pulsa \"Aumentar inteligencia\" para " +
                    "que pueda entenderte mejor."
            });
            EstadoPersonaje = EstadoPersonaje.Preocupado;
            return false;
        }

        Mensajes.Add(new MensajeVista { EsUsuario = false, Texto = FormatearTema(encontrados[0]) });

        // Si hubo varias coincidencias, ofrecemos las otras como pistas.
        if (encontrados.Count > 1)
        {
            var otras = string.Join("\n", encontrados.Skip(1).Take(3).Select(t => $"• {t.Titulo}"));
            Mensajes.Add(new MensajeVista
            {
                EsUsuario = false,
                Texto = "También te puedo ayudar con:\n" + otras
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
    /// Flujo de "Aumentar inteligencia": muestra los planes, abre la página de
    /// Claude y (si hay correo configurado) avisa a Yuber una sola vez.
    /// </summary>
    [RelayCommand]
    private async Task AumentarInteligenciaAsync()
    {
        Abierto = true;
        EstadoPersonaje = EstadoPersonaje.Feliz;

        Mensajes.Add(new MensajeVista
        {
            EsUsuario = false,
            Texto =
                "¡Gracias por querer activarme! 🧡\n\n" +
                "Para ser un asistente de verdad uso la inteligencia de Claude, que tiene un " +
                "costo mensual. Planes:\n\n" +
                "• Claude Pro — unos US$20/mes. Es el recomendado para el POS-500.\n" +
                "• Claude Max — para uso intenso (varios equipos).\n\n" +
                "Para el día a día del negocio, el de US$20 con el modelo Sonnet 5.5 es más que " +
                "suficiente. Te voy a abrir la página de planes de Claude.\n\n" +
                "👉 Importante: después de suscribirte, el técnico (Yuber) coloca la clave en " +
                "este equipo de forma remota (AnyDesk) y quedo activado. Ya le estoy avisando."
        });

        try { AbrirUrlSolicitado?.Invoke(UrlPlanes); } catch { /* sin navegador, no pasa nada */ }

        await AvisarAYuberAsync();
    }

    private async Task AvisarAYuberAsync()
    {
        if (_ajustes.SolicitudInteligenciaAvisada) return;       // ya se avisó
        var destino = _ajustes.CorreoDesarrollador?.Trim();
        if (string.IsNullOrWhiteSpace(destino) || !_email.EstaConfigurado) return;

        var negocio = _config.Actual.NombreNegocio;
        var asunto = $"[POS-500] {negocio} quiere Aumentar inteligencia";
        var cuerpo =
            $"El cliente \"{negocio}\" pulsó \"Aumentar inteligencia\" en el POS-500.\n\n" +
            "Posiblemente esté pensando en suscribirse a Claude. Tómate el tiempo de escribirle " +
            "para explicarle y, cuando tenga la suscripción, coloca la API key por AnyDesk " +
            "(Configuración → Inteligencia) y pruébala.\n\n" +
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
