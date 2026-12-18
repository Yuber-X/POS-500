namespace POS500.Common;

/// <summary>Una pantalla del software con sus secciones, para el reporte al técnico.</summary>
public sealed record PantallaReporte(string Nombre, IReadOnlyList<string> Secciones);

/// <summary>
/// Catálogo curado de las pantallas del POS-500 y sus secciones. Alimenta los
/// dos desplegables del formulario "Reportar al Técnico" (menú → sección).
///
/// Es una lista a mano a propósito: así el cliente elige nombres que entiende
/// y el técnico recibe la ubicación exacta. Cada pantalla incluye "General"
/// para cuando el reporte no cae en una sección concreta. Mantener al día si
/// se agregan pantallas o secciones.
/// </summary>
public static class CatalogoPantallas
{
    /// <summary>Opción comodín presente en toda pantalla.</summary>
    public const string SeccionGeneral = "General / No estoy seguro";

    public static readonly IReadOnlyList<PantallaReporte> Pantallas =
    [
        new("Panel", [SeccionGeneral, "Resumen del día", "Gráficas", "Accesos rápidos"]),
        new("Vender", [SeccionGeneral, "Buscar producto", "Carrito", "Descuentos", "Cliente de la venta",
                       "Cobro / Pago", "Impresión del recibo", "Comprobante fiscal (NCF)"]),
        new("Clientes", [SeccionGeneral, "Lista de clientes", "Nuevo / Editar cliente", "Buscar cliente"]),
        new("Productos", [SeccionGeneral, "Lista de productos", "Nuevo / Editar producto",
                          "Precio de venta", "Precio de costo", "Código de barras", "ITBIS / Impuesto"]),
        new("Almacén", [SeccionGeneral, "Existencias", "Entrada de mercancía", "Ajuste de inventario"]),
        new("Caducidad", [SeccionGeneral, "Productos por vencer", "Avisos por correo"]),
        new("Buscar comprobante", [SeccionGeneral, "Búsqueda", "Reimpresión", "Anulación"]),
        new("Cuadre de caja", [SeccionGeneral, "Apertura", "Conteo de efectivo", "Cierre / Z", "Productos vendidos del día"]),
        new("Reportes", [SeccionGeneral, "Ventas", "Productos más vendidos", "Comisiones", "Exportar"]),
        new("Usuarios", [SeccionGeneral, "Lista de usuarios", "Nuevo / Editar usuario", "Roles", "Permisos"]),
        new("Configuración", [SeccionGeneral, "Datos del negocio", "Impresora", "Correo (Gmail)",
                              "Respaldo / Restaurar", "Inteligencia (Chispa / Claude)", "Comisión", "Reportar al Técnico"]),
        new("Asistente (Chispa)", [SeccionGeneral, "Respuestas", "Botones del menú", "Inteligencia aumentada", "Personaje"]),
        new("Inicio de sesión", [SeccionGeneral, "Usuario / Contraseña", "Rescate"]),
        new("Otra pantalla", [SeccionGeneral])
    ];

    /// <summary>Nombres de pantalla para el primer desplegable.</summary>
    public static IReadOnlyList<string> NombresPantallas =>
        Pantallas.Select(p => p.Nombre).ToList();

    /// <summary>Secciones de una pantalla (o solo "General" si no se reconoce).</summary>
    public static IReadOnlyList<string> SeccionesDe(string? pantalla)
    {
        var p = Pantallas.FirstOrDefault(x => x.Nombre == pantalla);
        return p?.Secciones ?? [SeccionGeneral];
    }
}
