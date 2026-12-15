using FluentAssertions;
using POS500.Models;
using POS500.Services.IA;

namespace POS500.Services.Tests;

/// <summary>
/// Capa "Aumentar inteligencia": catálogo de modelos y prompt de sistema.
/// Las partes de red (API) no se prueban aquí — requieren una key real, que
/// coloca Yuber por AnyDesk.
/// </summary>
public class AsistenteIATests
{
    [Fact]
    public void ModeloPorDefecto_EsSonnet()
    {
        CatalogoModelos.IdPorDefecto.Should().Be("claude-sonnet-5-5");
        CatalogoModelos.Resolver(null).Id.Should().Be("claude-sonnet-5-5");
        CatalogoModelos.Resolver("").Id.Should().Be("claude-sonnet-5-5");
    }

    [Fact]
    public void Resolver_ModeloDesconocido_CaeEnElPorDefecto()
    {
        CatalogoModelos.Resolver("modelo-que-no-existe").Id.Should().Be("claude-sonnet-5-5");
    }

    [Fact]
    public void Resolver_DevuelveElModeloPedidoSiExiste()
    {
        CatalogoModelos.Resolver("claude-opus-5-5").Nombre.Should().Be("Opus 5.5");
        CatalogoModelos.Resolver("claude-haiku-5-5").Nombre.Should().Be("Haiku 5.5");
    }

    [Fact]
    public void Catalogo_TieneLosTresModelosConDescripcion()
    {
        CatalogoModelos.Todos.Should().HaveCount(3);
        CatalogoModelos.Todos.Should().OnlyContain(m =>
            !string.IsNullOrWhiteSpace(m.Nombre) && !string.IsNullOrWhiteSpace(m.Descripcion));
    }

    [Fact]
    public void PromptSistema_IncluyeNegocioYReglasDeSeguridad()
    {
        var negocio = new ConfiguracionNegocio { NombreNegocio = "Colmado La Esquina" };

        var prompt = PromptSistema.Construir(negocio);

        prompt.Should().Contain("Colmado La Esquina");
        prompt.Should().Contain("ACCESO_DENEGADO");          // respeta negación por permisos
        prompt.Should().Contain("NUNCA inventes");           // no alucinar cifras
        prompt.Should().Contain("confirma");                 // no ejecuta operaciones solo
    }

    [Fact]
    public void PromptSistema_IncluyeObservacionDeMetadatos()
    {
        var negocio = new ConfiguracionNegocio { NombreNegocio = "Colmado La Esquina" };

        var prompt = PromptSistema.Construir(negocio);

        prompt.Should().Contain("OBSERVACIÓN");   // sección de metadatos para mejoras
        prompt.Should().Contain("bug");           // observar fallos
        // No se filtran datos personales ni cifras de clientes en esas notas
        prompt.Should().Contain("NUNCA pongas datos personales");
    }
}
