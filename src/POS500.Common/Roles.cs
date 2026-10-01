namespace POS500.Common;

/// <summary>
/// Nombres de los roles, tal como están en la tabla <c>rol</c>. Mismo criterio
/// que <see cref="DbNames"/>: prohibido comparar contra cadenas sueltas.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Supervisor = "Supervisor";
    public const string Cajero = "Cajero";
    public const string Vendedor = "Vendedor";

    /// <summary>
    /// Rol de rescate del desarrollador (006, 2026-10-01). Tiene todos los
    /// permisos y está blindado: ningún Admin lo ve ni lo toca. La cuenta que
    /// lo usa se siembra con el esquema.
    /// </summary>
    public const string Programador = "Programador";
}
