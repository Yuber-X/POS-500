namespace POS500.Models;

/// <summary>Acción registrada en auditoría. Coincide con ENUM auditoria.accion.</summary>
public enum AccionAuditoria
{
    Crear,
    Modificar,
    Eliminar,
    Consultar,
    Login,
    Logout,
    Anular
}

/// <summary>Método de pago de una factura. Coincide con ENUM factura.metodo_pago.</summary>
public enum MetodoPagoFactura
{
    Efectivo,
    Tarjeta,
    Transferencia,
    Mixto
}

/// <summary>Estado de una factura: nunca se elimina, solo se anula.</summary>
public enum EstadoFactura
{
    Emitida,
    Anulada
}

/// <summary>
/// Semáforo de caducidad calculado en tiempo real (no se persiste).
/// Umbrales por definir con el cliente en Fase 2 (defaults del POS-400).
/// </summary>
public enum SemaforoCaducidad
{
    Verde,      // lejos de caducar
    Amarillo,   // se acerca
    Naranja,    // muy cerca
    Rojo        // caducado o al límite
}
