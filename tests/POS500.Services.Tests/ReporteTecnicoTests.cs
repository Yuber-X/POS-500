using FluentAssertions;
using POS500.Common;
using Xunit;

namespace POS500.Services.Tests;

/// <summary>
/// Pruebas del catálogo de pantallas del "Reportar al Técnico" (listas en
/// cascada). No tocan la base de datos.
/// </summary>
public class ReporteTecnicoTests
{
    [Fact]
    public void Catalogo_tiene_pantallas_y_todas_incluyen_General()
    {
        CatalogoPantallas.NombresPantallas.Should().NotBeEmpty();
        CatalogoPantallas.Pantallas.Should()
            .OnlyContain(p => p.Secciones.Contains(CatalogoPantallas.SeccionGeneral),
                "cada pantalla debe ofrecer 'General' por si el cliente no sabe la sección");
    }

    [Fact]
    public void SeccionesDe_pantalla_conocida_devuelve_sus_secciones()
    {
        var primera = CatalogoPantallas.NombresPantallas[0];
        CatalogoPantallas.SeccionesDe(primera).Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("pantalla-que-no-existe")]
    [InlineData(null)]
    public void SeccionesDe_desconocida_cae_a_General(string? pantalla)
    {
        CatalogoPantallas.SeccionesDe(pantalla).Should()
            .ContainSingle().Which.Should().Be(CatalogoPantallas.SeccionGeneral);
    }
}
