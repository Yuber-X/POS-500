using FluentAssertions;
using POS500.Services;

namespace POS500.Services.Tests;

public class ClienteServiceTests
{
    [Theory]
    [InlineData("00112345678", "001-1234567-8")]      // 11 dígitos pegados
    [InlineData("001-1234567-8", "001-1234567-8")]    // ya formateada
    [InlineData(" 001 1234567 8 ", "001-1234567-8")]  // con espacios
    public void NormalizarCedula_OnceDigitos_FormateaGuiones(string entrada, string esperado) =>
        ClienteService.NormalizarCedula(entrada).Should().Be(esperado);

    [Fact]
    public void NormalizarCedula_Pasaporte_SeAceptaTalCual() =>
        ClienteService.NormalizarCedula("PA1234567").Should().Be("PA1234567");

    [Fact]
    public void NormalizarCedula_DemasiadoLarga_Falla()
    {
        var accion = () => ClienteService.NormalizarCedula("ABCDEFGHIJKLMNOPQRSTU");
        accion.Should().Throw<ArgumentException>();
    }
}
