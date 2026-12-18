namespace POS500.Models;

/// <summary>Desde dónde se originó el reporte al técnico.</summary>
public enum OrigenReporte
{
    /// <summary>El cliente lo escribió en Configuración → "Reportar al Técnico".</summary>
    Cliente,
    /// <summary>El programador lo envió desde su apartado oculto ("Enviar Historial de Bugs").</summary>
    Programador
}

/// <summary>
/// Un reporte al técnico (bug o cambio deseado). La tabla reporte_bug es
/// inmutable: solo INSERT y SELECT. Acumula el historial "de todo el software"
/// que el programador ve en su apartado oculto.
/// </summary>
public class ReporteBug
{
    public long Id { get; set; }
    public DateTime FechaUtc { get; set; }
    public long? UsuarioId { get; set; }

    /// <summary>Nombre del usuario al momento del reporte (sobrevive a su borrado).</summary>
    public string UsuarioNombre { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public OrigenReporte Origen { get; set; }

    /// <summary>Menú/pantalla al que se refiere (etiqueta del desplegable).</summary>
    public string Pantalla { get; set; } = string.Empty;

    /// <summary>Sección dentro de esa pantalla.</summary>
    public string Seccion { get; set; } = string.Empty;

    /// <summary>Lo que escribió el cliente (el error o el cambio deseado).</summary>
    public string Descripcion { get; set; } = string.Empty;

    public string AppVersion { get; set; } = string.Empty;

    /// <summary>Snapshot JSON de los metadatos del software al momento del reporte.</summary>
    public string? Metadatos { get; set; }

    /// <summary>True si el correo salió; false si cayó al fallback (WhatsApp/local).</summary>
    public bool Enviado { get; set; }
}
