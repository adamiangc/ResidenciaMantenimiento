using System;
using System.Windows;

namespace ResidenciaMantenimiento.Views
{
    public partial class NotificationWindow : Window
    {
        public NotificationWindow(string titulo, string detalle)
        {
            InitializeComponent();
            TxtTitulo.Text = titulo;
            TxtDetalle.Text = detalle;
            // Eliminado el temporizador de auto-cierre. Ahora la notificación esperará hasta que el usuario la cierre.
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // Posicionar la ventana en la esquina inferior derecha
            var desktopWorkingArea = SystemParameters.WorkArea;
            this.Left = desktopWorkingArea.Right - this.Width - 20;
            this.Top = desktopWorkingArea.Bottom - this.Height - 20;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            Close();
        }
    }
}
