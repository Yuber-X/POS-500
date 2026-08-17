using System.Windows;

namespace POS500.Common.Converters;

/// <summary>
/// Puente para llegar al DataContext desde una columna de DataGrid.
///
/// Las <c>DataGridColumn</c> NO están en el árbol visual, así que no heredan el
/// DataContext: un <c>{Binding MostrarComision}</c> dentro de una columna se
/// resuelve contra nada y falla en silencio. Se declara este proxy en los
/// recursos de la vista (que sí ve el DataContext) y la columna lo usa como
/// <c>Source</c> explícito:
///
/// <code>
/// &lt;UserControl.Resources&gt;
///   &lt;conv:BindingProxy x:Key="Proxy" Datos="{Binding}" /&gt;
/// &lt;/UserControl.Resources&gt;
/// ...
/// Visibility="{Binding Datos.MostrarComision, Source={StaticResource Proxy}, ...}"
/// </code>
///
/// Hereda de <see cref="Freezable"/> —y no de DependencyObject a secas— porque
/// Freezable es lo único que WPF propaga por el árbol de recursos llevándose el
/// DataContext consigo. Es el patrón estándar para este caso.
/// </summary>
public class BindingProxy : Freezable
{
    public static readonly DependencyProperty DatosProperty =
        DependencyProperty.Register(nameof(Datos), typeof(object), typeof(BindingProxy),
            new UIPropertyMetadata(null));

    public object? Datos
    {
        get => GetValue(DatosProperty);
        set => SetValue(DatosProperty, value);
    }

    protected override Freezable CreateInstanceCore() => new BindingProxy();
}
