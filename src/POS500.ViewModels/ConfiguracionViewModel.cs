using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS500.Common;
using POS500.Models;
using POS500.Services;
using Serilog;

namespace POS500.ViewModels;

/// <summary>
/// Configuración — EXCLUSIVA del rol Admin (regla Yuber 2026-07-11: no aparece
/// en el sidebar de los demás roles).
///
/// Secciones implementadas (pedidos de Yuber 2026-07-12):
///  · Datos del negocio  → nombre y RNC editables; se reflejan en el ticket.
///  · Cálculos e impuestos → ITBIS activable/desactivable + tasa.
///  · Ventas y facturación → mostrar/ocultar el cliente en Vender.
///  · Impresión y ticket → vista previa al cobrar (OFF por defecto = imprime directo).
/// Las demás secciones de la spec §8 (respaldo, Excel, apariencia, contraseña)
/// llegan en la Fase 6.
///
/// Dos capas de persistencia: negocio → BD (configuracion_negocio);
/// preferencias del equipo → ajustes.json (AjustesLocales).
/// </summary>
public partial class ConfiguracionViewModel : ObservableObject, IPaginaAsincrona
{
    private static readonly CultureInfo CulturaDo = CultureInfo.GetCultureInfo("es-DO");
    private readonly ConfiguracionNegocioService _config;
    private readonly AjustesLocales _ajustes;
    private readonly IDialogService _dialogos;

    public ConfiguracionViewModel(ConfiguracionNegocioService config,
        AjustesLocales ajustes, IDialogService dialogos)
    {
        _config = config;
        _ajustes = ajustes;
        _dialogos = dialogos;

        Redondeos =
        [
            new Opcion<ModoRedondeo>(ModoRedondeo.Centavo, "Al centavo más cercano"),
            new Opcion<ModoRedondeo>(ModoRedondeo.Peso, "Al peso más cercano"),
            new Opcion<ModoRedondeo>(ModoRedondeo.Arriba, "Siempre hacia arriba")
        ];
        _redondeoSeleccionado = Redondeos[0];
    }

    public IReadOnlyList<Opcion<ModoRedondeo>> Redondeos { get; }

    // --- Datos del negocio (BD) ---
    [ObservableProperty] private string _nombreNegocio = string.Empty;
    [ObservableProperty] private string _rnc = string.Empty;          // opcional
    [ObservableProperty] private string _direccion = string.Empty;
    [ObservableProperty] private string _telefono = string.Empty;

    // --- Cálculos e impuestos (BD) ---
    [ObservableProperty] private bool _itbisActivo = true;
    [ObservableProperty] private string _itbisTasaTexto = "18";
    [ObservableProperty] private Opcion<ModoRedondeo> _redondeoSeleccionado;

    // --- Ventas y facturación (BD) ---
    [ObservableProperty] private bool _mostrarClienteEnVenta = true;

    // --- Impresión y ticket (ajustes.json, por terminal) ---
    [ObservableProperty] private bool _mostrarVistaPreviaTicket;
    [ObservableProperty] private string _copiasTicketTexto = "1";
    [ObservableProperty] private string _ticketPie = string.Empty;

    [ObservableProperty] private string _mensajeError = string.Empty;
    [ObservableProperty] private string _mensajeExito = string.Empty;
    [ObservableProperty] private bool _ocupado;

    public Task RefrescarAsync()
    {
        var cfg = _config.Actual;
        NombreNegocio = cfg.NombreNegocio;
        Rnc = cfg.Rnc ?? string.Empty;
        Direccion = cfg.Direccion ?? string.Empty;
        Telefono = cfg.Telefono ?? string.Empty;
        ItbisActivo = cfg.ItbisActivo;
        ItbisTasaTexto = cfg.ItbisTasa.ToString("0.##", CulturaDo);
        RedondeoSeleccionado = Redondeos.First(r => r.Valor == cfg.Redondeo);
        MostrarClienteEnVenta = cfg.MostrarClienteEnVenta;

        MostrarVistaPreviaTicket = _ajustes.MostrarVistaPreviaTicket;
        CopiasTicketTexto = _ajustes.CopiasTicket.ToString(CulturaDo);
        TicketPie = _ajustes.TicketPie ?? string.Empty;

        MensajeError = MensajeExito = string.Empty;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        MensajeError = MensajeExito = string.Empty;

        if (!decimal.TryParse(ItbisTasaTexto, NumberStyles.Number, CulturaDo, out var tasa))
        {
            MensajeError = "La tasa de ITBIS no es un número válido (ej: 18).";
            return;
        }
        if (!int.TryParse(CopiasTicketTexto, NumberStyles.Integer, CulturaDo, out var copias) ||
            copias is < 1 or > 3)
        {
            MensajeError = "Las copias del ticket deben ser 1, 2 o 3.";
            return;
        }

        // Se parte de la configuración vigente para NO tocar lo que esta
        // pantalla todavía no edita (numeración, moneda, logo…)
        var actual = _config.Actual;
        var nueva = new ConfiguracionNegocio
        {
            NombreNegocio = NombreNegocio.Trim(),
            Rnc = string.IsNullOrWhiteSpace(Rnc) ? null : Rnc.Trim(),
            Direccion = string.IsNullOrWhiteSpace(Direccion) ? null : Direccion.Trim(),
            Telefono = string.IsNullOrWhiteSpace(Telefono) ? null : Telefono.Trim(),
            Email = actual.Email,
            LogoRuta = actual.LogoRuta,
            ItbisActivo = ItbisActivo,
            ItbisTasa = tasa,
            Redondeo = RedondeoSeleccionado.Valor,
            MonedaSimbolo = actual.MonedaSimbolo,
            FormatoMiles = actual.FormatoMiles,
            FacturaPrefijo = actual.FacturaPrefijo,
            FacturaSiguiente = actual.FacturaSiguiente,   // lo mueve solo la venta
            FacturaFormato = actual.FacturaFormato,
            MostrarClienteEnVenta = MostrarClienteEnVenta
        };

        try
        {
            Ocupado = true;
            await _config.GuardarAsync(nueva);

            _ajustes.MostrarVistaPreviaTicket = MostrarVistaPreviaTicket;
            _ajustes.CopiasTicket = copias;
            _ajustes.TicketPie = string.IsNullOrWhiteSpace(TicketPie) ? null : TicketPie.Trim();
            _ajustes.Guardar();

            MensajeExito = "Configuración guardada. Los cambios ya se aplican en Vender y en el ticket.";
        }
        catch (ArgumentException ex)
        {
            MensajeError = ex.Message;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error guardando la configuración");
            _dialogos.MostrarError("Configuración", $"No se pudo guardar.\n\n{ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task DescartarAsync() => await RefrescarAsync();
}
