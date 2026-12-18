using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using POS500.Data;
using POS500.Services;
using POS500.ViewModels;
using POS500.Views;
using Serilog;

namespace POS500.App;

/// <summary>
/// Bootstrap: Serilog + contenedor de dependencias + flujo login → shell.
/// ShutdownMode es OnExplicitShutdown porque cerramos la LoginWindow
/// antes de abrir el MainWindow. Patrón heredado de PrestControl v1.0.1
/// (diagnóstico de BD antes de mostrar ventanas).
/// </summary>
public partial class App : Application
{
    // Se asigna en OnStartup, antes de cualquier uso
    private ServiceProvider _servicios = null!;

    /// <summary>
    /// La señal de "POS-500 está abierto" que mira el actualizador (ver
    /// <see cref="POS500.Common.AppInfo.MutexInstancia"/>).
    ///
    /// NO se libera nunca a mano: el sistema operativo lo suelta al terminar el
    /// proceso, incluso si la aplicación se cae. Un mutex que quedara tomado
    /// tras un cierre sucio haría imposible actualizar hasta reiniciar.
    /// </summary>
    private static readonly System.Threading.Mutex InstanciaAbierta =
        new(initiallyOwned: false, name: POS500.Common.AppInfo.MutexInstancia);

    /// <summary>
    /// Red de seguridad: cualquier error que nadie haya atrapado se registra y
    /// se le muestra al usuario, en vez de cerrar la aplicación de golpe.
    ///
    /// Existe porque pasó en la suite: un error al subir un archivo cerraba el
    /// programa sin dejar rastro, y en la maquina del cliente eso es
    /// indistinguible de "el programa se rompió". Perder una pantalla es
    /// molesto; perder la aplicacion entera en medio de una venta, con el
    /// cliente esperando en el mostrador, es otra cosa.
    /// </summary>
    private void ConfigurarRedDeSeguridad()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            Log.Error(e.Exception, "Error no controlado en la interfaz");
            MessageBox.Show(
                "Ocurrió un error inesperado.\n\n" + e.Exception.Message +
                "\n\nLa aplicación sigue abierta. Si se repite, avisá al soporte: " +
                POS500.Common.Soporte.Telefono,
                "POS-500", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;   // no se cierra la app
        };

        // Tareas en segundo plano cuyo error nadie observó: se registran, pero
        // no se le avisa al usuario — no interrumpen nada que él esté haciendo.
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error(e.Exception, "Error no observado en una tarea en segundo plano");
            e.SetObserved();
        };
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ConfigurarSerilog();
        ConfigurarRedDeSeguridad();
        _servicios = ConfigurarServicios();

        Log.Information("POS-500 iniciando");

        if (!await PrepararBaseDatosAsync())
        {
            Shutdown();
            return;
        }

        // Configuración del negocio en memoria (ITBIS, numeración, cliente en venta)
        await _servicios.GetRequiredService<ConfiguracionNegocioService>().CargarAsync();

        ConectarModulos();

        MostrarLogin(primerArranque: true);
    }

    /// <summary>
    /// Abre la ventana de login. Se usa al arrancar y también en el cambio
    /// rápido de usuario: por eso LoginWindow es transient (una ventana WPF
    /// cerrada no se puede volver a mostrar).
    /// </summary>
    private void MostrarLogin(bool primerArranque)
    {
        var login = _servicios.GetRequiredService<LoginWindow>();
        var loginVm = (LoginViewModel)login.DataContext;
        var entro = false;

        loginVm.LoginExitoso += (_, _) =>
        {
            entro = true;
            AbrirShell(login, primerArranque);
        };

        // Si cierra el login sin entrar, no hay sesión: la app termina
        login.Closed += (_, _) =>
        {
            if (!entro)
                Shutdown();
        };

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        login.Show();
    }

    private void AbrirShell(Window login, bool primerArranque)
    {
        var shell = _servicios.GetRequiredService<MainWindow>();
        var ajustes = _servicios.GetRequiredService<POS500.Common.AjustesLocales>();
        var mainVm = _servicios.GetRequiredService<MainViewModel>();

        // Tamaño de texto guardado + reacción a cambios desde Configuración
        shell.AplicarEscala(ajustes.FactorEscala);

        // Recalcula permisos, sidebar y página inicial del usuario que acaba de entrar
        mainVm.Inicializar();

        MainWindow = shell;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        shell.Show();
        login.Close();

        if (!primerArranque)
            return;

        // Solo la primera vez: suscripciones y tareas de arranque
        _servicios.GetRequiredService<ConfiguracionViewModel>().EscalaCambiada += shell.AplicarEscala;
        shell.CambiarUsuarioSolicitado += async () => await CambiarUsuarioAsync(shell);

        // Export automático a Excel (si está activo y toca) — en segundo plano
        _ = _servicios.GetRequiredService<ExportacionService>().EjecutarAutomaticoSiTocaAsync(ajustes);

        // Aviso de caducidad al dueno (si esta activo y toca) — en segundo
        // plano. Un fallo de correo NUNCA puede impedir vender: el servicio
        // traga y registra.
        _ = _servicios.GetRequiredService<RecordatorioCaducidadService>().EjecutarAutomaticoSiTocaAsync();

        // Cierre automático de caja a la hora configurada
        _servicios.GetRequiredService<CierreAutomatico>().Iniciar();
    }

    /// <summary>
    /// Cambio rápido de usuario (pedido Yuber 2026-07-12): cierra la sesión
    /// actual y pide credenciales otra vez, sin cerrar la aplicación. Útil en el
    /// relevo de turno. Si el nuevo usuario no entra, la app se cierra: nunca
    /// queda una pantalla abierta con la sesión de otro.
    /// </summary>
    private async Task CambiarUsuarioAsync(MainWindow shell)
    {
        try
        {
            await _servicios.GetRequiredService<AuthService>().LogoutAsync();
            shell.Hide();
            MostrarLogin(primerArranque: false);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error cambiando de usuario");
            MessageBox.Show($"No se pudo cambiar de usuario.\n\n{ex.Message}", "POS-500",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Registra los VMs reales de cada módulo en el shell y cablea la
    /// navegación de los formularios (lista ↔ nuevo/editar).
    /// </summary>
    private void ConectarModulos()
    {
        var main = _servicios.GetRequiredService<MainViewModel>();
        var clientes = _servicios.GetRequiredService<ClientesViewModel>();
        var clienteForm = _servicios.GetRequiredService<ClienteFormViewModel>();
        var productos = _servicios.GetRequiredService<ProductosViewModel>();
        var productoForm = _servicios.GetRequiredService<ProductoFormViewModel>();
        var vender = _servicios.GetRequiredService<VenderViewModel>();

        main.RegistrarPagina(Pagina.Vender, vender);
        main.RegistrarPagina(Pagina.Clientes, clientes);
        main.RegistrarPagina(Pagina.Productos, productos);
        main.RegistrarPagina(Pagina.Almacen, _servicios.GetRequiredService<AlmacenViewModel>());
        main.RegistrarPagina(Pagina.Caducidad, _servicios.GetRequiredService<CaducidadViewModel>());
        main.RegistrarPagina(Pagina.Panel, _servicios.GetRequiredService<PanelViewModel>());
        main.RegistrarPagina(Pagina.Reportes, _servicios.GetRequiredService<ReportesViewModel>());
        main.RegistrarPagina(Pagina.Cuadre, _servicios.GetRequiredService<CuadreViewModel>());
        main.RegistrarPagina(Pagina.Usuarios, _servicios.GetRequiredService<UsuariosViewModel>());
        main.RegistrarPagina(Pagina.Configuracion, _servicios.GetRequiredService<ConfiguracionViewModel>());

        // Asistente de Claude ("Chispa"): overlay flotante del shell. Abrir la
        // página de planes usa el navegador del sistema (no empaquetamos nada).
        var asistente = _servicios.GetRequiredService<AsistenteViewModel>();
        asistente.AbrirUrlSolicitado = url =>
        {
            try
            {
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "No se pudo abrir la página de planes de Claude");
            }
        };
        main.Asistente = asistente;

        // Reportar al Técnico: abrir WhatsApp / la carpeta de reportes con el
        // programa que el sistema tenga asociado (fallback sin correo).
        Action<string> abrirConSistema = destino =>
        {
            try
            {
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(destino) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "No se pudo abrir {Destino}", destino);
            }
        };
        _servicios.GetRequiredService<ConfiguracionViewModel>().AbrirUrlSolicitado = abrirConSistema;

        // Apartado OCULTO del desarrollador (solo rol Programador / cuenta "Yu").
        var programador = _servicios.GetRequiredService<ProgramadorViewModel>();
        programador.AbrirUrlSolicitado = abrirConSistema;
        main.RegistrarPagina(Pagina.Programador, programador);

        // Cuadre: el cierre SIEMPRE se previsualiza antes de imprimir
        var cuadre = _servicios.GetRequiredService<CuadreViewModel>();
        cuadre.ImpresionSolicitada += (cierre, productos, tamano) => MostrarCierre(cierre, productos, tamano);

        // Comprobantes: reimprimir usa el MISMO ticket que la venta original
        var comprobantes = _servicios.GetRequiredService<ComprobantesViewModel>();
        main.RegistrarPagina(Pagina.Comprobantes, comprobantes);
        comprobantes.ReimpresionSolicitada += factura => MostrarTicket(factura, esReimpresion: true);

        // Guardar la configuración (ITBIS, cliente en venta, datos del negocio)
        // repercute de inmediato en Vender aunque ya estuviera cargada
        _servicios.GetRequiredService<ConfiguracionNegocioService>().Cambiada +=
            () => _ = vender.RefrescarAsync();

        // Vender → ticket (la venta ya está persistida; imprimir puede fallar sin riesgo)
        vender.VentaRegistrada += resultado => MostrarTicket(resultado, esReimpresion: false);

        // Clientes: lista ↔ formulario
        clientes.NuevoSolicitado += () =>
        {
            clienteForm.PrepararNuevo();
            main.MostrarSubpagina(Pagina.Clientes, clienteForm, "Nuevo cliente");
        };
        clientes.EdicionSolicitada += id => _ = AbrirEdicionAsync(async () =>
        {
            await clienteForm.PrepararEdicionAsync(id);
            main.MostrarSubpagina(Pagina.Clientes, clienteForm, "Editar cliente");
        });
        clienteForm.Guardado += _ => main.VolverA(Pagina.Clientes);
        clienteForm.Cancelado += () => main.VolverA(Pagina.Clientes);

        // Productos: lista ↔ formulario
        productos.NuevoSolicitado += () =>
        {
            productoForm.PrepararNuevo();
            main.MostrarSubpagina(Pagina.Productos, productoForm, "Nuevo producto");
        };
        productos.EdicionSolicitada += id => _ = AbrirEdicionAsync(async () =>
        {
            await productoForm.PrepararEdicionAsync(id);
            main.MostrarSubpagina(Pagina.Productos, productoForm, "Editar producto");
        });
        productoForm.Guardado += _ => main.VolverA(Pagina.Productos);
        productoForm.Cancelado += () => main.VolverA(Pagina.Productos);
    }

    /// <summary>
    /// Genera el ticket y lo imprime. Camino ÚNICO para la venta recién cobrada
    /// y para la reimpresión desde Comprobantes: el papel sale idéntico.
    /// Por defecto imprime directo, sin preguntar (pedido Yuber 2026-07-12);
    /// la vista previa es opcional y actúa de plan B si la impresora falla.
    /// La factura YA está en la base de datos: nada de esto la puede afectar.
    /// </summary>
    private void MostrarTicket(POS500.Models.VentaResultado factura, bool esReimpresion)
    {
        var descripcion = (esReimpresion ? "Reimpresión " : "Ticket ") + factura.NumeroFactura;
        try
        {
            var negocio = _servicios.GetRequiredService<ConfiguracionNegocioService>().Actual;
            var ajustes = _servicios.GetRequiredService<POS500.Common.AjustesLocales>();
            var visual = POS500.Printing.TicketVisualFactory.Crear(
                factura, negocio, POS500.Common.SesionActual.Nombre,
                ajustes.TicketEncabezado, ajustes.TicketPie,
                ajustes.TicketEnCarta
                    ? POS500.Models.TamanoImpresion.Carta
                    : POS500.Models.TamanoImpresion.Ticket80mm);

            // Al reimprimir siempre se muestra la vista previa: el cajero está
            // buscando ese comprobante, no cobrando a un cliente que espera
            if (esReimpresion || ajustes.MostrarVistaPreviaTicket)
            {
                new TicketWindow(visual, descripcion, ajustes.CopiasTicket)
                {
                    Owner = MainWindow
                }.ShowDialog();
                return;
            }

            try
            {
                var resultado = POS500.Printing.ImpresoraTickets.ImprimirDirecto(
                    visual, descripcion, ajustes.CopiasTicket, ajustes.ImpresoraPredeterminada);

                // El ticket se mandó, pero el spooler recibe igual con la
                // impresora apagada o en error: ahí el papel no sale y el
                // cajero tiene que enterarse AHORA (2026-10-01).
                if (resultado.Advertencia is { } aviso)
                {
                    Log.Warning("Impresión con problema ({Descripcion}): {Aviso}", descripcion, aviso);
                    MessageBox.Show(aviso, "POS-500 — Revisa la impresora",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (POS500.Printing.ImpresoraNoDisponibleException exFalta)
            {
                // La impresora elegida en Configuración ya no está. Se dice cuál
                // era —si no, "no reconoce la impresora" y a adivinar— y se abre
                // la vista previa para poder sacar el ticket por otra.
                Log.Warning(exFalta, "Impresora configurada ausente: {Impresora}", exFalta.Nombre);
                MessageBox.Show(
                    exFalta.Message + "\n\nElige otra en Configuración → Impresión y ticket.\n" +
                    "Mientras tanto, se abre la vista previa para que puedas imprimir por otra.",
                    "POS-500 — Impresora no encontrada",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                new TicketWindow(visual, descripcion, ajustes.CopiasTicket)
                {
                    Owner = MainWindow
                }.ShowDialog();
            }
            catch (Exception exImpresion)
            {
                Log.Warning(exImpresion, "Falló la impresión directa de {Descripcion}", descripcion);
                new TicketWindow(visual, descripcion, ajustes.CopiasTicket)
                {
                    Owner = MainWindow
                }.ShowDialog();
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error generando el ticket {Numero}", factura.NumeroFactura);
            MessageBox.Show(
                $"La factura {factura.NumeroFactura} está registrada, pero no se pudo " +
                $"generar el ticket.\n\n{ex.Message}", "POS-500",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// Vista previa imprimible del cierre de caja. A diferencia del ticket de
    /// venta, el cierre SIEMPRE se muestra antes de imprimir (pedido de Yuber)
    /// y respeta el tamaño de papel elegido (80mm o carta).
    /// </summary>
    private void MostrarCierre(POS500.Models.CuadreGeneral cierre,
        IReadOnlyList<POS500.Models.ProductoRanking> productos, POS500.Models.TamanoImpresion tamano)
    {
        try
        {
            var negocio = _servicios.GetRequiredService<ConfiguracionNegocioService>().Actual;
            var visual = POS500.Printing.CierreVisualFactory.Crear(
                cierre, negocio, POS500.Common.SesionActual.Nombre, tamano, productos);

            new VistaPreviaWindow(visual,
                $"Cierre de caja — {cierre.Fecha:dd/MM/yyyy}",
                $"Cierre {cierre.Fecha:yyyy-MM-dd}")
            {
                Owner = MainWindow
            }.ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error generando el cierre de caja");
            MessageBox.Show($"No se pudo generar el cierre.\n\n{ex.Message}", "POS-500",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>Envuelve la apertura async de un formulario para que un error no tumbe la app.</summary>
    private async Task AbrirEdicionAsync(Func<Task> abrir)
    {
        try
        {
            await abrir();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "No se pudo abrir el formulario de edición");
            MessageBox.Show(ex.Message, "POS-500", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Diagnóstico previo al login. Los MessageBox van directo aquí (bootstrap,
    /// capa UI, aún no hay ventanas): IDialogService es para los ViewModels.
    /// Devuelve false cuando la app no debe continuar.
    /// </summary>
    private async Task<bool> PrepararBaseDatosAsync()
    {
        const string titulo = "POS-500";
        try
        {
            var verificador = _servicios.GetRequiredService<VerificadorBaseDatos>();
            switch (await verificador.VerificarAsync())
            {
                case EstadoBaseDatos.Lista:
                    // La base está, pero puede ser de una versión anterior de
                    // POS-500: se le agregan las columnas que le falten antes
                    // de que nadie las consulte.
                    if (await verificador.ActualizarEsquemaAsync() is { } motivo)
                    {
                        Log.Error("No se pudo poner al día la base de datos: {Motivo}", motivo);
                        MessageBox.Show(
                            "La base de datos quedó de una versión anterior de POS-500 y no se " +
                            "pudo actualizar:\n\n" + motivo + "\n\n" +
                            "Tus datos están intactos. Ejecuta scripts\\db\\005_comision_vendedor.sql " +
                            "como root y vuelve a abrir POS-500.",
                            titulo, MessageBoxButton.OK, MessageBoxImage.Error);
                        return false;
                    }

                    // Avisos que no justifican cerrar la app (hoy: la cuenta de
                    // rescate del desarrollador que no se pudo sembrar).
                    if (verificador.AvisoUltimaActualizacion is { } aviso)
                        Log.Warning("Puesta al día de la base: {Aviso}", aviso);

                    return true;

                case EstadoBaseDatos.FaltaBaseDatos:
                    var crear = MessageBox.Show(
                        "La base de datos de POS-500 todavía no existe en este equipo.\n\n" +
                        "¿Quieres crearla ahora? Toma solo unos segundos y no afecta nada más del sistema.",
                        titulo + " — Primer arranque",
                        MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
                    if (!crear)
                        return false;

                    await verificador.CrearEsquemaAsync();
                    // El esquema recién creado no pasa por la puesta al día, y
                    // ahí es donde se siembra la cuenta de rescate: sin esta
                    // llamada, una instalación nueva se quedaría sin ella hasta
                    // el segundo arranque.
                    await verificador.ActualizarEsquemaAsync();
                    if (verificador.AvisoUltimaActualizacion is { } avisoSiembra)
                        Log.Warning("Puesta al día tras crear la base: {Aviso}", avisoSiembra);
                    Log.Information("Base de datos creada automáticamente en el primer arranque");
                    MessageBox.Show(
                        "Base de datos creada correctamente. ¡Todo listo para empezar!",
                        titulo, MessageBoxButton.OK, MessageBoxImage.Information);
                    return true;

                case EstadoBaseDatos.CredencialesInvalidas:
                    MessageBox.Show(
                        "MySQL rechazó el usuario o la contraseña configurados.\n\n" +
                        "Revisa la cadena de conexión en POS500.App.dll.config.",
                        titulo, MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;

                default: // SinServidor
                    MessageBox.Show(
                        "No se pudo conectar con MySQL.\n\n" +
                        "Verifica que el servicio MySQL80 esté en ejecución " +
                        "(services.msc → MySQL80 → Iniciar) y vuelve a abrir POS-500.",
                        titulo, MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Fallo preparando la base de datos al arrancar");
            MessageBox.Show(
                "No se pudo preparar la base de datos:\n\n" + ex.Message + "\n\n" +
                "Si el usuario configurado no tiene permisos para crear bases de datos, " +
                "ejecuta scripts\\db\\001_create_schema.sql y 002_seed_data.sql como root.",
                titulo, MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Cierre de sesión de respaldo si el usuario cerró la ventana sin logout
        try
        {
            var auth = _servicios.GetService<AuthService>();
            auth?.LogoutAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "No se pudo registrar el logout al salir");
        }

        Log.Information("POS-500 finalizado");
        Log.CloseAndFlush();
        _servicios.Dispose();
        base.OnExit(e);
    }

    private static void ConfigurarSerilog()
    {
        var carpetaLogs = Path.Combine(AppContext.BaseDirectory, "logs");
        Directory.CreateDirectory(carpetaLogs);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(carpetaLogs, "pos500-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30)
            .CreateLogger();
    }

    private static ServiceProvider ConfigurarServicios()
    {
        var servicios = new ServiceCollection();

        // Data
        servicios.AddSingleton<ConexionFactory>();
        servicios.AddSingleton<VerificadorBaseDatos>();
        servicios.AddSingleton<UsuarioRepository>();
        servicios.AddSingleton<SesionRepository>();
        servicios.AddSingleton<AuditoriaRepository>();
        servicios.AddSingleton<ClienteRepository>();
        servicios.AddSingleton<ProductoRepository>();
        servicios.AddSingleton<FacturaRepository>();
        servicios.AddSingleton<ConfiguracionNegocioRepository>();
        servicios.AddSingleton<CuadreRepository>();
        servicios.AddSingleton<AnaliticaRepository>();
        servicios.AddSingleton<ExportacionRepository>();
        servicios.AddSingleton<RescateRepository>();
        servicios.AddSingleton<ReporteBugRepository>();

        // Services
        servicios.AddSingleton<AuditoriaService>();
        servicios.AddSingleton<AuthService>();
        servicios.AddSingleton<ClienteService>();
        servicios.AddSingleton<ProductoService>();
        servicios.AddSingleton<ConfiguracionNegocioService>();
        servicios.AddSingleton<VentaService>();
        servicios.AddSingleton<FacturaService>();
        servicios.AddSingleton<CuadreService>();
        servicios.AddSingleton<AnaliticaService>();
        servicios.AddSingleton<ExportacionService>();
        servicios.AddSingleton<EmailService>();
        servicios.AddSingleton<RecordatorioCaducidadService>();
        servicios.AddSingleton<MetadatosSoftwareService>();
        servicios.AddSingleton<ReporteBugService>();
        // "Aumentar inteligencia" (capa opcional/online). RegistroHerramientas
        // envuelve Services que ya validan permisos; AsistenteClaudeService habla
        // con la API de Claude. Sin key/activación no hacen nada.
        servicios.AddSingleton<POS500.Services.IA.RegistroHerramientas>();
        servicios.AddSingleton<POS500.Services.IA.AsistenteClaudeService>();
        // Asistente OFFLINE (guión embebido): respaldo de Chispa cuando no hay
        // inteligencia activada o no hay internet. El POS nunca se queda sin ayuda.
        servicios.AddSingleton<POS500.Services.Asistente.AsistenteService>();
        servicios.AddSingleton(sp =>
            new RespaldoService(sp.GetRequiredService<ConexionFactory>().CadenaConexion));
        servicios.AddSingleton<CierreAutomatico>();
        servicios.AddSingleton<UsuarioService>();
        servicios.AddSingleton<RescateService>();
        servicios.AddSingleton(POS500.Common.AjustesLocales.Cargar());
        servicios.AddSingleton<POS500.Common.IDialogService, DialogService>();

        // ViewModels
        servicios.AddTransient<LoginViewModel>();   // nueva en cada login (cambio de usuario)
        servicios.AddTransient<RescateViewModel>();
        servicios.AddSingleton<MainViewModel>();
        servicios.AddSingleton<ClientesViewModel>();
        servicios.AddSingleton<ClienteFormViewModel>();
        servicios.AddSingleton<ProductosViewModel>();
        servicios.AddSingleton<ProductoFormViewModel>();
        servicios.AddSingleton<AlmacenViewModel>();
        servicios.AddSingleton<CaducidadViewModel>();
        servicios.AddSingleton<VenderViewModel>();
        servicios.AddSingleton<ComprobantesViewModel>();
        servicios.AddSingleton<CuadreViewModel>();
        servicios.AddSingleton<PanelViewModel>();
        servicios.AddSingleton<ReportesViewModel>();
        servicios.AddSingleton<UsuariosViewModel>();
        servicios.AddSingleton<ConfiguracionViewModel>();
        servicios.AddSingleton<ProgramadorViewModel>();
        servicios.AddSingleton<AsistenteViewModel>();

        // Views
        servicios.AddTransient<LoginWindow>();      // una ventana cerrada no se reabre
        servicios.AddTransient<RescateWindow>();
        // El login la abre bajo demanda (Ctrl+Alt+R): con la fábrica no hace
        // falta que la capa de Views conozca el contenedor.
        servicios.AddSingleton<Func<RescateWindow>>(sp => sp.GetRequiredService<RescateWindow>);
        servicios.AddSingleton<MainWindow>();

        return servicios.BuildServiceProvider();
    }
}
