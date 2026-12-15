using FluentAssertions;
using POS500.Models;

namespace POS500.Services.Tests;

/// <summary>
/// Precio de costo del producto (pedido del cliente en About the POS-500.txt:
/// registrar "a como llega" el producto aparte del precio de venta).
///
/// 'Precio' es el precio de VENTA (lo que ya usaba toda la lógica). 'PrecioCosto'
/// es nuevo y opcional. El margen por unidad se calcula, no se guarda.
/// </summary>
public class PrecioCostoTests
{
    [Fact]
    public void SinCostoRegistrado_ElMargenEsNulo()
    {
        var p = new Producto { Precio = 150m, PrecioCosto = null };

        p.MargenUnitario.Should().BeNull();
    }

    [Fact]
    public void ConCosto_ElMargenEsVentaMenosCosto()
    {
        var p = new Producto { Precio = 150m, PrecioCosto = 100m };

        p.MargenUnitario.Should().Be(50m);
    }

    [Fact]
    public void SiElCostoSuperaLaVenta_ElMargenEsNegativo()
    {
        var p = new Producto { Precio = 90m, PrecioCosto = 120m };

        p.MargenUnitario.Should().Be(-30m);
    }

    [Fact]
    public void ProductoDatos_AceptaCostoNuloYCostoConValor()
    {
        var sinCosto = new ProductoDatos("A1", "Arroz", 150m, null, 10, null, null);
        var conCosto = new ProductoDatos("A2", "Aceite", 300m, 220m, 5, null, null);

        sinCosto.PrecioCosto.Should().BeNull();
        conCosto.PrecioCosto.Should().Be(220m);
        // El precio de venta no se ve afectado por el costo.
        sinCosto.Precio.Should().Be(150m);
        conCosto.Precio.Should().Be(300m);
    }
}
