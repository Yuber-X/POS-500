using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS500.Common;
using POS500.Models;
using POS500.Services;
using Serilog;

namespace POS500.ViewModels;

/// <summary>
/// Cuadre de caja: totales del turno de un cajero en un día de negocio.
/// Un Cajero solo ve el suyo; con 'cuadre_todos' se puede elegir a cualquiera.
/// Cerrar el cuadre lo congela (no se puede modificar después).
/// </summary>
public partial class CuadreViewModel : ObservableObject, IPaginaAsincrona
{
    private readonly CuadreService _cuadres;
    private readonly IDialogService _dialogos;

    public CuadreViewModel(CuadreService cuadres, IDialogService dialogos)
    {
        _cuadres = cuadres;
        _dialogos = dialogos;
        _fecha = FechaNegocio.Hoy.ToDateTime(TimeOnly.MinValue);
    }

    public ObservableCollection<Opcion<long>> Cajeros { get; } = [];

    [ObservableProperty] private Opcion<long>? _cajeroSeleccionado;
    [ObservableProperty] private DateTime _fecha;
    [ObservableProperty] private string _nombreCajero = string.Empty;
    [ObservableProperty] private int _totalFacturas;
    [ObservableProperty] private decimal _totalVendido;
    [ObservableProperty] private decimal _totalEfectivo;
    [ObservableProperty] private decimal _totalTarjeta;
    [ObservableProperty] private decimal _totalTransferencia;
    [ObservableProperty] private decimal _totalMixto;
    [ObservableProperty] private int _facturasAnuladas;
    [ObservableProperty] private decimal _montoAnulado;
    [ObservableProperty] private string _tiempoActivoTexto = "—";
    [ObservableProperty] private bool _yaCerrado;
    [ObservableProperty] private string _mensajeEstado = string.Empty;
    [ObservableProperty] private bool _ocupado;

    public bool PuedeElegirCajero => CuadreService.PuedeVerTodos;
    public bool PuedeCerrar => !YaCerrado && TotalFacturas + FacturasAnuladas > 0;

    partial void OnCajeroSeleccionadoChanged(Opcion<long>? value) => _ = CargarAsync();
    partial void OnFechaChanged(DateTime value) => _ = CargarAsync();
    partial void OnYaCerradoChanged(bool value) => OnPropertyChanged(nameof(PuedeCerrar));
    partial void OnTotalFacturasChanged(int value) => OnPropertyChanged(nameof(PuedeCerrar));

    public async Task RefrescarAsync()
    {
        OnPropertyChanged(nameof(PuedeElegirCajero));

        if (PuedeElegirCajero && Cajeros.Count == 0)
        {
            foreach (var (id, nombre) in await _cuadres.ObtenerCajerosAsync())
                Cajeros.Add(new Opcion<long>(id, nombre));
        }

        // Por defecto, el turno del usuario activo
        CajeroSeleccionado ??= Cajeros.FirstOrDefault(c => c.Valor == SesionActual.Id)
            ?? new Opcion<long>(SesionActual.Id, SesionActual.Nombre);

        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        var usuarioId = CajeroSeleccionado?.Valor ?? SesionActual.Id;
        try
        {
            Ocupado = true;
            var cuadre = await _cuadres.CalcularAsync(usuarioId, DateOnly.FromDateTime(Fecha));

            NombreCajero = cuadre.NombreCajero;
            TotalFacturas = cuadre.TotalFacturas;
            TotalVendido = cuadre.TotalVendido;
            TotalEfectivo = cuadre.TotalEfectivo;
            TotalTarjeta = cuadre.TotalTarjeta;
            TotalTransferencia = cuadre.TotalTransferencia;
            TotalMixto = cuadre.TotalMixto;
            FacturasAnuladas = cuadre.FacturasAnuladas;
            MontoAnulado = cuadre.MontoAnulado;
            TiempoActivoTexto = cuadre.TiempoActivoTexto;
            YaCerrado = cuadre.YaCerrado;

            MensajeEstado = cuadre.YaCerrado
                ? "Este cuadre ya fue cerrado: es un registro definitivo y no puede modificarse."
                : cuadre.TotalFacturas == 0 && cuadre.FacturasAnuladas == 0
                    ? "Sin ventas registradas en este día."
                    : string.Empty;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error calculando el cuadre de {Usuario}", usuarioId);
            _dialogos.MostrarError("Cuadre de caja", ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task CerrarAsync()
    {
        var usuarioId = CajeroSeleccionado?.Valor ?? SesionActual.Id;
        var fecha = DateOnly.FromDateTime(Fecha);

        if (!_dialogos.Confirmar("Cerrar cuadre",
                $"¿Cerrar el cuadre de {NombreCajero} del {fecha:dd/MM/yyyy}?\n\n" +
                $"Total vendido: {TotalVendido:N2} en {TotalFacturas} factura(s).\n" +
                "Una vez cerrado NO se puede modificar."))
            return;

        try
        {
            Ocupado = true;
            var cuadre = await _cuadres.CalcularAsync(usuarioId, fecha);
            await _cuadres.CerrarAsync(cuadre);
            _dialogos.Informar("Cuadre cerrado", "El cuadre quedó registrado.");
            await CargarAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error cerrando el cuadre");
            _dialogos.MostrarError("Cerrar cuadre", ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
