namespace POS500.Common;

/// <summary>
/// Nombres de tablas de la base de datos. Prohibido usar cadenas mágicas
/// para tablas en los repositorios — siempre referenciar estas constantes.
/// </summary>
public static class DbNames
{
    public const string Usuario = "usuario";
    public const string Rol = "rol";
    public const string Permiso = "permiso";
    public const string RolPermiso = "rol_permiso";
    public const string UsuarioPermiso = "usuario_permiso";
    public const string Sesion = "sesion";
    public const string Cliente = "cliente";
    public const string Producto = "producto";
    public const string Factura = "factura";
    public const string Detalle = "detalle";
    public const string CuadreCaja = "cuadre_caja";
    public const string Auditoria = "auditoria";
    public const string ConfiguracionNegocio = "configuracion_negocio";
    public const string ReporteBug = "reporte_bug";
}
