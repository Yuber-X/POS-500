using FluentAssertions;
using POS500.Services.Asistente;

namespace POS500.Services.Tests;

/// <summary>
/// Asistente OFFLINE del POS-500 (guión embebido + motor de coincidencia).
/// Es el respaldo de "Chispa" sin internet; no toca la red ni la BD.
/// </summary>
public class AsistenteGuionTests
{
    // Guión de prueba pequeño y controlado (no depende del contenido real).
    private static AsistenteService ConGuionDePrueba() => new(new GuionAsistente
    {
        Temas =
        [
            new TemaAsistente
            {
                Id = "hacer-factura",
                Titulo = "Hacer una factura",
                Claves = ["factura", "vender", "venta", "cobrar"],
                Respuesta = "Así se vende.",
                Pasos = [new PasoGuia(1, "Entra a Vender"), new PasoGuia(2, "Cobra", "con efectivo o tarjeta")],
                Destacado = true
            },
            new TemaAsistente
            {
                Id = "cuadre-caja",
                Titulo = "Cerrar la caja",
                Claves = ["cuadre", "caja", "cerrar", "efectivo"],
                Respuesta = "Así se cierra la caja.",
                Destacado = true
            },
            new TemaAsistente
            {
                Id = "stock-bajo",
                Titulo = "Stock bajo",
                Claves = ["stock", "existencia", "acabando"],
                Respuesta = "Lo que se está acabando.",
                Destacado = false
            }
        ]
    });

    [Fact]
    public void Buscar_EncuentraElTemaPorPalabraClave()
    {
        var svc = ConGuionDePrueba();

        var r = svc.Buscar("como hago una factura");

        r.Should().NotBeEmpty();
        r[0].Id.Should().Be("hacer-factura");
    }

    [Fact]
    public void Buscar_IgnoraAcentosYMayusculas()
    {
        var svc = ConGuionDePrueba();

        svc.Buscar("CERRAR la CÁJA")[0].Id.Should().Be("cuadre-caja");
    }

    [Fact]
    public void Buscar_SinCoincidencia_DevuelveVacio()
    {
        var svc = ConGuionDePrueba();

        svc.Buscar("zzz qwerty nada de nada").Should().BeEmpty();
    }

    [Fact]
    public void Sugerencias_SonLosDestacados()
    {
        var svc = ConGuionDePrueba();

        var s = svc.Sugerencias();

        s.Should().OnlyContain(t => t.Destacado);
        s.Should().HaveCount(2);
    }

    [Fact]
    public void GuionEmbebido_CargaYTieneTemas()
    {
        // ctor por defecto = lee el JSON embebido en el ensamblado. Si el
        // LogicalName del recurso estuviera mal, esto vendría vacío.
        var svc = new AsistenteService();

        svc.Temas.Should().NotBeEmpty("el guión del POS debe venir embebido");
        svc.Temas.Should().Contain(t => t.Id == "hacer-factura");
        svc.Buscar("factura").Should().NotBeEmpty();
    }

    [Fact]
    public void Normalizar_QuitaAcentosYSignos()
    {
        CoincididorTemas.Normalizar("¿Cómo está?").Should().Be("como esta");
    }
}
