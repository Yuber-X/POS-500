using System.Security.Cryptography;
using System.Text;

namespace POS500.Common;

/// <summary>
/// El código de rescate del desarrollador (pedido de Yuber 2026-10-01).
///
/// Abre la ventana de rescate desde el login —con Ctrl+Alt+R— para dejar el
/// sistema sin usuarios y que vuelva a salir el wizard de cuenta inicial.
///
/// POR QUÉ SOLO EL HASH: el código viaja en el binario como SHA-256, así que
/// no se saca abriendo el .exe con un editor de textos. En claro vive
/// únicamente en "Claude Save\docs\Done\POS500_CodigosYAccesos_*.md". Mismo
/// patrón que la llave de MED-100.
///
/// Es una LISTA a propósito: el día que un código se filtre se agrega el nuevo
/// y se quita el viejo sin romper nada más (ahí también conviene publicar una
/// versión nueva).
/// </summary>
public static class CodigoRescate
{
    private const string Sal = "POS500.Rescate.v1|";

    private static readonly string[] Hashes =
    [
        // Generado el 2026-10-01 con os.urandom. Alfabeto sin 0, 1, I ni O:
        // el código se dicta por teléfono y no se presta a confusiones.
        "422f4d3e808e1470f0bfb2a6c0f6efce6ad024ecc08037ae22860ba7aad1d0c0",
    ];

    /// <summary>
    /// True si el código escrito es válido. Da igual cómo se escriba:
    /// minúsculas, con espacios o sin guiones — se normaliza antes de comparar.
    /// </summary>
    public static bool EsValido(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return false;

        var normalizado = new string([.. codigo.Where(char.IsLetterOrDigit)]).ToUpperInvariant();
        var hash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(Sal + normalizado))).ToLowerInvariant();

        // Comparación en tiempo constante: no le regala al que prueba códigos
        // la información de cuántos caracteres acertó.
        var valido = false;
        foreach (var conocido in Hashes)
            valido |= CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(hash), Encoding.ASCII.GetBytes(conocido));
        return valido;
    }
}
