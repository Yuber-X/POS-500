using POS500.Common;
using POS500.Data;
using POS500.Models;
using Serilog;

namespace POS500.Services;

/// <summary>
/// El rescate del desarrollador (pedido de Yuber 2026-10-01, después de que un
/// cliente olvidara la contraseña del Admin y POS-500 no tuviera por dónde
/// entrar).
///
/// Son DOS puertas distintas y conviene no confundirlas:
///
///  1. <b>La cuenta Programador</b> (006) — la de todos los días. Se entra con
///     ella, se va a Usuarios y se le restablece la contraseña al Admin. No se
///     pierde nada y es lo que hay que usar cuando el negocio ya está andando.
///
///  2. <b>Este servicio</b> — volver a cero. Borra los usuarios del negocio
///     para que vuelva a salir el wizard de cuenta inicial. Es para una
///     instalación todavía virgen: recién puesta, mal configurada, o un equipo
///     de prueba que se va a entregar.
///
/// Corre SIN sesión abierta a propósito —existe para cuando nadie puede
/// entrar—, así que no pasa por los servicios que exigen Admin. Lo que cuida la
/// puerta es el código de rescate (<see cref="CodigoRescate"/>).
///
/// Todo queda en el log de Serilog: auditoría en base no hay, porque no hay
/// usuario autenticado a quien atribuirle la operación y porque la tabla de
/// auditoría se borra en el mismo movimiento.
/// </summary>
public class RescateService
{
    private readonly RescateRepository _rescate;

    public RescateService(RescateRepository rescate) => _rescate = rescate;

    /// <summary>Qué hay en la base antes de tocar nada.</summary>
    public Task<DiagnosticoRescate> DiagnosticarAsync(CancellationToken ct = default) =>
        _rescate.DiagnosticarAsync(ct);

    /// <summary>
    /// Deja la instalación sin usuarios del negocio: al volver a abrir, POS-500
    /// pide crear la cuenta inicial. La cuenta Programador sobrevive.
    ///
    /// ⚠️ Se NIEGA si hay facturas o cuadres. No es una precaución de más: las
    /// facturas apuntan al usuario que las emitió con FK RESTRICT, así que el
    /// borrado fallaría igual, y una factura sin emisor no se puede defender
    /// ante la DGII. Con datos adentro el camino es la cuenta Programador.
    /// </summary>
    /// <returns>Cuántos usuarios se borraron.</returns>
    public async Task<int> RestablecerUsuariosAsync(CancellationToken ct = default)
    {
        var diagnostico = await _rescate.DiagnosticarAsync(ct);
        if (!diagnostico.SePuedeRestablecer)
            throw new InvalidOperationException(
                $"Esta instalación ya tiene {diagnostico.Facturas} factura(s) y " +
                $"{diagnostico.Cuadres} cuadre(s) de caja. Los usuarios NO se pueden borrar: " +
                "las facturas los referencian y quedarían sin emisor.\n\n" +
                "Para recuperar el acceso entrá con la cuenta del desarrollador y " +
                "restablecé la contraseña desde Usuarios.");

        var borrados = await _rescate.RestablecerUsuariosAsync(ct);
        Log.Warning("RESCATE: se borraron {Borrados} usuario(s) del negocio, la auditoría y las " +
                    "sesiones. La instalación vuelve al wizard de cuenta inicial.", borrados);
        return borrados;
    }
}
