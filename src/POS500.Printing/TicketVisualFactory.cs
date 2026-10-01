using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS500.Models;

namespace POS500.Printing;

/// <summary>
/// Construye el visual del ticket 80mm (302px @96dpi) desde VentaResultado.
/// El mismo visual va a pantalla (vista previa) y a impresora — patrón
/// PrestControl. Los datos del negocio vienen de ConfiguracionNegocio
/// (NUNCA hardcodeados, spec §12) y encabezado/pie de AjustesLocales.
/// </summary>
public static class TicketVisualFactory
{
    private const double Ancho = 302;        // 80 mm @96dpi
    private const double AnchoCarta = 794;   // 210 mm @96dpi
    private static readonly CultureInfo CulturaDo = CultureInfo.GetCultureInfo("es-DO");
    private static readonly FontFamily Mono = new("Consolas");

    /// <summary>
    /// El ticket. <paramref name="tamano"/> decide el ancho: 80 mm para la
    /// térmica de la caja, Carta para una impresora común.
    ///
    /// POR QUÉ IMPORTA (2026-10-01): hasta ahora el ticket siempre se dibujaba
    /// de 80 mm. En una impresora láser con papel Carta eso sale como una tira
    /// angosta en la esquina de una hoja entera — el cliente lo vive como "la
    /// impresión sale mal". El tamaño se elige en Configuración.
    /// </summary>
    public static FrameworkElement Crear(
        VentaResultado venta, ConfiguracionNegocio negocio,
        string nombreCajero, string? encabezadoExtra, string? pie,
        TamanoImpresion tamano = TamanoImpresion.Ticket80mm)
    {
        var ancho = tamano == TamanoImpresion.Carta ? AnchoCarta : Ancho;
        var panel = new StackPanel { Width = ancho, Background = Brushes.White };
        var margen = new Thickness(12, 2, 12, 2);

        // --- Encabezado del negocio ---
        panel.Children.Add(Texto(negocio.NombreNegocio, 15, FontWeights.Bold, TextAlignment.Center, new Thickness(12, 14, 12, 2)));
        if (!string.IsNullOrWhiteSpace(negocio.Rnc))
            panel.Children.Add(Texto($"RNC: {negocio.Rnc}", 11, FontWeights.Normal, TextAlignment.Center, margen));
        if (!string.IsNullOrWhiteSpace(negocio.Direccion))
            panel.Children.Add(Texto(negocio.Direccion, 11, FontWeights.Normal, TextAlignment.Center, margen));
        if (!string.IsNullOrWhiteSpace(negocio.Telefono))
            panel.Children.Add(Texto($"Tel: {negocio.Telefono}", 11, FontWeights.Normal, TextAlignment.Center, margen));
        if (!string.IsNullOrWhiteSpace(encabezadoExtra))
            panel.Children.Add(Texto(encabezadoExtra, 11, FontWeights.Normal, TextAlignment.Center, margen));

        panel.Children.Add(Separador());

        // --- Datos de la venta (código de compra = número de factura) ---
        var fechaLocal = TimeZoneInfo.ConvertTimeFromUtc(venta.FechaEmisionUtc, ZonaRd());
        panel.Children.Add(Fila("Factura:", venta.NumeroFactura, FontWeights.Bold));
        panel.Children.Add(Fila("Fecha:", fechaLocal.ToString("dd/MM/yyyy hh:mm tt", CulturaDo), FontWeights.Normal));
        panel.Children.Add(Fila("Cajero:", nombreCajero, FontWeights.Normal));
        panel.Children.Add(Fila("Cliente:", venta.NombreCliente ?? "Consumidor final", FontWeights.Normal));

        panel.Children.Add(Separador());

        // --- Líneas ---
        foreach (var linea in venta.Lineas)
        {
            panel.Children.Add(Texto(linea.NombreProducto, 11, FontWeights.Normal, TextAlignment.Left, margen));
            panel.Children.Add(Fila($"  {linea.Cantidad} x {Moneda(linea.PrecioUnitario, negocio)}",
                Moneda(linea.Subtotal, negocio), FontWeights.Normal));
        }

        panel.Children.Add(Separador());

        // --- Totales ---
        panel.Children.Add(Fila("Subtotal:", Moneda(venta.Totales.Subtotal, negocio), FontWeights.Normal));
        if (negocio.ItbisActivo)
            panel.Children.Add(Fila($"ITBIS ({venta.Totales.ItbisTasa:0.##}%):", Moneda(venta.Totales.Itbis, negocio), FontWeights.Normal));
        panel.Children.Add(Fila("TOTAL:", Moneda(venta.Totales.Total, negocio), FontWeights.Bold, 13));

        if (venta.EfectivoRecibido is { } efectivo)
        {
            panel.Children.Add(Fila("Efectivo:", Moneda(efectivo, negocio), FontWeights.Normal));
            if (venta.Cambio is { } cambio)
                panel.Children.Add(Fila("Cambio:", Moneda(cambio, negocio), FontWeights.Normal));
        }
        panel.Children.Add(Fila("Pago:", NombreMetodo(venta.MetodoPago), FontWeights.Normal));

        // Comisión del vendedor: solo si el dueño la activó Y pidió que se
        // imprima. Va DESPUÉS del total y del pago para que quede claro que no
        // se le está cobrando al cliente: es un desglose interno del monto que
        // ya pagó, no un cargo aparte. Se calcula sobre el subtotal, igual que
        // en Vender y en el cuadre, para que los tres números coincidan.
        if (negocio.MuestraComisionEnFactura)
        {
            panel.Children.Add(Separador());
            panel.Children.Add(Fila($"Comisión vendedor ({negocio.ComisionPorcentaje:0.##}%):",
                Moneda(negocio.ComisionSobre(venta.Totales.Subtotal), negocio), FontWeights.Normal));
        }

        panel.Children.Add(Separador());
        panel.Children.Add(Texto(string.IsNullOrWhiteSpace(pie) ? "Gracias por su compra" : pie,
            11, FontWeights.Normal, TextAlignment.Center, new Thickness(12, 4, 12, 16)));

        // Medir/organizar para poder imprimir sin mostrarse en pantalla
        panel.Measure(new Size(ancho, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, ancho, panel.DesiredSize.Height));
        return panel;
    }

    /// <summary>
    /// Página de prueba (Configuración → "Imprimir prueba", 2026-10-01).
    ///
    /// Sale por el MISMO camino que un ticket real —mismo ancho de 80 mm, misma
    /// impresora, mismo PrintVisual—, así que si esto sale bien, un ticket sale
    /// bien. Probar con el Bloc de notas no sirve: usa otra impresora y otro
    /// tamaño de papel.
    /// </summary>
    public static FrameworkElement CrearPrueba(string nombreNegocio, string nombreImpresora)
    {
        var panel = new StackPanel { Width = Ancho, Background = Brushes.White };
        var margen = new Thickness(12, 2, 12, 2);

        panel.Children.Add(Texto("PRUEBA DE IMPRESIÓN", 15, FontWeights.Bold,
            TextAlignment.Center, new Thickness(12, 14, 12, 2)));
        panel.Children.Add(Texto("POS-500", 11, FontWeights.Normal, TextAlignment.Center, margen));
        panel.Children.Add(Separador());

        panel.Children.Add(Fila("Negocio:", nombreNegocio, FontWeights.Normal));
        panel.Children.Add(Fila("Impresora:", nombreImpresora, FontWeights.Normal));
        panel.Children.Add(Fila("Fecha:",
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ZonaRd())
                .ToString("dd/MM/yyyy hh:mm tt", CulturaDo), FontWeights.Normal));
        panel.Children.Add(Separador());

        // Una línea de cada tamaño: si el papel está mal calibrado, acá se ve.
        panel.Children.Add(Texto("Si lees esto completo y sin cortes,", 11,
            FontWeights.Normal, TextAlignment.Center, margen));
        panel.Children.Add(Texto("la impresora está lista.", 11,
            FontWeights.Normal, TextAlignment.Center, margen));
        panel.Children.Add(Separador());
        panel.Children.Add(Fila("1 x RD$ 100.00", "RD$ 100.00", FontWeights.Normal));
        panel.Children.Add(Fila("TOTAL", "RD$ 100.00", FontWeights.Bold, 14));
        panel.Children.Add(Texto("— fin de la prueba —", 10, FontWeights.Normal,
            TextAlignment.Center, new Thickness(12, 10, 12, 18)));

        panel.Measure(new Size(Ancho, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, Ancho, panel.DesiredSize.Height));
        panel.UpdateLayout();
        return panel;
    }

    private static string Moneda(decimal valor, ConfiguracionNegocio negocio)
    {
        var texto = negocio.FormatoMiles == "punto"
            ? valor.ToString("N2", CultureInfo.GetCultureInfo("es-ES"))
            : valor.ToString("N2", CulturaDo);
        return $"{negocio.MonedaSimbolo} {texto}";
    }

    private static string NombreMetodo(MetodoPagoFactura metodo) => metodo switch
    {
        MetodoPagoFactura.Efectivo => "Efectivo",
        MetodoPagoFactura.Tarjeta => "Tarjeta",
        MetodoPagoFactura.Transferencia => "Transferencia",
        _ => "Mixto"
    };

    private static TimeZoneInfo ZonaRd()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Santo_Domingo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SA Western Standard Time"); }
    }

    private static TextBlock Texto(string texto, double tamano, FontWeight peso,
        TextAlignment alineacion, Thickness margen) => new()
    {
        Text = texto,
        FontFamily = Mono,
        FontSize = tamano,
        FontWeight = peso,
        Foreground = Brushes.Black,
        TextAlignment = alineacion,
        TextWrapping = TextWrapping.Wrap,
        Margin = margen
    };

    private static Grid Fila(string izquierda, string derecha, FontWeight peso, double tamano = 11)
    {
        var grid = new Grid { Margin = new Thickness(12, 1, 12, 1) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var izq = Texto(izquierda, tamano, peso, TextAlignment.Left, new Thickness(0));
        var der = Texto(derecha, tamano, peso, TextAlignment.Right, new Thickness(0));
        Grid.SetColumn(der, 1);
        grid.Children.Add(izq);
        grid.Children.Add(der);
        return grid;
    }

    private static TextBlock Separador() =>
        Texto(new string('-', 38), 11, FontWeights.Normal, TextAlignment.Center, new Thickness(12, 4, 12, 4));
}
