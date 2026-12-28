using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Services;
using ResidenciaMantenimiento.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace ResidenciaMantenimiento
{
    public partial class MainWindow : Window
    {
        private SyncServerService _syncService;
        private DatabaseService _db;

        public MainWindow()
        {
            // 🆕 MEJORA: InitializeComponent PRIMERO (evita que el XAML
            // sobrescriba DataContext si tiene un Binding declarado)
            InitializeComponent();

            if (this.DataContext == null)
            {
                this.DataContext = ((App)Application.Current).MainVM;
            }

            _db = App.Database;
            _syncService = App.SyncServer!;   // ✅ reutiliza el que ya está arrancado

            System.Diagnostics.Debug.WriteLine(
      "[MainWindow] DataContext = " + (this.DataContext?.GetType().Name ?? "NULL"));
        }


        private void ActualizarPanelDebug()
        {
            var mensajes = RotatingFileLogger.Instance.Mensajes;
            DebugLogTextBox.Text = string.Join(Environment.NewLine, mensajes);
        }



        private void BtnDebug_Click(object sender, RoutedEventArgs e)
        {
            PanelDebug.Visibility = PanelDebug.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            if (PanelDebug.Visibility == Visibility.Visible)
                ActualizarPanelDebug();
        }
        private void LimpiarDebug_Click(object sender, RoutedEventArgs e)
        {
            DebugLogTextBox.Clear();
        }

        private void CerrarDebug_Click(object sender, RoutedEventArgs e)
        {
            PanelDebug.Visibility = Visibility.Collapsed;
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            // 🆕 BUG FIX: preguntar PRIMERO; si el usuario cancela, NO detener el servidor
            if (ResidenciaMantenimiento.Services.SessionService.UsuarioActual != null)
            {
                var result = MessageBox.Show("¿Está seguro de que desea salir del sistema?",
                    "Confirmación", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (result == MessageBoxResult.No)
                {
                    e.Cancel = true;
                    return;   // ← 🆕 IMPORTANTE: no detener el servidor si cancela
                }
            }

            // Solo si va a cerrar de verdad
            _syncService?.Stop();
        }
    }
}