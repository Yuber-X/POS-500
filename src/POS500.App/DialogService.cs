using System.Windows;
using POS500.Common;

namespace POS500.App;

/// <summary>
/// Implementación WPF de IDialogService. Los ViewModels dependen solo de la
/// interfaz (testeable); el MessageBox vive únicamente aquí, en la capa de UI.
/// </summary>
public class DialogService : IDialogService
{
    public bool Confirmar(string titulo, string mensaje)
    {
        var duena = Propietaria();
        var resultado = duena is null
            ? MessageBox.Show(mensaje, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question)
            : MessageBox.Show(duena, mensaje, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question);
        return resultado == MessageBoxResult.Yes;
    }

    public void Informar(string titulo, string mensaje)
    {
        var duena = Propietaria();
        if (duena is null)
            MessageBox.Show(mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Information);
        else
            MessageBox.Show(duena, mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public void MostrarError(string titulo, string mensaje)
    {
        var duena = Propietaria();
        if (duena is null)
            MessageBox.Show(mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Error);
        else
            MessageBox.Show(duena, mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Error);
    }

    public string? PedirTexto(string titulo, string mensaje, string textoInicial = "")
    {
        var ventana = new POS500.Views.PedirTextoWindow(titulo, mensaje, textoInicial);
        if (Propietaria() is { } duena)
            ventana.Owner = duena;
        return ventana.ShowDialog() == true ? ventana.Resultado : null;
    }

    /// <summary>
    /// La ventana que va a ser dueña del diálogo, o null si todavía no hay
    /// ninguna.
    ///
    /// OJO CON EL NULL: antes esto devolvía <c>MainWindow</c> a secas, y
    /// MainWindow recién se asigna cuando se abre el shell. Cualquier diálogo
    /// pedido ANTES de entrar —el rescate del desarrollador, que vive en el
    /// login— tiraba ArgumentNullException dentro de MessageBox. Por eso se
    /// busca además la ventana activa y, si no hay ninguna, se usa la
    /// sobrecarga sin dueña.
    /// </summary>
    private static Window? Propietaria() =>
        Application.Current?.MainWindow
        ?? Application.Current?.Windows.OfType<Window>().FirstOrDefault(v => v.IsActive);
}
