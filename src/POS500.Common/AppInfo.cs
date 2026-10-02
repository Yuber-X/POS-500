namespace POS500.Common;

/// <summary>
/// Cómo se llama el producto y en qué versión va.
///
/// <see cref="Version"/> tiene que coincidir en TRES lugares:
///   · este archivo,
///   · `src/POS500.App/POS500.App.csproj` (Version/FileVersion/AssemblyVersion),
///   · `AppVersion` en `installer/POS500.iss` y en `installer/POS500_Update.iss`.
///
/// No es ceremonia: el actualizador lee la versión del .exe que quedó EN DISCO
/// y la compara con la que traía. Si el .csproj no la declara, el ejecutable
/// dice 1.0.0 y el actualizador avisaría que falló una actualización que sí
/// entró. Y el cliente confirma por su lado mirando el pie del login.
/// </summary>
public static class AppInfo
{
    /// <summary>El nombre que ve el cliente.</summary>
    public const string Nombre = "POS-500";

    /// <summary>Versión del producto. Debe coincidir con el .csproj y los .iss.</summary>
    public const string Version = "1.3.0";

    /// <summary>"POS-500 1.3.0" — para encabezados y la ventana Acerca de.</summary>
    public static string NombreYVersion => $"{Nombre} {Version}";

    /// <summary>"Versión 1.3.0" — lo que se lee en el pie del login.</summary>
    public static string VersionParaMostrar => $"Versión {Version}";

    /// <summary>
    /// La señal de "esta aplicación está abierta" que mira el actualizador.
    ///
    /// Inno Setup no lo abre para bloquear nada: mira si existe, y si existe se
    /// niega a instalar y pide cerrar el programa.
    ///
    /// Existe por lo que pasó en FAControl el 2026-09-05: se actualizó con la
    /// aplicación abierta, Windows no pudo reemplazar las DLL en uso y las
    /// difirió al próximo reinicio, pero el asistente igual dijo que había
    /// terminado bien. El cliente siguió con la versión vieja creyendo que
    /// tenía la nueva, y se descubrió días después.
    ///
    /// Va con prefijo Global\ para que se vea entre sesiones de Windows: en un
    /// negocio, el cajero de la mañana y el de la tarde pueden entrar con
    /// cuentas distintas, y una sesión bloqueada con la app abierta es
    /// justamente el caso que hay que detectar.
    ///
    /// ⚠ Si se renombra, hay que renombrarlo TAMBIÉN en los dos .iss. Un
    /// actualizador que busca un mutex que la versión ya instalada no crea no
    /// detecta nada y actualiza con el programa abierto: el fallo de arriba,
    /// otra vez.
    /// </summary>
    public const string MutexInstancia = @"Global\POS500.App.Instancia";
}
