using FluentAssertions;
using POS500.Common;

namespace POS500.Services.Tests;

/// <summary>
/// El código de rescate (006). No toca base de datos: es puro hash.
///
/// OJO: estas pruebas NO llevan el código en claro. Si alguien lo escribiera
/// acá, el repositorio pasaría a tenerlo y el hash en el binario dejaría de
/// servir para algo. Se prueba lo que se puede probar sin conocerlo: que lo
/// que no es el código no entra, y que la normalización no cambia el veredicto.
/// </summary>
public class CodigoRescateTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1234")]
    [InlineData("ABCDE-FGHIJ-KLMNO")]
    [InlineData("POS500")]
    [InlineData("REINICIAR")]
    public void CodigoIncorrecto_NoEsValido(string codigo)
    {
        CodigoRescate.EsValido(codigo).Should().BeFalse();
    }

    [Fact]
    public void Nulo_NoEsValido()
    {
        CodigoRescate.EsValido(null).Should().BeFalse();
    }

    /// <summary>
    /// La normalización (mayúsculas, sin guiones ni espacios) tiene que dar
    /// SIEMPRE el mismo veredicto, acierte o no: si no, el código dictado por
    /// teléfono entraría o no según cómo lo escriban del otro lado.
    /// </summary>
    [Theory]
    [InlineData("zz9kk-zz9kk-zz9kk", "ZZ9KK ZZ9KK ZZ9KK")]
    [InlineData("abcde", "ABC-DE")]
    public void Normalizacion_NoCambiaElVeredicto(string una, string otra)
    {
        CodigoRescate.EsValido(una).Should().Be(CodigoRescate.EsValido(otra));
    }
}
