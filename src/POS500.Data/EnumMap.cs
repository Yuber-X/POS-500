using POS500.Models;

namespace POS500.Data;

/// <summary>Mapeo C# ↔ ENUMs de MySQL (nunca cadenas mágicas sueltas).</summary>
internal static class EnumMap
{
    public static string ADb(MetodoPagoFactura metodo) => metodo switch
    {
        MetodoPagoFactura.Efectivo => "efectivo",
        MetodoPagoFactura.Tarjeta => "tarjeta",
        MetodoPagoFactura.Transferencia => "transferencia",
        MetodoPagoFactura.Mixto => "mixto",
        _ => throw new ArgumentOutOfRangeException(nameof(metodo))
    };

    public static MetodoPagoFactura MetodoPagoDeDb(string valor) => valor switch
    {
        "efectivo" => MetodoPagoFactura.Efectivo,
        "tarjeta" => MetodoPagoFactura.Tarjeta,
        "transferencia" => MetodoPagoFactura.Transferencia,
        "mixto" => MetodoPagoFactura.Mixto,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), valor, "metodo_pago desconocido")
    };

    public static string ADb(EstadoFactura estado) => estado switch
    {
        EstadoFactura.Emitida => "emitida",
        EstadoFactura.Anulada => "anulada",
        _ => throw new ArgumentOutOfRangeException(nameof(estado))
    };

    public static EstadoFactura EstadoFacturaDeDb(string valor) => valor switch
    {
        "emitida" => EstadoFactura.Emitida,
        "anulada" => EstadoFactura.Anulada,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), valor, "estado desconocido")
    };
}
