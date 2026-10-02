using System.Windows;
using System.Windows.Input;
using POS500.ViewModels;

namespace POS500.Views;

/// <summary>
/// Code-behind con SOLO lógica de UI: pasar el Password al ViewModel
/// (WPF no permite binding de PasswordBox) y ajustar textos del modo wizard.
/// </summary>
public partial class LoginWindow : Window
{
    private readonly LoginViewModel _vm;
    private readonly Func<RescateWindow> _rescate;

    public LoginWindow(LoginViewModel vm, Func<RescateWindow> rescate)
    {
        InitializeComponent();
        _vm = vm;
        _rescate = rescate;
        DataContext = vm;
        EtiquetaVersion.Text = POS500.Common.AppInfo.VersionParaMostrar;

        // Ctrl+Alt+R abre el rescate del desarrollador (006). No hay botón que
        // lleve hasta ahí: el cliente no tiene por qué encontrarlo de casualidad,
        // y de todas formas sin el código no se puede hacer nada.
        InputBindings.Add(new KeyBinding(
            new RescateCommand(AbrirRescate), Key.R, ModifierKeys.Control | ModifierKeys.Alt));
        Loaded += async (_, _) =>
        {
            // Defensa: una excepción sin capturar en un handler async void
            // tumba la app entera (pasaba si la BD desaparecía tras el arranque)
            try
            {
                await _vm.InicializarAsync();
            }
            catch (Exception ex)
            {
                Serilog.Log.Error(ex, "No se pudo verificar la cuenta inicial al cargar el login");
                _vm.MensajeError = "No se pudo conectar con la base de datos.";
            }
            if (_vm.EsWizardInicial)
            {
                TituloContexto.Text = "Crea tu cuenta para empezar";
                BotonAccion.Content = "Crear cuenta";
            }
            CajaUsuario.Focus();
        };
    }

    private void AbrirRescate()
    {
        var ventana = _rescate();
        ventana.Owner = this;
        ventana.ShowDialog();

        // Si se volvió a cero, lo más limpio es arrancar de nuevo: el wizard, la
        // configuración del negocio y los permisos se releen al abrir.
        if (ventana.HuboReinicio)
            Application.Current.Shutdown();
    }

    private async void BotonAccion_Click(object sender, RoutedEventArgs e) => await EjecutarAccionAsync();

    private async void CajaPassword_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !_vm.EsWizardInicial)
            await EjecutarAccionAsync();
    }

    private async Task EjecutarAccionAsync()
    {
        if (_vm.EsWizardInicial)
            await _vm.CrearCuentaInicialAsync(CajaPassword.Password, CajaConfirmacion.Password);
        else
            await _vm.IntentarLoginAsync(CajaPassword.Password);
    }
}

/// <summary>
/// Comando mínimo para colgar el atajo de teclado. No se usa RelayCommand acá
/// porque la capa de Views no referencia al toolkit de MVVM.
/// </summary>
internal sealed class RescateCommand : System.Windows.Input.ICommand
{
    private readonly Action _accion;

    public RescateCommand(Action accion) => _accion = accion;

    /// <summary>
    /// Se delega en CommandManager: sin accesores, el compilador avisa que el
    /// evento nunca se usa (CS0067) y el proyecto compila sin warnings.
    /// </summary>
    public event EventHandler? CanExecuteChanged
    {
        add => System.Windows.Input.CommandManager.RequerySuggested += value;
        remove => System.Windows.Input.CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => _accion();
}
