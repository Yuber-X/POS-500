using System.Windows;
using System.Windows.Input;
using POS500.ViewModels;

namespace POS500.Views;

/// <summary>
/// Ventana de rescate (006). Se abre desde el login con Ctrl+Alt+R; no hay
/// ningún botón que lleve hasta acá a propósito.
///
/// Code-behind con SOLO lógica de UI: el Enter del código y cerrar la ventana.
/// </summary>
public partial class RescateWindow : Window
{
    private readonly RescateViewModel _vm;

    /// <summary>True si se reinició: el login tiene que volver a arrancar.</summary>
    public bool HuboReinicio { get; private set; }

    public RescateWindow(RescateViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        _vm.ReinicioHecho += () =>
        {
            HuboReinicio = true;
            Close();
        };

        Loaded += (_, _) => CajaCodigo.Focus();
    }

    private void CajaCodigo_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm.ValidarCommand.CanExecute(null))
            _vm.ValidarCommand.Execute(null);
    }

    private void BotonCerrar_Click(object sender, RoutedEventArgs e) => Close();
}
