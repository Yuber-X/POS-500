using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS500.Common;
using POS500.Models;
using POS500.Services;
using Serilog;

namespace POS500.ViewModels;

/// <summary>
/// Configuración — EXCLUSIVA del rol Admin (regla Yuber 2026-07-11).
///
/// Secciones:
///  · Apariencia            → tamaño de texto (escala TODA la UI, incluidos los
///                            encabezados de las tablas).
///  · Datos del negocio     → nombre y RNC (opcional); salen en el ticket.
///  · Cálculos e impuestos  → ITBIS activable + tasa + redondeo.
///  · Ventas y facturación  → mostrar/ocultar cliente en Vender.
///  · Impresión y ticket    → vista previa al cobrar (OFF = imprime directo).
///  · Cierre de caja        → cierre automático a una hora del día.
///  · Respaldo              → respaldar/restaurar la BD (migrar de equipo).
///  · Exportación a Excel   → manual y automática cada N días.
///
/// Dos capas: negocio → BD (configuracion_negocio); preferencias del equipo →
/// ajustes.json (AjustesLocales).
/// </summary>
public partial class ConfiguracionViewModel : ObservableObject, IPaginaAsincrona
{
    private static readonly CultureInfo CulturaDo = CultureInfo.GetCultureInfo("es-DO");

    private readonly ConfiguracionNegocioService _config;
    private readonly RespaldoService _respaldos;
    private readonly ExportacionService _exportacion;
    private readonly AjustesLocales _ajustes;
    private readonly IDialogService _dialogos;
    /// <summary>Aviso por correo de la mercancia proxima a caducar.</summary>
    private readonly RecordatorioCaducidadService _avisos;

    /// <summary>El shell reescala la UI cuando cambia el tamaño de texto.</summary>
    public event Action<double>? EscalaCambiada;

    /// <summary>Capa de "Aumentar inteligencia" (API de Claude). Opcional.</summary>
    private readonly POS500.Services.IA.AsistenteClaudeService _asistente;

    /// <summary>Reporte al técnico (feature 2026-12-18).</summary>
    private readonly ReporteBugService _reportes;

    public ConfiguracionViewModel(ConfiguracionNegocioService config, RespaldoService respaldos,
        ExportacionService exportacion, AjustesLocales ajustes, IDialogService dialogos,
        RecordatorioCaducidadService avisos, POS500.Services.IA.AsistenteClaudeService asistente,
        ReporteBugService reportes)
    {
        _config = config;
        _respaldos = respaldos;
        _exportacion = exportacion;
        _ajustes = ajustes;
        _dialogos = dialogos;
        _avisos = avisos;
        _asistente = asistente;
        _reportes = reportes;

        // Reporte al técnico: pantallas del catálogo + secciones de la primera.
        PantallasReporte = new ObservableCollection<string>(CatalogoPantallas.NombresPantallas);
        _pantallaReporte = PantallasReporte.FirstOrDefault() ?? "Otra pantalla";
        SeccionesReporte = new ObservableCollection<string>(CatalogoPantallas.SeccionesDe(_pantallaReporte));
        _seccionReporte = SeccionesReporte.FirstOrDefault() ?? "General";

        // Inteligencia (Claude): se leen los ajustes guardados. La API key NO se
        // rellena en pantalla (igual que la contraseña de correo); el flag avisa
        // que ya hay una.
        _inteligenciaActiva = ajustes.InteligenciaActiva;
        _hayApiKeyGuardada = ajustes.HayApiKey;
        _topeTokensDiaTexto = ajustes.TopeTokensDia.ToString(CulturaDo);
        // Correo del técnico: por defecto el de trabajo si no hay otro guardado.
        _correoDesarrollador = string.IsNullOrWhiteSpace(ajustes.CorreoDesarrollador)
            ? AjustesLocales.CorreoTecnicoPorDefecto
            : ajustes.CorreoDesarrollador;
        ModelosIA = new ObservableCollection<POS500.Services.IA.ModeloClaude>(
            POS500.Services.IA.CatalogoModelos.Todos);
        _modeloIASeleccionado = POS500.Services.IA.CatalogoModelos.Resolver(ajustes.ModeloClaudeId);
        _estadoPruebaTexto = CalcularEstadoPrueba();

        // Correo: se leen los ajustes guardados. La contrasena NO se puede
        // rellenar en pantalla (la PasswordBox no lo permite por seguridad),
        // asi que este flag le avisa al usuario que YA hay una guardada.
        _recordatoriosActivos = ajustes.RecordatoriosActivos;
        _recordatoriosAutomaticos = ajustes.RecordatoriosAutomaticos;
        _gmailRemitente = ajustes.GmailRemitente;
        _correoDueno = ajustes.CorreoDueno;
        _hayAppPasswordGuardada = !string.IsNullOrWhiteSpace(ajustes.GmailAppPasswordCifrada);
        _ultimoAvisoTexto = ajustes.UltimoRecordatorioUtc is { } f
            ? $"Ultimo envio: {FechaNegocio.AUtcLocal(f):dd/MM/yyyy hh:mm tt}"
            : "Todavia no se envio ningun aviso.";

        Redondeos =
        [
            new Opcion<ModoRedondeo>(ModoRedondeo.Centavo, "Al centavo más cercano"),
            new Opcion<ModoRedondeo>(ModoRedondeo.Peso, "Al peso más cercano"),
            new Opcion<ModoRedondeo>(ModoRedondeo.Arriba, "Siempre hacia arriba")
        ];
        _redondeoSeleccionado = Redondeos[0];

        Tamanos =
        [
            new Opcion<TamanoTexto>(TamanoTexto.Pequeno, "Pequeño"),
            new Opcion<TamanoTexto>(TamanoTexto.Mediano, "Mediano"),
            new Opcion<TamanoTexto>(TamanoTexto.Grande, "Grande")
        ];
        _tamanoTextoSeleccionado = Tamanos[0];

        Horas = [.. Enumerable.Range(0, 24).Select(h =>
            new Opcion<int>(h, DateTime.Today.AddHours(h).ToString("hh:mm tt", CulturaDo)))];
        _horaCierreSeleccionada = Horas[22];
    }

    public IReadOnlyList<Opcion<ModoRedondeo>> Redondeos { get; }
    public IReadOnlyList<Opcion<TamanoTexto>> Tamanos { get; }
    public IReadOnlyList<Opcion<int>> Horas { get; }

    // --- Apariencia (ajustes.json) ---
    [ObservableProperty] private Opcion<TamanoTexto> _tamanoTextoSeleccionado;

    // --- Datos del negocio (BD) ---
    [ObservableProperty] private string _nombreNegocio = string.Empty;
    [ObservableProperty] private string _rnc = string.Empty;
    [ObservableProperty] private string _direccion = string.Empty;
    [ObservableProperty] private string _telefono = string.Empty;

    // --- Cálculos e impuestos (BD) ---
    [ObservableProperty] private bool _itbisActivo = true;
    [ObservableProperty] private string _itbisTasaTexto = "18";
    [ObservableProperty] private Opcion<ModoRedondeo> _redondeoSeleccionado;

    // --- Comisión del vendedor (BD) ---
    [ObservableProperty] private bool _comisionActiva;
    [ObservableProperty] private string _comisionTexto = "0";

    /// <summary>
    /// Aparte de <see cref="ComisionActiva"/> a propósito: se puede calcular la
    /// comisión para el cuadre sin enseñársela al cliente en el ticket.
    /// </summary>
    [ObservableProperty] private bool _comisionEnFactura;

    // --- Ventas (BD) ---
    [ObservableProperty] private bool _mostrarClienteEnVenta = true;

    // --- Impresión (ajustes.json) ---
    /// <summary>
    /// Impresoras instaladas, con "(la predeterminada de Windows)" al frente.
    ///
    /// Esto faltaba hasta el 2026-10-01: el ajuste `ImpresoraPredeterminada`
    /// existía y se usaba al imprimir, pero ninguna pantalla lo escribía, así
    /// que siempre quedaba en null y el POS mandaba el ticket a la
    /// predeterminada de Windows — sin forma de elegir otra. De ahí el "no
    /// reconoce la impresora" del cliente.
    /// </summary>
    public ObservableCollection<string> ImpresorasDisponibles { get; } = [];

    [ObservableProperty] private string _impresoraSeleccionada = Impresoras.PredeterminadaDeWindows;
    [ObservableProperty] private string _estadoImpresoraTexto = string.Empty;
    [ObservableProperty] private bool _impresoraConProblema;

    /// <summary>
    /// Ancho del ticket. Estaba en ajustes.json desde siempre pero nadie lo
    /// leía: el ticket salía de 80 mm aunque el negocio imprimiera en láser,
    /// y en una hoja Carta eso es una tira angosta en una esquina.
    /// </summary>
    public IReadOnlyList<Opcion<string>> TamanosPapel { get; } =
    [
        // Opcion<T> es (Valor, Etiqueta), en ese orden.
        new("80mm", "Ticket 80 mm (impresora térmica)"),
        new("Carta", "Hoja Carta (impresora común)")
    ];

    [ObservableProperty] private Opcion<string> _tamanoPapelSeleccionado = null!;

    [ObservableProperty] private bool _mostrarVistaPreviaTicket;
    [ObservableProperty] private string _copiasTicketTexto = "1";
    [ObservableProperty] private string _ticketPie = string.Empty;

    // --- Cierre automático de caja (ajustes.json) ---
    [ObservableProperty] private bool _cierreAutomaticoActivo;
    [ObservableProperty] private Opcion<int> _horaCierreSeleccionada;

    // --- Exportación a Excel (ajustes.json) ---
    [ObservableProperty] private bool _exportAutomaticoActivo;
    [ObservableProperty] private string _exportCadaDiasTexto = "30";
    [ObservableProperty] private string _exportCarpeta = string.Empty;
    [ObservableProperty] private string _ultimaExportacionTexto = "Nunca";

    [ObservableProperty] private string _mensajeError = string.Empty;
    [ObservableProperty] private string _mensajeExito = string.Empty;
    [ObservableProperty] private bool _ocupado;

    /// <summary>
    /// Relee la lista de impresoras y el estado de la elegida. Se llama al
    /// abrir Configuración y desde el botón "Actualizar": una impresora de red
    /// puede aparecer, desaparecer o caerse mientras la app está abierta.
    /// </summary>
    [RelayCommand]
    public void RefrescarImpresoras()
    {
        var elegida = ImpresoraSeleccionada;

        ImpresorasDisponibles.Clear();
        foreach (var nombre in Impresoras.Listar())
            ImpresorasDisponibles.Add(nombre);

        // Si la guardada ya no está, se deja igual en la lista para que se vea
        // cuál era: borrarla de la vista es perder la única pista del problema.
        if (!string.IsNullOrWhiteSpace(elegida) && !ImpresorasDisponibles.Contains(elegida))
            ImpresorasDisponibles.Add(elegida);

        ImpresoraSeleccionada = string.IsNullOrWhiteSpace(elegida)
            ? Impresoras.PredeterminadaDeWindows
            : elegida;

        ActualizarEstadoImpresora();
    }

    private void ActualizarEstadoImpresora()
    {
        var estado = Impresoras.Consultar(ImpresoraSeleccionada);
        ImpresoraConProblema = estado.HayProblema;
        EstadoImpresoraTexto = estado.EsPredeterminadaDeWindows && !estado.HayProblema
            ? $"{estado.Nombre} (predeterminada de Windows) · {estado.Descripcion}"
            : $"{estado.Nombre} · {estado.Descripcion}";
    }

    partial void OnImpresoraSeleccionadaChanged(string value) => ActualizarEstadoImpresora();

    public Task RefrescarAsync()
    {
        var cfg = _config.Actual;
        NombreNegocio = cfg.NombreNegocio;
        Rnc = cfg.Rnc ?? string.Empty;
        Direccion = cfg.Direccion ?? string.Empty;
        Telefono = cfg.Telefono ?? string.Empty;
        ItbisActivo = cfg.ItbisActivo;
        ItbisTasaTexto = cfg.ItbisTasa.ToString("0.##", CulturaDo);
        RedondeoSeleccionado = Redondeos.First(r => r.Valor == cfg.Redondeo);
        ComisionActiva = cfg.ComisionActiva;
        ComisionTexto = cfg.ComisionPorcentaje.ToString("0.##", CulturaDo);
        ComisionEnFactura = cfg.ComisionEnFactura;
        MostrarClienteEnVenta = cfg.MostrarClienteEnVenta;

        TamanoTextoSeleccionado = Tamanos.First(t => t.Valor == _ajustes.TamanoTexto);
        ImpresoraSeleccionada = string.IsNullOrWhiteSpace(_ajustes.ImpresoraPredeterminada)
            ? Impresoras.PredeterminadaDeWindows
            : _ajustes.ImpresoraPredeterminada;
        TamanoPapelSeleccionado = TamanosPapel.FirstOrDefault(
            t => string.Equals(t.Valor, _ajustes.TamanoPapel, StringComparison.OrdinalIgnoreCase))
            ?? TamanosPapel[0];
        RefrescarImpresoras();
        MostrarVistaPreviaTicket = _ajustes.MostrarVistaPreviaTicket;
        CopiasTicketTexto = _ajustes.CopiasTicket.ToString(CulturaDo);
        TicketPie = _ajustes.TicketPie ?? string.Empty;

        CierreAutomaticoActivo = _ajustes.CierreAutomaticoActivo;
        HoraCierreSeleccionada = Horas[Math.Clamp(_ajustes.CierreAutomaticoHora, 0, 23)];

        ExportAutomaticoActivo = _ajustes.ExportAutomaticoActivo;
        ExportCadaDiasTexto = _ajustes.ExportAutomaticoCadaDias.ToString(CulturaDo);
        ExportCarpeta = _ajustes.ExportAutomaticoCarpeta ?? string.Empty;
        UltimaExportacionTexto = _ajustes.UltimaExportacionUtc is { } u
            ? FechaNegocio.AUtcLocal(u).ToString("dd/MM/yyyy hh:mm tt", CulturaDo)
            : "Nunca";

        MensajeError = MensajeExito = string.Empty;
        return Task.CompletedTask;
    }

    // ------------------------------------------------------------------
    // Guardar
    // ------------------------------------------------------------------

    [RelayCommand]
    private async Task GuardarAsync()
    {
        MensajeError = MensajeExito = string.Empty;

        if (!decimal.TryParse(ItbisTasaTexto, NumberStyles.Number, CulturaDo, out var tasa))
        {
            MensajeError = "La tasa de ITBIS no es un número válido (ej: 18).";
            return;
        }
        if (!decimal.TryParse(ComisionTexto, NumberStyles.Number, CulturaDo, out var comision) ||
            comision is < 0m or > 100m)
        {
            MensajeError = "La comisión del vendedor debe ser un número entre 0 y 100 (ej: 5).";
            return;
        }
        if (!int.TryParse(CopiasTicketTexto, NumberStyles.Integer, CulturaDo, out var copias) ||
            copias is < 1 or > 3)
        {
            MensajeError = "Las copias del ticket deben ser 1, 2 o 3.";
            return;
        }
        if (!int.TryParse(ExportCadaDiasTexto, NumberStyles.Integer, CulturaDo, out var dias) || dias < 1)
        {
            MensajeError = "El export automático debe correr cada 1 día o más.";
            return;
        }
        if (ExportAutomaticoActivo && string.IsNullOrWhiteSpace(ExportCarpeta))
        {
            MensajeError = "Elige la carpeta donde se guardarán los archivos de Excel.";
            return;
        }

        var actual = _config.Actual;
        var nueva = new ConfiguracionNegocio
        {
            NombreNegocio = NombreNegocio.Trim(),
            Rnc = string.IsNullOrWhiteSpace(Rnc) ? null : Rnc.Trim(),
            Direccion = string.IsNullOrWhiteSpace(Direccion) ? null : Direccion.Trim(),
            Telefono = string.IsNullOrWhiteSpace(Telefono) ? null : Telefono.Trim(),
            Email = actual.Email,
            LogoRuta = actual.LogoRuta,
            ItbisActivo = ItbisActivo,
            ItbisTasa = tasa,
            ComisionActiva = ComisionActiva,
            ComisionPorcentaje = comision,
            ComisionEnFactura = ComisionEnFactura,
            Redondeo = RedondeoSeleccionado.Valor,
            MonedaSimbolo = actual.MonedaSimbolo,
            FormatoMiles = actual.FormatoMiles,
            FacturaPrefijo = actual.FacturaPrefijo,
            FacturaSiguiente = actual.FacturaSiguiente,   // lo mueve solo la venta
            FacturaFormato = actual.FacturaFormato,
            MostrarClienteEnVenta = MostrarClienteEnVenta
        };

        try
        {
            Ocupado = true;
            await _config.GuardarAsync(nueva);

            var escalaAnterior = _ajustes.FactorEscala;
            _ajustes.TamanoTexto = TamanoTextoSeleccionado.Valor;
            // Vacío = "la que diga Windows": así ajustes.json no queda atado a
            // un nombre de impresora que mañana puede no existir.
            _ajustes.ImpresoraPredeterminada =
                ImpresoraSeleccionada == Impresoras.PredeterminadaDeWindows
                    ? null
                    : ImpresoraSeleccionada;
            _ajustes.TamanoPapel = TamanoPapelSeleccionado?.Valor ?? "80mm";
            _ajustes.MostrarVistaPreviaTicket = MostrarVistaPreviaTicket;
            _ajustes.CopiasTicket = copias;
            _ajustes.TicketPie = string.IsNullOrWhiteSpace(TicketPie) ? null : TicketPie.Trim();
            _ajustes.CierreAutomaticoActivo = CierreAutomaticoActivo;
            _ajustes.CierreAutomaticoHora = HoraCierreSeleccionada.Valor;
            _ajustes.ExportAutomaticoActivo = ExportAutomaticoActivo;
            _ajustes.ExportAutomaticoCadaDias = dias;
            _ajustes.ExportAutomaticoCarpeta =
                string.IsNullOrWhiteSpace(ExportCarpeta) ? null : ExportCarpeta.Trim();
            _ajustes.Guardar();

            // El tamaño de texto se aplica al instante (sin reiniciar la app)
            if (Math.Abs(_ajustes.FactorEscala - escalaAnterior) > 0.001)
                EscalaCambiada?.Invoke(_ajustes.FactorEscala);

            MensajeExito = "Configuración guardada.";
        }
        catch (ArgumentException ex)
        {
            MensajeError = ex.Message;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error guardando la configuración");
            _dialogos.MostrarError("Configuración", $"No se pudo guardar.\n\n{ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task DescartarAsync() => await RefrescarAsync();

    // ------------------------------------------------------------------
    // Respaldo / restauración (la View provee las rutas con los diálogos)
    // ------------------------------------------------------------------

    public async Task RespaldarAsync(string rutaDestino)
    {
        try
        {
            Ocupado = true;
            MensajeError = MensajeExito = string.Empty;
            await _respaldos.RespaldarAsync(rutaDestino);
            _dialogos.Informar("Respaldo completado",
                $"Se guardó en:\n{rutaDestino}\n\n" +
                "Guarda este archivo en un USB o la nube: con él puedes restaurar " +
                "todo el sistema en otro equipo.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error respaldando la base de datos");
            _dialogos.MostrarError("Respaldo", ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    public async Task RestaurarAsync(string rutaArchivo)
    {
        // Doble confirmación: es destructivo (patrón PrestControl)
        if (!_dialogos.Confirmar("Restaurar respaldo",
                "Vas a REEMPLAZAR todos los datos actuales (ventas, productos, clientes, usuarios) " +
                "por los del archivo de respaldo.\n\n¿Continuar?"))
            return;
        if (!_dialogos.Confirmar("Confirmación final",
                "Esta acción NO se puede deshacer y los datos actuales se perderán.\n\n" +
                "¿Restaurar de todas formas?"))
            return;

        try
        {
            Ocupado = true;
            await _respaldos.RestaurarAsync(rutaArchivo);
            await _config.CargarAsync();
            _dialogos.Informar("Restauración completada",
                "Los datos fueron restaurados. Cierra y vuelve a abrir POS-500 " +
                "para que todas las pantallas se actualicen.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error restaurando la base de datos");
            _dialogos.MostrarError("Restaurar", ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    public async Task ExportarAhoraAsync(string rutaDestino)
    {
        try
        {
            Ocupado = true;
            await _exportacion.ExportarAsync(rutaDestino);
            _dialogos.Informar("Exportación completada", $"Se guardó en:\n{rutaDestino}");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error exportando a Excel");
            _dialogos.MostrarError("Exportar a Excel", ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    public void EstablecerCarpetaExport(string carpeta) => ExportCarpeta = carpeta;

    // ---------- Aviso de caducidad por correo (portado de la suite) ----------
    // UN correo al DUEÑO con la mercancía caducada y la que está por caducar.
    // A los clientes no se les escribe: en el punto de venta no queda nada por
    // cobrar; lo que corre riesgo es el inventario.

    [ObservableProperty] private bool _recordatoriosActivos;
    [ObservableProperty] private bool _recordatoriosAutomaticos;
    [ObservableProperty] private string _gmailRemitente = string.Empty;
    [ObservableProperty] private string _correoDueno = string.Empty;
    [ObservableProperty] private bool _hayAppPasswordGuardada;
    [ObservableProperty] private string _mensajeCorreo = string.Empty;
    [ObservableProperty] private bool _ocupadoCorreo;
    [ObservableProperty] private string _ultimoAvisoTexto = string.Empty;

    /// <summary>
    /// La contraseña recién escrita. La PasswordBox no se puede bindear por
    /// seguridad, así que la View la deposita acá.
    /// </summary>
    public string GmailAppPassword { get; set; } = string.Empty;

    partial void OnRecordatoriosActivosChanged(bool value) => GuardarAjustesCorreo();
    partial void OnRecordatoriosAutomaticosChanged(bool value) => GuardarAjustesCorreo();
    partial void OnGmailRemitenteChanged(string value) => GuardarAjustesCorreo();
    partial void OnCorreoDuenoChanged(string value) => GuardarAjustesCorreo();

    private void GuardarAjustesCorreo()
    {
        _ajustes.RecordatoriosActivos = RecordatoriosActivos;
        _ajustes.RecordatoriosAutomaticos = RecordatoriosAutomaticos;
        _ajustes.GmailRemitente = GmailRemitente?.Trim() ?? string.Empty;
        _ajustes.CorreoDueno = CorreoDueno?.Trim() ?? string.Empty;
        _ajustes.Guardar();
    }

    /// <summary>
    /// Guarda la contraseña recién escrita. Se le quitan los ESPACIOS: Google la
    /// muestra como "abcd efgh ijkl mnop" y, pegada con espacios, la
    /// autenticación falla — es la causa número uno de "no me manda el correo".
    /// </summary>
    public void EstablecerAppPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
            return;
        _ajustes.GmailAppPassword = password.Replace(" ", string.Empty);
        _ajustes.Guardar();
        HayAppPasswordGuardada = true;
    }

    /// <summary>Manda el aviso AHORA, para probar que la cuenta quedó bien.</summary>
    [RelayCommand]
    private async Task EnviarAvisoAsync()
    {
        MensajeCorreo = string.Empty;
        try
        {
            OcupadoCorreo = true;
            var r = await _avisos.EnviarAsync();
            ActualizarUltimoAviso();
            MensajeCorreo = r.Total == 0
                ? r.Detalle
                : $"{r.Caducados} caducado(s) y {r.PorCaducar} por caducar. {r.Detalle}";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Fallo el envio manual del aviso de caducidad");
            MensajeCorreo = ex.Message;
        }
        finally
        {
            OcupadoCorreo = false;
        }
    }

    private void ActualizarUltimoAviso() =>
        UltimoAvisoTexto = _ajustes.UltimoRecordatorioUtc is { } fecha
            ? $"Último envío: {FechaNegocio.AUtcLocal(fecha):dd/MM/yyyy hh:mm tt}"
            : "Todavía no se envió ningún aviso.";

    // ------------------------------------------------------------------
    // Inteligencia (Claude) — "Aumentar inteligencia". SOLO Admin.
    // La API key la coloca el desarrollador (Yuber) por AnyDesk. Se cifra con
    // DPAPI (igual que la contraseña de correo) y nunca se muestra en claro.
    // ------------------------------------------------------------------

    public ObservableCollection<POS500.Services.IA.ModeloClaude> ModelosIA { get; }

    [ObservableProperty] private POS500.Services.IA.ModeloClaude _modeloIASeleccionado;
    [ObservableProperty] private bool _inteligenciaActiva;
    [ObservableProperty] private bool _hayApiKeyGuardada;
    [ObservableProperty] private string _topeTokensDiaTexto = "200000";
    [ObservableProperty] private string _correoDesarrollador = string.Empty;
    [ObservableProperty] private string _mensajeIa = string.Empty;
    [ObservableProperty] private bool _ocupadoIa;

    /// <summary>
    /// Al activar: ¿iniciar la versión de PRUEBA de 8 días (con contador) o dejar
    /// la inteligencia FIJA (permanente)? Marcado = prueba.
    /// </summary>
    [ObservableProperty] private bool _iniciarComoPrueba = true;

    /// <summary>Leyenda del estado de la prueba (se muestra en Configuración).</summary>
    [ObservableProperty] private string _estadoPruebaTexto = string.Empty;

    private string CalcularEstadoPrueba() =>
        _ajustes.EnPruebaInteligencia
            ? $"Versión de prueba activa: {_ajustes.DiasRestantesPrueba} día(s) restante(s)."
            : _ajustes.PruebaInteligenciaExpirada
                ? "La prueba expiró: el asistente volvió a Chispa offline."
                : _ajustes is { InteligenciaActiva: true, InteligenciaPermanente: true }
                    ? "Inteligencia fija (permanente, sin contador)."
                    : string.Empty;

    /// <summary>La API key recién escrita; la View la deposita aquí (PasswordBox).</summary>
    public string ApiKeyClaude { get; set; } = string.Empty;

    partial void OnInteligenciaActivaChanged(bool value) => GuardarAjustesIa();
    partial void OnModeloIASeleccionadoChanged(POS500.Services.IA.ModeloClaude value) => GuardarAjustesIa();
    partial void OnCorreoDesarrolladorChanged(string value) => GuardarAjustesIa();

    private void GuardarAjustesIa()
    {
        _ajustes.InteligenciaActiva = InteligenciaActiva;
        _ajustes.ModeloClaudeId = ModeloIASeleccionado?.Id ?? string.Empty;
        _ajustes.CorreoDesarrollador = CorreoDesarrollador?.Trim() ?? string.Empty;
        if (int.TryParse(TopeTokensDiaTexto, NumberStyles.Integer, CulturaDo, out var tope) && tope >= 0)
            _ajustes.TopeTokensDia = tope;
        _ajustes.Guardar();
    }

    /// <summary>
    /// Guarda la API key recién escrita (se le quitan espacios). No se activa
    /// sola: hay que probarla y marcar "activada".
    /// </summary>
    public void EstablecerApiKey(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return;
        _ajustes.ApiKeyClaude = apiKey.Replace(" ", string.Empty).Trim();
        _ajustes.Guardar();
        HayApiKeyGuardada = true;
    }

    /// <summary>Prueba la key contra la API de Claude (una petición mínima).</summary>
    [RelayCommand]
    private async Task ProbarInteligenciaAsync()
    {
        MensajeIa = string.Empty;
        // Si el admin acaba de escribir una key sin guardarla, se usa esa;
        // si no, la ya guardada.
        var key = string.IsNullOrWhiteSpace(ApiKeyClaude)
            ? _ajustes.ApiKeyClaude
            : ApiKeyClaude.Replace(" ", string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(key))
        {
            MensajeIa = "Primero coloca la API key.";
            return;
        }

        try
        {
            OcupadoIa = true;
            var (ok, mensaje) = await _asistente.ProbarConexionAsync(
                key, ModeloIASeleccionado?.Id ?? string.Empty);
            MensajeIa = mensaje;
            if (ok)
            {
                // La conexión pasó: se guarda la key y se deja activada.
                EstablecerApiKey(key);

                // Prueba de 8 días o inteligencia fija, según el check.
                if (IniciarComoPrueba)
                {
                    _ajustes.PruebaInteligenciaInicioUtc = DateTime.UtcNow;
                    _ajustes.InteligenciaPermanente = false;
                    MensajeIa = $"{mensaje} Prueba de {AjustesLocales.DiasPruebaInteligencia} días iniciada.";
                }
                else
                {
                    _ajustes.PruebaInteligenciaInicioUtc = null;
                    _ajustes.InteligenciaPermanente = true;
                }

                // Al activar, Chispa debe "evolucionar" la próxima vez que se abra.
                _ajustes.EvolucionInteligenciaMostrada = false;

                InteligenciaActiva = true;   // dispara GuardarAjustesIa (persiste todo)
                EstadoPruebaTexto = CalcularEstadoPrueba();
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Fallo probando la API de Claude");
            MensajeIa = ex.Message;
        }
        finally
        {
            OcupadoIa = false;
        }
    }

    /// <summary>Borra la key y apaga la inteligencia (para quitarla de un equipo).</summary>
    [RelayCommand]
    private void QuitarInteligencia()
    {
        _ajustes.ApiKeyClaude = string.Empty;
        _ajustes.InteligenciaActiva = false;
        _ajustes.PruebaInteligenciaInicioUtc = null;
        _ajustes.InteligenciaPermanente = false;
        _ajustes.EvolucionInteligenciaMostrada = false;   // que vuelva a evolucionar si se reactiva
        _ajustes.Guardar();
        HayApiKeyGuardada = false;
        InteligenciaActiva = false;
        ApiKeyClaude = string.Empty;
        EstadoPruebaTexto = CalcularEstadoPrueba();
        MensajeIa = "La inteligencia quedó desactivada en este equipo.";
    }

    // =========================================================================
    // Reportar al Técnico (feature 2026-12-18)
    // Un botón, un textarea y dos desplegables (pantalla → sección). Al enviar,
    // guarda el reporte en el historial y lo manda por correo al técnico con dos
    // .md adjuntos (reporte actual + historial completo). Si no hay correo, abre
    // WhatsApp al técnico y deja los archivos guardados.
    // =========================================================================

    /// <summary>La App la asigna para abrir el navegador/WhatsApp o la carpeta.</summary>
    public Action<string>? AbrirUrlSolicitado { get; set; }

    public ObservableCollection<string> PantallasReporte { get; }
    public ObservableCollection<string> SeccionesReporte { get; }

    [ObservableProperty] private string _pantallaReporte = string.Empty;
    [ObservableProperty] private string _seccionReporte = string.Empty;
    [ObservableProperty] private string _textoReporte = string.Empty;
    [ObservableProperty] private string _mensajeReporte = string.Empty;
    [ObservableProperty] private bool _ocupadoReporte;

    /// <summary>Al cambiar de pantalla, recargar sus secciones.</summary>
    partial void OnPantallaReporteChanged(string value)
    {
        SeccionesReporte.Clear();
        foreach (var s in CatalogoPantallas.SeccionesDe(value))
            SeccionesReporte.Add(s);
        SeccionReporte = SeccionesReporte.FirstOrDefault() ?? "General";
    }

    [RelayCommand]
    private async Task ReportarAlTecnicoAsync()
    {
        MensajeReporte = string.Empty;
        if (string.IsNullOrWhiteSpace(TextoReporte))
        {
            MensajeReporte = "Escribe el error o el cambio que deseas antes de enviar.";
            return;
        }

        try
        {
            OcupadoReporte = true;
            var resultado = await _reportes.ReportarAsync(
                OrigenReporte.Cliente, PantallaReporte, SeccionReporte, TextoReporte);

            MensajeReporte = resultado.MensajeUsuario;
            if (!resultado.Enviado && !string.IsNullOrWhiteSpace(resultado.UrlWhatsApp))
            {
                try { AbrirUrlSolicitado?.Invoke(resultado.UrlWhatsApp); } catch { /* sin navegador */ }
                try { AbrirUrlSolicitado?.Invoke(resultado.CarpetaArchivos); } catch { /* sin explorador */ }
            }
            if (resultado.Enviado)
                TextoReporte = string.Empty;   // enviado: limpiamos el textarea
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Fallo al reportar al técnico");
            MensajeReporte = "No se pudo completar el reporte: " + ex.Message;
        }
        finally
        {
            OcupadoReporte = false;
        }
    }
}
