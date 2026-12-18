using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS500.Common;
using POS500.Data;
using POS500.Models;
using POS500.Services;
using Serilog;

namespace POS500.ViewModels;

/// <summary>Una fila del historial de bugs, ya formateada para la tabla.</summary>
public sealed record ReporteFila(
    long Id, string Fecha, string Usuario, string Pantalla, string Seccion,
    string Origen, string Estado, string Version, string Descripcion);

/// <summary>
/// Apartado OCULTO del desarrollador (solo rol Programador / cuenta "Yu").
/// Muestra el historial de bugs de TODO el software desde este update y permite
/// enviarlo al técnico con el botón "Enviar Historial de Bugs". Para todos los
/// demás usuarios este apartado no existe en el menú.
/// </summary>
public partial class ProgramadorViewModel : ObservableObject, IPaginaAsincrona
{
    private readonly ReporteBugRepository _repo;
    private readonly ReporteBugService _reportes;

    public ProgramadorViewModel(ReporteBugRepository repo, ReporteBugService reportes)
    {
        _repo = repo;
        _reportes = reportes;

        PantallasReporte = new ObservableCollection<string>(CatalogoPantallas.NombresPantallas);
        _pantallaReporte = PantallasReporte.FirstOrDefault() ?? "Otra pantalla";
        SeccionesReporte = new ObservableCollection<string>(CatalogoPantallas.SeccionesDe(_pantallaReporte));
        _seccionReporte = SeccionesReporte.FirstOrDefault() ?? "General";
    }

    /// <summary>La App la asigna para abrir WhatsApp/carpeta en el fallback.</summary>
    public Action<string>? AbrirUrlSolicitado { get; set; }

    public ObservableCollection<ReporteFila> Historial { get; } = [];
    public ObservableCollection<string> PantallasReporte { get; }
    public ObservableCollection<string> SeccionesReporte { get; }

    [ObservableProperty] private string _pantallaReporte = string.Empty;
    [ObservableProperty] private string _seccionReporte = string.Empty;
    [ObservableProperty] private string _textoReporte = string.Empty;
    [ObservableProperty] private string _mensajeReporte = string.Empty;
    [ObservableProperty] private bool _ocupado;
    [ObservableProperty] private int _totalReportes;

    partial void OnPantallaReporteChanged(string value)
    {
        SeccionesReporte.Clear();
        foreach (var s in CatalogoPantallas.SeccionesDe(value))
            SeccionesReporte.Add(s);
        SeccionReporte = SeccionesReporte.FirstOrDefault() ?? "General";
    }

    public async Task RefrescarAsync()
    {
        try
        {
            var historial = await _repo.ObtenerTodosAsync(500);
            Historial.Clear();
            foreach (var r in historial)
                Historial.Add(new ReporteFila(
                    r.Id,
                    FechaNegocio.AUtcLocal(r.FechaUtc).ToString("yyyy-MM-dd HH:mm"),
                    $"{r.UsuarioNombre} ({r.Rol})",
                    r.Pantalla,
                    r.Seccion,
                    r.Origen == OrigenReporte.Programador ? "programador" : "cliente",
                    r.Enviado ? "enviado" : "pendiente",
                    r.AppVersion,
                    r.Descripcion));
            TotalReportes = Historial.Count;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "No se pudo cargar el historial de reportes");
        }
    }

    [RelayCommand]
    private async Task EnviarHistorialAsync()
    {
        MensajeReporte = string.Empty;
        if (string.IsNullOrWhiteSpace(TextoReporte))
        {
            MensajeReporte = "Escribe una nota o descripción antes de enviar el historial.";
            return;
        }

        try
        {
            Ocupado = true;
            var resultado = await _reportes.ReportarAsync(
                OrigenReporte.Programador, PantallaReporte, SeccionReporte, TextoReporte);

            MensajeReporte = resultado.MensajeUsuario;
            if (!resultado.Enviado && !string.IsNullOrWhiteSpace(resultado.UrlWhatsApp))
            {
                try { AbrirUrlSolicitado?.Invoke(resultado.UrlWhatsApp); } catch { /* sin navegador */ }
                try { AbrirUrlSolicitado?.Invoke(resultado.CarpetaArchivos); } catch { /* sin explorador */ }
            }
            if (resultado.Enviado) TextoReporte = string.Empty;
            await RefrescarAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Fallo al enviar el historial de bugs");
            MensajeReporte = "No se pudo enviar el historial: " + ex.Message;
        }
        finally
        {
            Ocupado = false;
        }
    }
}
