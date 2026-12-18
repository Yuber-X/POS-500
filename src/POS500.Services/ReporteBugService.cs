using System.Text;
using POS500.Common;
using POS500.Data;
using POS500.Models;
using Serilog;

namespace POS500.Services;

/// <summary>Qué pasó al reportar: para que la UI sepa qué mensaje mostrar.</summary>
/// <param name="Enviado">True si el correo salió al técnico.</param>
/// <param name="MensajeUsuario">Texto amable para mostrar al cliente.</param>
/// <param name="CarpetaArchivos">Carpeta donde quedaron los .md (siempre se generan).</param>
/// <param name="UrlWhatsApp">Si el correo no salió: URL de WhatsApp al técnico para el fallback.</param>
public record ResultadoReporte(bool Enviado, string MensajeUsuario, string CarpetaArchivos, string? UrlWhatsApp);

/// <summary>
/// Motor del reporte al técnico (feature 2026-12-18). Guarda cada reporte en el
/// historial (reporte_bug), arma dos archivos .md — (1) el reporte actual del
/// cliente, resaltado como LO PRINCIPAL, y (2) el historial completo + los
/// metadatos del software — y lo envía automáticamente por correo al técnico.
///
/// Si el correo no está configurado o falla, NO se pierde nada: los .md quedan
/// guardados en disco y se devuelve una URL de WhatsApp al técnico para que el
/// cliente los mande.
/// </summary>
public class ReporteBugService
{
    private readonly ReporteBugRepository _repo;
    private readonly EmailService _email;
    private readonly MetadatosSoftwareService _metadatos;
    private readonly AjustesLocales _ajustes;
    private readonly ConfiguracionNegocioService _negocio;

    public ReporteBugService(ReporteBugRepository repo, EmailService email,
        MetadatosSoftwareService metadatos, AjustesLocales ajustes, ConfiguracionNegocioService negocio)
    {
        _repo = repo;
        _email = email;
        _metadatos = metadatos;
        _ajustes = ajustes;
        _negocio = negocio;
    }

    /// <summary>Carpeta donde se guardan los .md (LocalAppData\POS-500\reportes).</summary>
    public static string CarpetaReportes =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "POS-500", "reportes");

    /// <summary>
    /// Registra y envía un reporte. <paramref name="origen"/> distingue el que
    /// manda el cliente desde Configuración del que manda el programador.
    /// </summary>
    public async Task<ResultadoReporte> ReportarAsync(OrigenReporte origen, string pantalla,
        string seccion, string descripcion, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(descripcion))
            throw new ArgumentException("Escribe el error o el cambio que deseas antes de enviar.", nameof(descripcion));

        var reporte = new ReporteBug
        {
            FechaUtc = DateTime.UtcNow,
            UsuarioId = SesionActual.HaySesionActiva ? SesionActual.Id : null,
            UsuarioNombre = SesionActual.HaySesionActiva ? SesionActual.Nombre : "(sin sesión)",
            Rol = SesionActual.Rol,
            Origen = origen,
            Pantalla = string.IsNullOrWhiteSpace(pantalla) ? "Otra pantalla" : pantalla.Trim(),
            Seccion = string.IsNullOrWhiteSpace(seccion) ? "General" : seccion.Trim(),
            Descripcion = descripcion.Trim(),
            AppVersion = AppInfo.Version,
            Metadatos = _metadatos.ConstruirJson(),
            Enviado = false
        };

        // 1) Historial: se guarda SIEMPRE, aunque el correo no salga.
        await _repo.InsertarAsync(reporte, ct);

        // 2) Archivos .md.
        Directory.CreateDirectory(CarpetaReportes);
        var sello = DateTime.Now.ToString("yyyy-MM-dd_HHmm");
        var rutaActual = Path.Combine(CarpetaReportes, $"reporte-actual_{sello}.md");
        var rutaHistorial = Path.Combine(CarpetaReportes, $"historial-completo_{sello}.md");

        await File.WriteAllTextAsync(rutaActual, ConstruirReporteActualMd(reporte), Encoding.UTF8, ct);
        var historial = await _repo.ObtenerTodosAsync(500, ct);
        await File.WriteAllTextAsync(rutaHistorial, ConstruirHistorialMd(historial), Encoding.UTF8, ct);

        // 3) Correo con los dos .md adjuntos.
        var destino = string.IsNullOrWhiteSpace(_ajustes.CorreoDesarrollador)
            ? AjustesLocales.CorreoTecnicoPorDefecto
            : _ajustes.CorreoDesarrollador;

        var asunto = $"[{AppInfo.Nombre}] Reporte de {_negocio.Actual.NombreNegocio} — {reporte.Pantalla} / {reporte.Seccion}";
        var cuerpo = ConstruirCuerpoCorreo(reporte);

        if (_email.EstaConfigurado)
        {
            try
            {
                await _email.EnviarAsync(destino, asunto, cuerpo, new[] { rutaActual, rutaHistorial }, ct);
                reporte.Enviado = true;
                await _repo.MarcarEnviadoAsync(reporte.Id, ct);
                return new ResultadoReporte(true,
                    $"¡Listo! Tu reporte se envió al técnico ({destino}). Gracias por avisar.",
                    CarpetaReportes, UrlWhatsApp: null);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "No se pudo enviar el reporte por correo; se cae al fallback de WhatsApp.");
            }
        }

        // 4) Fallback: los .md quedan guardados y se ofrece WhatsApp al técnico.
        var mensajeWa = Uri.EscapeDataString(
            $"Hola, soy de {_negocio.Actual.NombreNegocio}. Te envío un reporte del {AppInfo.Nombre} " +
            $"({reporte.Pantalla} / {reporte.Seccion}). Te adjunto los archivos del reporte.");
        var urlWa = $"{Soporte.UrlWhatsApp}?text={mensajeWa}";

        return new ResultadoReporte(false,
            "Tu reporte quedó guardado. El correo no está configurado en este equipo, así que te abro " +
            "WhatsApp para enviárselo al técnico; adjunta los dos archivos de la carpeta que se abrió.",
            CarpetaReportes, urlWa);
    }

    // ---------- armado de los .md ----------

    private string ConstruirCuerpoCorreo(ReporteBug r) =>
        "⬇️ LO PRINCIPAL PARA LEER: el archivo adjunto \"reporte-actual\" (lo que especificó el cliente).\n" +
        "El archivo \"historial-completo\" trae todos los reportes anteriores + los metadatos del software.\n\n" +
        $"Negocio: {_negocio.Actual.NombreNegocio}\n" +
        $"Pantalla: {r.Pantalla}  ·  Sección: {r.Seccion}\n" +
        $"Usuario: {r.UsuarioNombre} ({r.Rol})  ·  Origen: {(r.Origen == OrigenReporte.Programador ? "programador" : "cliente")}\n" +
        $"{AppInfo.Nombre} {r.AppVersion}  ·  Fecha (RD): {FechaNegocio.AhoraLocal():yyyy-MM-dd HH:mm}\n\n" +
        "— Lo que escribió —\n" +
        r.Descripcion;

    private string ConstruirReporteActualMd(ReporteBug r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# 🔴 REPORTE DEL CLIENTE — LO PRINCIPAL PARA LEER");
        sb.AppendLine();
        sb.AppendLine("> Este es el motivo del reporte. El historial completo y los metadatos van en el otro archivo.");
        sb.AppendLine();
        sb.AppendLine($"- **Negocio:** {_negocio.Actual.NombreNegocio}");
        sb.AppendLine($"- **Pantalla:** {r.Pantalla}");
        sb.AppendLine($"- **Sección:** {r.Seccion}");
        sb.AppendLine($"- **Usuario:** {r.UsuarioNombre} ({r.Rol})");
        sb.AppendLine($"- **Origen:** {(r.Origen == OrigenReporte.Programador ? "programador" : "cliente")}");
        sb.AppendLine($"- **{AppInfo.Nombre}:** {r.AppVersion}");
        sb.AppendLine($"- **Fecha (RD):** {FechaNegocio.AhoraLocal():yyyy-MM-dd HH:mm}");
        sb.AppendLine();
        sb.AppendLine("## ✍️ Lo que escribió el cliente");
        sb.AppendLine();
        sb.AppendLine(r.Descripcion);
        sb.AppendLine();
        return sb.ToString();
    }

    private string ConstruirHistorialMd(IReadOnlyList<ReporteBug> historial)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Historial completo de reportes — {_negocio.Actual.NombreNegocio}");
        sb.AppendLine();
        sb.AppendLine($"Total de reportes: **{historial.Count}** · Generado (RD): {FechaNegocio.AhoraLocal():yyyy-MM-dd HH:mm}");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();
        sb.Append(_metadatos.ConstruirMarkdown());
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("## Reportes (más reciente primero)");
        sb.AppendLine();
        foreach (var r in historial)
        {
            sb.AppendLine($"### #{r.Id} — {r.Pantalla} / {r.Seccion}  ({(r.Enviado ? "enviado" : "pendiente")})");
            sb.AppendLine($"- Fecha (UTC): {r.FechaUtc:yyyy-MM-dd HH:mm}  ·  Usuario: {r.UsuarioNombre} ({r.Rol})  ·  " +
                          $"Origen: {(r.Origen == OrigenReporte.Programador ? "programador" : "cliente")}  ·  Versión: {r.AppVersion}");
            sb.AppendLine();
            sb.AppendLine(r.Descripcion);
            sb.AppendLine();
        }
        return sb.ToString();
    }
}
