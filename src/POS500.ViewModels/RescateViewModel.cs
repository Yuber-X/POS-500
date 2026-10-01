using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS500.Common;
using POS500.Services;

namespace POS500.ViewModels;

/// <summary>
/// La ventana de rescate (006, pedido de Yuber 2026-10-01). Se abre desde el
/// login con Ctrl+Alt+R y no tiene ningún botón visible que la delate: el
/// cliente no tiene por qué encontrarla de casualidad.
///
/// Dos pasos, a propósito:
///  1. escribir el código de rescate — hasta ahí no se consulta ni se toca nada;
///  2. con el código válido se muestra qué hay en la base y, solo si está
///     virgen, se habilita el botón de volver a cero escribiendo REINICIAR.
/// </summary>
public partial class RescateViewModel : ObservableObject
{
    /// <summary>Lo que hay que escribir para habilitar el borrado.</summary>
    public const string PalabraDeConfirmacion = "REINICIAR";

    private readonly RescateService _rescate;
    private readonly IDialogService _dialogos;

    /// <summary>Terminó el reinicio: el login tiene que volver al wizard.</summary>
    public event Action? ReinicioHecho;

    public RescateViewModel(RescateService rescate, IDialogService dialogos)
    {
        _rescate = rescate;
        _dialogos = dialogos;
    }

    [ObservableProperty] private string _codigo = string.Empty;
    [ObservableProperty] private string _mensaje = string.Empty;
    [ObservableProperty] private bool _esError;
    [ObservableProperty] private bool _ocupado;

    /// <summary>True cuando el código ya se validó: recién ahí se muestra el panel.</summary>
    [ObservableProperty] private bool _codigoAceptado;

    [ObservableProperty] private string _resumenBase = string.Empty;
    [ObservableProperty] private bool _sePuedeRestablecer;
    [ObservableProperty] private string _confirmacionEscrita = string.Empty;

    /// <summary>True cuando se escribió la palabra exacta.</summary>
    public bool ConfirmacionCorrecta =>
        ConfirmacionEscrita.Trim().Equals(PalabraDeConfirmacion, StringComparison.OrdinalIgnoreCase);

    partial void OnConfirmacionEscritaChanged(string value) =>
        OnPropertyChanged(nameof(ConfirmacionCorrecta));

    [RelayCommand]
    private async Task ValidarAsync()
    {
        if (!CodigoRescate.EsValido(Codigo))
        {
            EsError = true;
            Mensaje = "Código incorrecto.";
            return;
        }

        Ocupado = true;
        try
        {
            var d = await _rescate.DiagnosticarAsync();
            CodigoAceptado = true;
            SePuedeRestablecer = d.SePuedeRestablecer;
            ResumenBase =
                $"Usuarios del negocio: {d.UsuariosDelNegocio}   ·   " +
                $"Facturas: {d.Facturas}   ·   Cuadres: {d.Cuadres}";

            EsError = !d.SePuedeRestablecer;
            Mensaje = d.SePuedeRestablecer
                ? "La instalación está virgen: se puede volver a cero. Al terminar, POS-500 " +
                  "va a pedir crear la cuenta inicial de nuevo."
                : "Esta instalación YA tiene movimiento. No se pueden borrar los usuarios: las " +
                  "facturas quedarían sin emisor. Entrá con la cuenta del desarrollador y " +
                  "restablecé la contraseña desde Usuarios.";
        }
        catch (Exception ex)
        {
            EsError = true;
            Mensaje = "No se pudo leer la base de datos.";
            Serilog.Log.Error(ex, "Rescate: fallo al diagnosticar la base");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task RestablecerAsync()
    {
        if (!ConfirmacionCorrecta)
        {
            EsError = true;
            Mensaje = $"Escribí {PalabraDeConfirmacion} en mayúsculas para habilitar la operación.";
            return;
        }

        // Dos confirmaciones: la primera dice qué se pierde, la segunda está
        // para que no sea un clic apurado.
        if (!_dialogos.Confirmar("Volver a cero",
            "Se van a borrar TODOS los usuarios del negocio, sus permisos, las sesiones y el " +
            "historial de auditoría.\n\nLos productos y clientes NO se tocan.\n\n¿Seguir?"))
            return;

        if (!_dialogos.Confirmar("Confirmación final",
            "Última oportunidad. Después de esto, al abrir POS-500 va a pedir crear la cuenta " +
            "inicial.\n\n¿Volver a cero ahora?"))
            return;

        Ocupado = true;
        try
        {
            var borrados = await _rescate.RestablecerUsuariosAsync();
            _dialogos.Informar("Listo",
                $"Se borraron {borrados} usuario(s). POS-500 se va a cerrar: al volver a abrirlo " +
                "te va a pedir crear la cuenta inicial.");
            ReinicioHecho?.Invoke();
        }
        catch (InvalidOperationException ex)
        {
            EsError = true;
            Mensaje = ex.Message;
        }
        catch (Exception ex)
        {
            EsError = true;
            Mensaje = "No se pudo reiniciar. No se borró nada.";
            Serilog.Log.Error(ex, "Rescate: fallo al restablecer los usuarios");
        }
        finally
        {
            Ocupado = false;
        }
    }
}
