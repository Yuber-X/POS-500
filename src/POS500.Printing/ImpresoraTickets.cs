using System.Printing;
using System.Windows;
using System.Windows.Controls;
using POS500.Common;

namespace POS500.Printing;

/// <summary>La impresora configurada ya no está instalada en este equipo.</summary>
public class ImpresoraNoDisponibleException : Exception
{
    public ImpresoraNoDisponibleException(string nombre, Exception? interna = null)
        : base($"La impresora configurada «{nombre}» no está instalada en esta computadora.", interna)
        => Nombre = nombre;

    public string Nombre { get; }
}

/// <summary>
/// Qué pasó al mandar el ticket.
/// </summary>
/// <param name="Enviado">False solo si el usuario canceló el diálogo.</param>
/// <param name="Advertencia">
/// null si todo bien. Si no, qué avisarle al cajero: el ticket salió del POS
/// —está en la cola de Windows— pero la impresora no lo va a sacar hasta que
/// alguien la atienda.
/// </param>
public record ResultadoImpresion(bool Enviado, string? Advertencia);

/// <summary>
/// Envío del ticket a la impresora (PrintVisual, patrón PrestControl).
/// La impresión NUNCA bloquea la venta (spec §9.6): quien llama ya persistió
/// la factura y maneja el reintento si esto falla.
///
/// QUÉ SE PUEDE Y QUÉ NO (aprendido el 2026-10-01): mandar a imprimir casi
/// nunca falla, porque el que recibe el trabajo es el spooler de Windows, no la
/// impresora. Con la impresora apagada, en error o fuera de la red, el ticket
/// se encola igual y `PrintVisual` devuelve como si todo hubiera salido bien.
/// Por eso acá se consulta el estado DESPUÉS de mandar: es la única forma de
/// que el cajero se entere de que el papel no va a salir.
/// </summary>
public static class ImpresoraTickets
{
    /// <summary>Abre el diálogo de impresión del sistema. True si se envió a imprimir.</summary>
    public static bool Imprimir(FrameworkElement visual, string descripcion, int copias = 1)
    {
        var dialogo = new PrintDialog();
        if (dialogo.ShowDialog() != true)
            return false;

        for (var i = 0; i < Math.Max(1, copias); i++)
            dialogo.PrintVisual(visual, descripcion);
        return true;
    }

    /// <summary>
    /// Imprime SIN preguntar (flujo por defecto al cobrar, pedido Yuber
    /// 2026-07-12): usa la impresora configurada o la predeterminada.
    /// </summary>
    /// <exception cref="ImpresoraNoDisponibleException">
    /// La impresora guardada en ajustes.json ya no existe. Quien llama decide:
    /// hoy, mostrar la vista previa para que el cajero elija otra.
    /// </exception>
    public static ResultadoImpresion ImprimirDirecto(FrameworkElement visual, string descripcion,
        int copias = 1, string? nombreImpresora = null)
    {
        var dialogo = new PrintDialog();
        LocalPrintServer? servidor = null;
        PrintQueue? cola = null;

        try
        {
            if (!string.IsNullOrWhiteSpace(nombreImpresora) &&
                nombreImpresora != Impresoras.PredeterminadaDeWindows)
            {
                try
                {
                    servidor = new LocalPrintServer();
                    cola = servidor.GetPrintQueue(nombreImpresora);
                    dialogo.PrintQueue = cola;
                }
                catch (PrintQueueException ex)
                {
                    throw new ImpresoraNoDisponibleException(nombreImpresora, ex);
                }
            }

            for (var i = 0; i < Math.Max(1, copias); i++)
                dialogo.PrintVisual(visual, descripcion);
        }
        finally
        {
            cola?.Dispose();
            servidor?.Dispose();
        }

        // El trabajo ya está en la cola. Si la impresora está en error, no va a
        // salir nunca y hay que decirlo ahora, no cuando el cliente reclame.
        var estado = Impresoras.Consultar(nombreImpresora);
        return new ResultadoImpresion(true, Advertencia(estado));
    }

    /// <summary>
    /// El aviso para el cajero, o null si no hay nada que avisar.
    ///
    /// Los trabajos acumulados cuentan como problema aunque el spooler no
    /// reporte ninguna bandera: cuatro tickets esperando significa que ninguno
    /// salió, que es exactamente lo que vio el cliente el 2026-10-01.
    /// </summary>
    public static string? Advertencia(EstadoImpresora estado)
    {
        if (!estado.Existe)
            return $"La impresora «{estado.Nombre}» no está instalada en esta computadora.";

        if (estado.Problema is { } problema)
            return $"El ticket se envió, pero la impresora «{estado.Nombre}» está {problema}.\n\n" +
                   $"Trabajos esperando en la cola: {estado.TrabajosEnCola}.\n\n" +
                   "El papel va a salir en cuanto se resuelva. La factura YA quedó registrada.";

        if (estado.TrabajosEnCola >= 3)
            return $"La impresora «{estado.Nombre}» tiene {estado.TrabajosEnCola} trabajos esperando " +
                   "y no está imprimiendo.\n\nConviene revisarla: la factura ya quedó registrada.";

        return null;
    }
}
