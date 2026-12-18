using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using POS500.Services;
using POS500.ViewModels;

namespace POS500.App;

public partial class MainWindow : Window
{
    private readonly AuthService _auth;

    /// <summary>
    /// Cambio rápido de usuario (pedido Yuber 2026-07-12): el turno cambia y el
    /// nuevo cajero entra sin cerrar la aplicación. La App lo maneja: cierra la
    /// sesión actual y pide credenciales de nuevo.
    /// </summary>
    public event Action? CambiarUsuarioSolicitado;

    public MainWindow(MainViewModel vm, AuthService auth)
    {
        InitializeComponent();
        DataContext = vm;
        _auth = auth;
    }

    /// <summary>Tamaño de texto Pequeño/Mediano/Grande (Configuración → Apariencia).</summary>
    public void AplicarEscala(double factor) =>
        Raiz.LayoutTransform = factor == 1.0 ? null : new ScaleTransform(factor, factor);

    private void BotonCambiarUsuario_Click(object sender, RoutedEventArgs e) =>
        CambiarUsuarioSolicitado?.Invoke();

    private async void BotonSalir_Click(object sender, RoutedEventArgs e)
    {
        await _auth.LogoutAsync();
        Application.Current.Shutdown();
    }

    // ----------------------------------------------------------------------
    // Ventana sin barra de título (WindowStyle="None"): se quitaron los tres
    // botones del sistema (minimizar, maximizar/restaurar y cerrar). El control
    // de la app queda en los botones del sidebar: "Cerrar sesión" y "Cambiar
    // usuario" (pedido Yuber 2026-12-17).
    //
    // Al no tener marco, una ventana maximizada en WPF tapa la barra de tareas y
    // recorta unos píxeles del borde (bug conocido). Interceptamos
    // WM_GETMINMAXINFO para que se maximice al ÁREA DE TRABAJO del monitor donde
    // esté (respeta la barra de tareas y no recorta), funcione en el monitor de
    // la laptop o en el externo.
    // ----------------------------------------------------------------------

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(VentanaProc);
    }

    private const int WmGetMinMaxInfo = 0x0024;
    private const int MonitorDefaultToNearest = 0x00000002;

    private static IntPtr VentanaProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmGetMinMaxInfo)
        {
            AjustarMaximizadoAlAreaDeTrabajo(hwnd, lParam);
            handled = true;
        }
        return IntPtr.Zero;
    }

    private static void AjustarMaximizadoAlAreaDeTrabajo(IntPtr hwnd, IntPtr lParam)
    {
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return;

        var info = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
        if (!GetMonitorInfo(monitor, ref info)) return;

        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
        var trabajo = info.rcWork;      // área sin la barra de tareas
        var pantalla = info.rcMonitor;  // monitor completo

        // Posición y tamaño relativos al monitor donde está la ventana.
        mmi.ptMaxPosition.x = trabajo.left - pantalla.left;
        mmi.ptMaxPosition.y = trabajo.top - pantalla.top;
        mmi.ptMaxSize.x = trabajo.right - trabajo.left;
        mmi.ptMaxSize.y = trabajo.bottom - trabajo.top;

        Marshal.StructureToPtr(mmi, lParam, true);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
    }
}
