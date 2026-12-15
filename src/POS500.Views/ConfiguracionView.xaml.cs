using System.Windows.Navigation;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using POS500.Common;
using POS500.ViewModels;

namespace POS500.Views;

/// <summary>
/// Code-behind de SOLO UI: los diálogos de archivo/carpeta (elegir dónde
/// guardar el respaldo o el Excel). La lógica vive en el ViewModel.
/// </summary>
public partial class ConfiguracionView : UserControl
{
    public ConfiguracionView() => InitializeComponent();

    private ConfiguracionViewModel? Vm => DataContext as ConfiguracionViewModel;

    /// <summary>
    /// Imprime una página de prueba por el MISMO camino que un ticket real
    /// (misma impresora, mismo ancho de 80 mm, mismo PrintVisual). Probar desde
    /// el Bloc de notas no sirve: usa otra impresora y otro tamaño de papel.
    /// </summary>
    private void BotonProbarImpresion_Click(object sender, RoutedEventArgs e)
    {
        if (Vm is null) return;

        var impresora = Vm.ImpresoraSeleccionada;
        try
        {
            var visual = POS500.Printing.TicketVisualFactory.CrearPrueba(
                Vm.NombreNegocio, impresora);

            var resultado = POS500.Printing.ImpresoraTickets.ImprimirDirecto(
                visual, "POS-500 — Prueba de impresión", copias: 1,
                nombreImpresora: impresora);

            if (resultado.Advertencia is { } aviso)
                MessageBox.Show(aviso, "POS-500 — Revisa la impresora",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            else
                MessageBox.Show(
                    "La prueba se envió. Si no sale el papel en unos segundos, el problema está " +
                    "en la impresora o en su conexión, no en POS-500.",
                    "POS-500", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (POS500.Printing.ImpresoraNoDisponibleException ex)
        {
            MessageBox.Show(ex.Message + "\n\nElige otra en la lista de arriba.",
                "POS-500 — Impresora no encontrada", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Falló la prueba de impresión en {Impresora}", impresora);
            MessageBox.Show($"No se pudo imprimir la prueba.\n\n{ex.Message}",
                "POS-500", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            // El estado pudo cambiar con el intento (trabajos en cola, error).
            Vm.RefrescarImpresorasCommand.Execute(null);
        }
    }

    /// <summary>
    /// Abre la cola de Windows de esa impresora. Es donde se ven —y se
    /// cancelan— los tickets atascados cuando la impresora estuvo en error.
    /// </summary>
    private void BotonVerCola_Click(object sender, RoutedEventArgs e)
    {
        if (Vm is null) return;

        var estado = POS500.Common.Impresoras.Consultar(Vm.ImpresoraSeleccionada);
        try
        {
            // rundll32 es la forma soportada de abrir la cola de UNA impresora;
            // "control printers" abriría la lista entera y hay que buscarla.
            Process.Start(new ProcessStartInfo
            {
                FileName = "rundll32.exe",
                Arguments = $"printui.dll,PrintUIEntry /o /n \"{estado.Nombre}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "No se pudo abrir la cola de {Impresora}", estado.Nombre);
            MessageBox.Show(
                "No se pudo abrir la cola. Puedes verla en Windows: Configuración → " +
                "Bluetooth y dispositivos → Impresoras y escáneres.",
                "POS-500", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private async void BotonRespaldar_Click(object sender, RoutedEventArgs e)
    {
        if (Vm is null) return;

        var dialogo = new SaveFileDialog
        {
            Title = "Guardar respaldo de la base de datos",
            Filter = "Respaldo SQL (*.sql)|*.sql",
            FileName = $"POS500_Respaldo_{FechaNegocio.Hoy:yyyy-MM-dd}.sql"
        };
        if (dialogo.ShowDialog() == true)
            await Vm.RespaldarAsync(dialogo.FileName);
    }

    private async void BotonRestaurar_Click(object sender, RoutedEventArgs e)
    {
        if (Vm is null) return;

        var dialogo = new OpenFileDialog
        {
            Title = "Elegir el archivo de respaldo a restaurar",
            Filter = "Respaldo SQL (*.sql)|*.sql"
        };
        if (dialogo.ShowDialog() == true)
            await Vm.RestaurarAsync(dialogo.FileName);
    }

    private async void BotonExportar_Click(object sender, RoutedEventArgs e)
    {
        if (Vm is null) return;

        var dialogo = new SaveFileDialog
        {
            Title = "Exportar todos los datos a Excel",
            Filter = "Libro de Excel (*.xlsx)|*.xlsx",
            FileName = $"POS500_Export_{FechaNegocio.Hoy:yyyy-MM-dd}.xlsx"
        };
        if (dialogo.ShowDialog() == true)
            await Vm.ExportarAhoraAsync(dialogo.FileName);
    }

    private void BotonCarpeta_Click(object sender, RoutedEventArgs e)
    {
        if (Vm is null) return;

        var dialogo = new OpenFolderDialog
        {
            Title = "Carpeta donde guardar las exportaciones automáticas"
        };
        if (dialogo.ShowDialog() == true)
            Vm.EstablecerCarpetaExport(dialogo.FolderName);
    }

    /// <summary>
    /// La PasswordBox no se puede bindear (WPF no expone Password como
    /// DependencyProperty, a propósito): la View se la pasa al ViewModel.
    /// </summary>
    private void CampoGmailPassword_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ConfiguracionViewModel vm)
            vm.EstablecerAppPassword(CampoGmailPassword.Password);
    }

    /// <summary>
    /// La API key de Claude tampoco se puede bindear (PasswordBox). Se deposita
    /// en el ViewModel sin persistir todavía: "Probar y activar" la valida y,
    /// si pasa, la guarda cifrada.
    /// </summary>
    private void CampoApiKey_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ConfiguracionViewModel vm)
            vm.ApiKeyClaude = CampoApiKey.Password;
    }

    /// <summary>Abre el link de las contraseñas de aplicación en el navegador.</summary>
    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            e.Handled = true;
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "No se pudo abrir {Uri}", e.Uri);
        }
    }
}
