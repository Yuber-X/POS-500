using System.Globalization;
using System.Text.Json;
using POS500.Common;
using POS500.Models;

namespace POS500.Services.IA;

/// <summary>
/// Una herramienta que el asistente de Claude puede invocar. Es un envoltorio
/// de un Service que YA valida permisos: el modelo nunca toca la base ni ejecuta
/// SQL. Si el Service niega por permisos, se devuelve el motivo como texto y el
/// modelo lo comunica con naturalidad (nunca ve el dato prohibido).
/// </summary>
/// <param name="Nombre">Nombre de la herramienta (el que usa la API).</param>
/// <param name="Descripcion">Qué hace, para que el modelo sepa cuándo usarla.</param>
/// <param name="EsquemaEntrada">JSON Schema de los argumentos (objeto serializable).</param>
/// <param name="Ejecutar">Ejecuta la herramienta y devuelve el resultado como texto.</param>
public record HerramientaAsistente(
    string Nombre,
    string Descripcion,
    object EsquemaEntrada,
    Func<JsonElement, CancellationToken, Task<string>> Ejecutar);

/// <summary>
/// Catálogo de herramientas de solo lectura del asistente (Fase 2). Cada una
/// llama a un Service existente, heredando su control de acceso por rol. No hay
/// ninguna herramienta que anule, borre, cambie precios o toque usuarios: esas
/// operaciones siempre pasan por el flujo normal con confirmación humana.
/// </summary>
public class RegistroHerramientas
{
    private static readonly CultureInfo CulturaDo = CultureInfo.GetCultureInfo("es-DO");

    private readonly ProductoService _productos;
    private readonly AnaliticaService _analitica;
    private readonly CuadreService _cuadres;
    private readonly ConfiguracionNegocioService _config;

    private readonly Dictionary<string, HerramientaAsistente> _porNombre;

    public RegistroHerramientas(ProductoService productos, AnaliticaService analitica,
        CuadreService cuadres, ConfiguracionNegocioService config)
    {
        _productos = productos;
        _analitica = analitica;
        _cuadres = cuadres;
        _config = config;

        Herramientas = Construir();
        _porNombre = Herramientas.ToDictionary(h => h.Nombre);
    }

    public IReadOnlyList<HerramientaAsistente> Herramientas { get; }

    /// <summary>Ejecuta una herramienta por nombre. Nunca lanza: todo error se
    /// devuelve como texto para que el modelo lo comunique.</summary>
    public async Task<string> EjecutarAsync(string nombre, JsonElement entrada, CancellationToken ct = default)
    {
        if (!_porNombre.TryGetValue(nombre, out var h))
            return $"(herramienta desconocida: {nombre})";
        try
        {
            return await h.Ejecutar(entrada, ct);
        }
        catch (InvalidOperationException ex)
        {
            // Típicamente, negación por permisos desde el Service.
            return $"ACCESO_DENEGADO: {ex.Message}";
        }
        catch (Exception ex)
        {
            return $"ERROR: no se pudo completar la consulta ({ex.Message}).";
        }
    }

    private string Moneda(decimal v) =>
        $"{_config.Actual.MonedaSimbolo} {v.ToString("N2", CulturaDo)}";

    private List<HerramientaAsistente> Construir()
    {
        object sinArgs = new { type = "object", properties = new { } };

        return
        [
            new HerramientaAsistente(
                "buscar_producto",
                "Busca productos por nombre o código y devuelve su precio de venta y stock. " +
                "Úsala cuando pregunten por un producto, su precio o cuánto queda.",
                new
                {
                    type = "object",
                    properties = new
                    {
                        texto = new { type = "string", description = "Nombre o código del producto a buscar." }
                    },
                    required = new[] { "texto" }
                },
                BuscarProductoAsync),

            new HerramientaAsistente(
                "resumen_del_dia",
                "Devuelve los indicadores del día: ventas de hoy, del mes, productos por caducar y " +
                "stock bajo. Requiere permiso de Panel; si el usuario no lo tiene, se le dirá.",
                sinArgs,
                ResumenDelDiaAsync),

            new HerramientaAsistente(
                "productos_vendidos_hoy",
                "Lista los productos vendidos hoy (todos los cajeros). Requiere permiso de cuadre " +
                "general; un cajero común no puede verlo y se le informará.",
                sinArgs,
                ProductosVendidosHoyAsync)
        ];
    }

    private async Task<string> BuscarProductoAsync(JsonElement entrada, CancellationToken ct)
    {
        var texto = entrada.TryGetProperty("texto", out var t) ? (t.GetString() ?? "") : "";
        texto = texto.Trim();
        if (texto.Length == 0)
            return "Indica qué producto buscar.";

        var todos = await _productos.ObtenerTodosAsync(ct);
        var hallados = todos
            .Where(p => p.Nombre.Contains(texto, StringComparison.OrdinalIgnoreCase)
                     || (p.Codigo?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false))
            .Take(8)
            .Select(p => new
            {
                producto = p.Nombre,
                codigo = p.Codigo ?? "—",
                precio_venta = Moneda(p.Precio),
                stock = p.Cantidad
            })
            .ToList();

        if (hallados.Count == 0)
            return $"No encontré ningún producto que coincida con \"{texto}\".";

        return JsonSerializer.Serialize(hallados);
    }

    private async Task<string> ResumenDelDiaAsync(JsonElement entrada, CancellationToken ct)
    {
        var d = await _analitica.ObtenerDashboardAsync(ct);
        return JsonSerializer.Serialize(new
        {
            ventas_hoy = Moneda(d.VentasHoy),
            facturas_hoy = d.FacturasHoy,
            ventas_mes = Moneda(d.VentasMes),
            productos_por_caducar = d.ProductosPorCaducar,
            productos_stock_bajo = d.ProductosStockBajo
        });
    }

    private async Task<string> ProductosVendidosHoyAsync(JsonElement entrada, CancellationToken ct)
    {
        var lista = await _cuadres.ProductosVendidosAsync(usuarioId: null, FechaNegocio.Hoy, ct);
        if (lista.Count == 0)
            return "Hoy no se ha vendido ningún producto todavía.";
        var filas = lista.Take(20).Select(p => new
        {
            producto = p.Nombre,
            unidades = p.Unidades,
            total = Moneda(p.Total)
        });
        return JsonSerializer.Serialize(filas);
    }
}
