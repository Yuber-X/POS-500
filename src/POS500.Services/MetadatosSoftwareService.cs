using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using POS500.Common;

namespace POS500.Services;

/// <summary>
/// Arma los "metadatos de todo el software" que acompañan cada reporte al
/// técnico: versión, sistema operativo, equipo, estado de la inteligencia
/// (Chispa/Claude) y el mapa de pantallas/secciones. Dos salidas: un JSON
/// compacto (se guarda con el reporte) y un Markdown legible (se adjunta al
/// correo). Es solo lectura: no toca la base de datos.
/// </summary>
public class MetadatosSoftwareService
{
    private readonly AjustesLocales _ajustes;
    private readonly ConfiguracionNegocioService _negocio;

    public MetadatosSoftwareService(AjustesLocales ajustes, ConfiguracionNegocioService negocio)
    {
        _ajustes = ajustes;
        _negocio = negocio;
    }

    /// <summary>JSON compacto para persistir junto al reporte (snapshot del momento).</summary>
    public string ConstruirJson()
    {
        var datos = new Dictionary<string, object?>
        {
            ["software"] = AppInfo.Nombre,
            ["version"] = AppInfo.Version,
            ["fecha_utc"] = DateTime.UtcNow.ToString("O"),
            ["negocio"] = _negocio.Actual.NombreNegocio,
            ["equipo"] = Environment.MachineName,
            ["usuario_windows"] = Environment.UserName,
            ["so"] = RuntimeInformation.OSDescription,
            ["arquitectura"] = RuntimeInformation.OSArchitecture.ToString(),
            ["runtime"] = RuntimeInformation.FrameworkDescription,
            ["cultura"] = CultureInfo.CurrentCulture.Name,
            ["inteligencia"] = new Dictionary<string, object?>
            {
                ["activada"] = _ajustes.InteligenciaActiva,
                ["hay_api_key"] = _ajustes.HayApiKey,
                ["disponible"] = _ajustes.InteligenciaDisponible,
                ["en_prueba"] = _ajustes.EnPruebaInteligencia,
                ["dias_restantes_prueba"] = _ajustes.DiasRestantesPrueba,
                ["permanente"] = _ajustes.InteligenciaPermanente,
                ["modelo"] = _ajustes.ModeloClaudeId
            }
        };
        return JsonSerializer.Serialize(datos, new JsonSerializerOptions { WriteIndented = false });
    }

    /// <summary>Markdown legible de los metadatos (para adjuntar al correo).</summary>
    public string ConstruirMarkdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Metadatos del software — {AppInfo.Nombre} {AppInfo.Version}");
        sb.AppendLine();
        sb.AppendLine($"- **Generado (UTC):** {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"- **Negocio:** {_negocio.Actual.NombreNegocio}");
        sb.AppendLine($"- **Equipo:** {Environment.MachineName}  ·  **Usuario Windows:** {Environment.UserName}");
        sb.AppendLine($"- **Sistema:** {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        sb.AppendLine($"- **Runtime:** {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"- **Cultura:** {CultureInfo.CurrentCulture.Name}");
        sb.AppendLine();
        sb.AppendLine("## Inteligencia (Chispa / Claude)");
        sb.AppendLine($"- Activada: {(_ajustes.InteligenciaActiva ? "sí" : "no")}");
        sb.AppendLine($"- API key colocada: {(_ajustes.HayApiKey ? "sí" : "no")}");
        sb.AppendLine($"- Disponible ahora: {(_ajustes.InteligenciaDisponible ? "sí" : "no")}");
        sb.AppendLine($"- En prueba: {(_ajustes.EnPruebaInteligencia ? $"sí ({_ajustes.DiasRestantesPrueba} día(s))" : "no")}");
        sb.AppendLine($"- Permanente: {(_ajustes.InteligenciaPermanente ? "sí" : "no")}");
        sb.AppendLine($"- Modelo: {_ajustes.ModeloClaudeId}");
        sb.AppendLine();
        sb.AppendLine("## Mapa de pantallas y secciones");
        foreach (var p in CatalogoPantallas.Pantallas)
            sb.AppendLine($"- **{p.Nombre}:** {string.Join(", ", p.Secciones)}");
        sb.AppendLine();
        return sb.ToString();
    }
}
