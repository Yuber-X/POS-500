using System.Printing;

namespace POS500.Common;

/// <summary>
/// Qué le pasa a una impresora, en palabras que el cajero entienda.
/// </summary>
/// <param name="Nombre">Como la llama Windows.</param>
/// <param name="Existe">False si no está instalada en esta computadora.</param>
/// <param name="EsPredeterminadaDeWindows">Para poder decirlo en la pantalla.</param>
/// <param name="TrabajosEnCola">Tickets esperando. Con la impresora en error se acumulan.</param>
/// <param name="Problema">null si está lista; si no, qué le pasa.</param>
public record EstadoImpresora(
    string Nombre,
    bool Existe,
    bool EsPredeterminadaDeWindows,
    int TrabajosEnCola,
    string? Problema)
{
    public bool HayProblema => !Existe || Problema is not null;

    /// <summary>Una línea lista para mostrar en Configuración.</summary>
    public string Descripcion
    {
        get
        {
            if (!Existe)
                return $"«{Nombre}» no está instalada en esta computadora.";

            var cola = TrabajosEnCola switch
            {
                0 => "sin trabajos pendientes",
                1 => "1 trabajo pendiente",
                _ => $"{TrabajosEnCola} trabajos pendientes"
            };
            return Problema is null
                ? $"Lista · {cola}."
                : $"PROBLEMA: {Problema} · {cola}.";
        }
    }
}

/// <summary>
/// Consultas sobre las impresoras instaladas.
///
/// POR QUÉ EXISTE (2026-10-01): el cliente reportó que "no reconoce la
/// impresora". Lo que pasaba era doble: la aplicación no tenía dónde elegir
/// impresora —el ajuste existía pero ninguna pantalla lo escribía, así que
/// siempre iba a la predeterminada de Windows— y, cuando la impresora estaba
/// en error, los tickets se apilaban en la cola sin que nadie avisara nada. El
/// cajero veía que no salía el papel y no tenía forma de saber por qué.
///
/// Todo lo de acá es de SOLO LECTURA sobre el spooler y nunca lanza: si Windows
/// no contesta, se devuelve "no se pudo consultar" y la venta sigue su curso.
/// </summary>
public static class Impresoras
{
    /// <summary>Lo que se guarda en ajustes.json para decir "la que diga Windows".</summary>
    public const string PredeterminadaDeWindows = "(la predeterminada de Windows)";

    /// <summary>Las impresoras instaladas, empezando por la opción "la de Windows".</summary>
    public static List<string> Listar()
    {
        var nombres = new List<string> { PredeterminadaDeWindows };
        try
        {
            using var servidor = new LocalPrintServer();
            foreach (var cola in servidor.GetPrintQueues())
            {
                using (cola)
                    nombres.Add(cola.FullName);
            }
        }
        catch (Exception)
        {
            // Sin spooler o sin permisos: queda al menos la opción por defecto.
        }
        nombres.Sort(StringComparer.CurrentCultureIgnoreCase);
        return nombres;
    }

    /// <summary>El nombre de la predeterminada de Windows, o null si no hay.</summary>
    public static string? NombrePredeterminada()
    {
        try
        {
            using var servidor = new LocalPrintServer();
            using var cola = servidor.DefaultPrintQueue;
            return cola.FullName;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Estado de la impresora configurada. Un <paramref name="nombre"/> vacío o
    /// igual a <see cref="PredeterminadaDeWindows"/> consulta la de Windows.
    /// </summary>
    public static EstadoImpresora Consultar(string? nombre)
    {
        var pedida = string.IsNullOrWhiteSpace(nombre) || nombre == PredeterminadaDeWindows
            ? null
            : nombre;

        try
        {
            using var servidor = new LocalPrintServer();
            // Una sola instancia de la cola predeterminada: cada lectura de la
            // propiedad crea un objeto nuevo que habría que liberar aparte.
            using var predeterminada = servidor.DefaultPrintQueue;
            using var cola = pedida is null ? null : servidor.GetPrintQueue(pedida);
            var elegida = cola ?? predeterminada;

            // Sin esto se leen los valores del momento en que se abrió la cola,
            // que con una impresora de red suelen estar viejos.
            elegida.Refresh();

            return new EstadoImpresora(
                elegida.FullName,
                Existe: true,
                EsPredeterminadaDeWindows: elegida.FullName == predeterminada.FullName,
                TrabajosEnCola: elegida.NumberOfJobs,
                Problema: Diagnosticar(elegida));
        }
        catch (PrintQueueException)
        {
            // La impresora guardada en ajustes.json ya no está: la desinstalaron,
            // le cambiaron el nombre, o era de red y el equipo no la ve.
            return new EstadoImpresora(pedida ?? PredeterminadaDeWindows,
                Existe: false, EsPredeterminadaDeWindows: false,
                TrabajosEnCola: 0, Problema: "no está instalada en esta computadora");
        }
        catch (Exception ex)
        {
            return new EstadoImpresora(pedida ?? PredeterminadaDeWindows,
                Existe: false, EsPredeterminadaDeWindows: false,
                TrabajosEnCola: 0, Problema: $"no se pudo consultar ({ex.Message})");
        }
    }

    /// <summary>
    /// Traduce las banderas del spooler. El orden importa: se informa lo que el
    /// cajero puede resolver (papel, tapa) antes que lo genérico ("en error").
    /// </summary>
    private static string? Diagnosticar(PrintQueue cola)
    {
        if (cola.IsOutOfPaper) return "sin papel";
        if (cola.IsPaperJammed) return "papel atascado";
        if (cola.IsDoorOpened) return "tapa abierta";
        if (cola.IsManualFeedRequired) return "esperando que le pongan papel a mano";
        if (cola.IsOffline) return "sin conexión (apagada o fuera de la red)";
        if (cola.IsNotAvailable) return "no disponible";
        if (cola.IsPaused) return "en pausa";
        if (cola.IsOutOfMemory) return "sin memoria";
        if (cola.IsServerUnknown) return "no se encuentra el equipo que la comparte";
        if (cola.IsInError) return "en error";
        return null;
    }
}
