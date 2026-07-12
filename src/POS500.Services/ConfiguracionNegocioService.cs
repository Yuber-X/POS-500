using POS500.Data;
using POS500.Models;

namespace POS500.Services;

/// <summary>
/// Singleton con la configuración del negocio cargada al iniciar (patrón
/// similar a SesionActual, spec §8.5). La pantalla de Configuración (Fase 6)
/// llamará RecargarAsync tras guardar cambios.
/// </summary>
public class ConfiguracionNegocioService
{
    private readonly ConfiguracionNegocioRepository _repositorio;

    public ConfiguracionNegocioService(ConfiguracionNegocioRepository repositorio) =>
        _repositorio = repositorio;

    /// <summary>Configuración vigente. Disponible tras CargarAsync (arranque).</summary>
    public ConfiguracionNegocio Actual { get; private set; } = new();

    public async Task CargarAsync(CancellationToken ct = default) =>
        Actual = await _repositorio.ObtenerAsync(ct);

    public Task RecargarAsync(CancellationToken ct = default) => CargarAsync(ct);
}
