using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace POS500.Common;

/// <summary>Tamaño de texto de la interfaz (patrón PrestControl).</summary>
public enum TamanoTexto
{
    Pequeno,
    Mediano,
    Grande
}

/// <summary>
/// Preferencias locales del equipo (NO van a la base de datos: son por PC).
/// Se persisten como JSON junto al ejecutable. Los datos compartidos del
/// negocio (ITBIS, RNC, numeración...) viven en la tabla configuracion_negocio.
/// </summary>
public class AjustesLocales
{
    public TamanoTexto TamanoTexto { get; set; } = TamanoTexto.Pequeno;

    // Export automático a Excel (activable en Configuración)
    public bool ExportAutomaticoActivo { get; set; }
    public int ExportAutomaticoCadaDias { get; set; } = 30;
    public string? ExportAutomaticoCarpeta { get; set; }
    public DateTime? UltimaExportacionUtc { get; set; }

    // Aviso al iniciar sesión (spec §8.2): caducidad + stock bajo
    public bool AvisoCaducidadActivo { get; set; } = true;
    public int AvisoCaducidadDias { get; set; } = 30;
    public bool AvisoStockBajoActivo { get; set; } = true;
    public int AvisoStockBajoUmbral { get; set; } = 10;
    /// <summary>Ids de productos silenciados con "No volver a avisar".</summary>
    public List<long> AvisoProductosSilenciados { get; set; } = [];

    // Impresión y ticket (spec §8.3.G — preferencia por terminal)
    public string? ImpresoraPredeterminada { get; set; }
    /// <summary>
    /// "80mm" (térmica de caja) o "Carta" (impresora común). Hasta el
    /// 2026-10-01 este ajuste existía pero no lo leía nadie: el ticket siempre
    /// salía de 80 mm, aunque el negocio imprimiera en una láser.
    /// </summary>
    public string TamanoPapel { get; set; } = "80mm";      // 80mm | Carta
    public int CopiasTicket { get; set; } = 1;
    public string? TicketEncabezado { get; set; }
    /// <summary>OFF (default): al cobrar se imprime directo sin preguntar (pedido Yuber 2026-07-12).</summary>
    public bool MostrarVistaPreviaTicket { get; set; }
    public string? TicketPie { get; set; } = "Gracias por su compra";

    // Gestión de sesión (spec §8.3.J)
    public int MinutosInactividadLogout { get; set; } = 30;   // 0 = nunca
    public bool RequierePasswordOperacionesSensibles { get; set; } = true;

    // Cierre automático del cuadre de caja (pedido Yuber 2026-07-12).
    // A la hora indicada, la app cierra el cuadre del día de todos los cajeros
    // con ventas. Es por equipo: se activa en la PC que queda encendida.
    public bool CierreAutomaticoActivo { get; set; }
    /// <summary>Hora del día de negocio (0–23) en que se cierra la caja.</summary>
    public int CierreAutomaticoHora { get; set; } = 22;
    /// <summary>Último día de negocio ya cerrado automáticamente (evita repetir).</summary>
    public DateOnly? UltimoCierreAutomatico { get; set; }

    private static readonly string Ruta = Path.Combine(AppContext.BaseDirectory, "ajustes.json");
    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

    /// <summary>True si el ticket se imprime en hoja Carta y no en 80 mm.</summary>
    public bool TicketEnCarta =>
        string.Equals(TamanoPapel, "Carta", StringComparison.OrdinalIgnoreCase);

    /// <summary>Factor de escala de la UI según el tamaño elegido.</summary>
    public double FactorEscala => TamanoTexto switch
    {
        TamanoTexto.Mediano => 1.12,
        TamanoTexto.Grande => 1.25,
        _ => 1.0
    };

    public static AjustesLocales Cargar()
    {
        try
        {
            if (File.Exists(Ruta))
                return JsonSerializer.Deserialize<AjustesLocales>(File.ReadAllText(Ruta)) ?? new AjustesLocales();
        }
        catch (Exception)
        {
            // Archivo corrupto → se regenera con defaults (no es dato crítico)
        }
        return new AjustesLocales();
    }

    public void Guardar() => File.WriteAllText(Ruta, JsonSerializer.Serialize(this, Opciones));

    // ---------- Aviso de caducidad por correo (Gmail) ----------
    // Portado de la suite el 2026-07-31. En el punto de venta el correo NO va a
    // los clientes: va al DUEÑO, avisandole de la mercancia que se esta por
    // vencer. El cliente del mostrador no debe nada; lo que corre riesgo es el
    // inventario.

    public bool RecordatoriosActivos { get; set; }
    /// <summary>Cuenta Gmail que ENVIA el aviso.</summary>
    public string GmailRemitente { get; set; } = string.Empty;
    /// <summary>
    /// Contrasena de APLICACION de Gmail, cifrada con DPAPI (nunca texto
    /// plano). Se lee y escribe con GmailAppPassword; este campo es el blob
    /// que se persiste en el JSON.
    /// </summary>
    public string GmailAppPasswordCifrada { get; set; } = string.Empty;
    /// <summary>Correo del dueno: el UNICO destinatario del aviso.</summary>
    public string CorreoDueno { get; set; } = string.Empty;
    /// <summary>Enviar el aviso automaticamente al abrir el programa.</summary>
    public bool RecordatoriosAutomaticos { get; set; }
    public DateTime? UltimoRecordatorioUtc { get; set; }

    /// <summary>Contrasena de app de Gmail en texto plano (cifra/descifra con DPAPI).</summary>
    [JsonIgnore]
    public string GmailAppPassword
    {
        get => Secreto.Revelar(GmailAppPasswordCifrada);
        set => GmailAppPasswordCifrada = Secreto.Proteger(value);
    }

    // ---------- "Aumentar inteligencia" (asistente con la API de Claude) ----------
    // Capa OPCIONAL y ONLINE. El POS base funciona igual sin esto. La API key la
    // coloca Yuber por AnyDesk (ver docs/ASISTENTE-IA.md). Es por PC.

    /// <summary>Correo del técnico (Yuber) por defecto para los avisos de inteligencia.</summary>
    public const string CorreoTecnicoPorDefecto = "yubersantanalizardo@gmail.com";

    /// <summary>Duración de la versión de prueba de la inteligencia, en días.</summary>
    public const int DiasPruebaInteligencia = 8;

    /// <summary>
    /// API key de la consola de Anthropic, cifrada con DPAPI (nunca en claro).
    /// Blob persistido en el JSON; se lee/escribe con ApiKeyClaude.
    /// </summary>
    public string ApiKeyClaudeCifrada { get; set; } = string.Empty;

    /// <summary>True cuando la inteligencia quedó activada (hay key y Yuber la encendió).</summary>
    public bool InteligenciaActiva { get; set; }

    /// <summary>Id del modelo elegido en el selector. Vacío = el de por defecto (Sonnet 5.5).</summary>
    public string ModeloClaudeId { get; set; } = string.Empty;

    /// <summary>Tope de tokens por día (red de seguridad de costo). 0 = sin tope.</summary>
    public int TopeTokensDia { get; set; } = 200_000;

    /// <summary>Tokens consumidos en el día de negocio <see cref="FechaTokens"/>.</summary>
    public int TokensUsadosHoy { get; set; }
    public DateOnly? FechaTokens { get; set; }

    /// <summary>
    /// True si ya se avisó a Yuber (correo) de que este cliente quiere activar la
    /// inteligencia. Evita mandar el mismo correo cada vez que pulsan el botón.
    /// </summary>
    public bool SolicitudInteligenciaAvisada { get; set; }

    /// <summary>
    /// Inicio (UTC) de la versión de PRUEBA de 8 días. null = no hay prueba en
    /// curso (la inteligencia está apagada o quedó fija como permanente).
    /// </summary>
    public DateTime? PruebaInteligenciaInicioUtc { get; set; }

    /// <summary>
    /// True si la inteligencia quedó FIJA (el cliente decidió mantenerla): no hay
    /// contador ni expiración. Se marca al activar sin prueba o al "mantener".
    /// </summary>
    public bool InteligenciaPermanente { get; set; }

    /// <summary>
    /// True una vez que se mostró la animación de "evolución" de Chispa (la
    /// primera vez que se abre el asistente ya con la inteligencia aumentada).
    /// Se reinicia al desactivar la inteligencia, para que vuelva a verse si
    /// más adelante se reactiva.
    /// </summary>
    public bool EvolucionInteligenciaMostrada { get; set; }

    /// <summary>
    /// Correo del desarrollador (Yuber) para el aviso de "Aumentar inteligencia".
    /// Por defecto el de trabajo (<see cref="CorreoTecnicoPorDefecto"/>); el técnico
    /// lo puede cambiar en Configuración. Vacío = no se manda correo.
    /// </summary>
    public string CorreoDesarrollador { get; set; } = CorreoTecnicoPorDefecto;

    /// <summary>API key de Claude en texto plano (cifra/descifra con DPAPI).</summary>
    [JsonIgnore]
    public string ApiKeyClaude
    {
        get => Secreto.Revelar(ApiKeyClaudeCifrada);
        set => ApiKeyClaudeCifrada = Secreto.Proteger(value);
    }

    /// <summary>True si hay una API key colocada (esté o no activada).</summary>
    [JsonIgnore]
    public bool HayApiKey => !string.IsNullOrWhiteSpace(ApiKeyClaudeCifrada);

    /// <summary>
    /// Días que le quedan a la prueba (redondeado hacia arriba). 0 si no hay
    /// prueba, si ya expiró o si la inteligencia es permanente.
    /// </summary>
    [JsonIgnore]
    public int DiasRestantesPrueba
    {
        get
        {
            if (PruebaInteligenciaInicioUtc is null || InteligenciaPermanente) return 0;
            var transcurridos = (DateTime.UtcNow - PruebaInteligenciaInicioUtc.Value).TotalDays;
            return Math.Max(0, (int)Math.Ceiling(DiasPruebaInteligencia - transcurridos));
        }
    }

    /// <summary>True si hay una prueba en curso (iniciada, no permanente, con días).</summary>
    [JsonIgnore]
    public bool EnPruebaInteligencia =>
        PruebaInteligenciaInicioUtc is not null && !InteligenciaPermanente && DiasRestantesPrueba > 0;

    /// <summary>True si la prueba se inició pero ya se le acabaron los días.</summary>
    [JsonIgnore]
    public bool PruebaInteligenciaExpirada =>
        PruebaInteligenciaInicioUtc is not null && !InteligenciaPermanente && DiasRestantesPrueba <= 0;

    /// <summary>
    /// True si el asistente de Claude puede operar: hay key, está activado y, si
    /// es una prueba, todavía no expiró (al expirar vuelve a Chispa offline).
    /// </summary>
    [JsonIgnore]
    public bool InteligenciaDisponible => InteligenciaActiva && HayApiKey && !PruebaInteligenciaExpirada;
}
