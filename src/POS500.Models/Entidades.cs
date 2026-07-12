namespace POS500.Models;

/// <summary>Empleado del negocio (sistema multiusuario con roles).</summary>
public class Usuario
{
    public long Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string? Apellido { get; set; }
    public int? RolId { get; set; }
    public string? RolNombre { get; set; }
    public bool Activo { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }

    public string NombreCompleto => $"{Nombre} {Apellido}".Trim();
}

/// <summary>Rol del catálogo (Admin / Supervisor / Cajero / Vendedor).</summary>
public class Rol
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
}

/// <summary>Permiso del catálogo (código estable usado por la UI y los services).</summary>
public class Permiso
{
    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
}

/// <summary>Registro de login/logout en la tabla sesion (alimenta el cuadre).</summary>
public class Sesion
{
    public long Id { get; set; }
    public long UsuarioId { get; set; }
    public DateTime LoginAtUtc { get; set; }
    public DateTime? LogoutAtUtc { get; set; }
    public string? IpLocal { get; set; }
}

/// <summary>Cliente del negocio. Cedula OPCIONAL (retail). Soft delete.</summary>
public class Cliente
{
    public long Id { get; set; }
    public string? Cedula { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Direccion { get; set; }
    public string? Notas { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}

/// <summary>Datos editables de un cliente (formulario nuevo/editar).</summary>
public record ClienteDatos(string? Cedula, string Nombre, string? Telefono, string? Direccion, string? Notas);

/// <summary>Producto del inventario. Codigo (barras) opcional. Soft delete.</summary>
public class Producto
{
    public long Id { get; set; }
    public string? Codigo { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public decimal Precio { get; set; }
    public int Cantidad { get; set; }
    public string? Descripcion { get; set; }
    public DateOnly? FechaCaducidad { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}

/// <summary>Datos editables de un producto (formulario nuevo/editar).</summary>
public record ProductoDatos(string? Codigo, string Nombre, decimal Precio, int Cantidad,
    string? Descripcion, DateOnly? FechaCaducidad);

/// <summary>Totales del módulo Almacén (calculados en SQL, no en UI).</summary>
public record AlmacenTotales(int TotalProductos, long TotalUnidades, decimal ValorInventario);

/// <summary>Filtros del visor de Historial (auditoría).</summary>
public record FiltroAuditoria(
    DateOnly? Desde,
    DateOnly? Hasta,
    string? Entidad,
    AccionAuditoria? Accion,
    int Limite = 300);

/// <summary>Entrada del log de auditoría (inmutable, nunca se borra).</summary>
public class Auditoria
{
    public long Id { get; set; }
    public long UsuarioId { get; set; }
    public string Entidad { get; set; } = string.Empty;
    public long? EntidadId { get; set; }
    public AccionAuditoria Accion { get; set; }
    public string? Descripcion { get; set; }
    public string? IpLocal { get; set; }
    public DateTime TimestampUtc { get; set; }
}
