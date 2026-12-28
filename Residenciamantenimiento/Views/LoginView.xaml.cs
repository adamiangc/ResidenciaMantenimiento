using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ResidenciaMantenimiento.ViewModels;

namespace ResidenciaMantenimiento.Views
{
    public partial class LoginView : Window
    {
        public LoginView()
        {
            InitializeComponent();

            this.Loaded += (s, e) => TxtUsuario.Focus();
        }

        private void HeaderBorder_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                this.DragMove();
        }

        private void TxtPassword_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is LoginViewModel vm)
                vm.Password = ((PasswordBox)sender).Password;
        }

        private void TxtConfirmarPassword_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is LoginViewModel vm)
                vm.ConfirmarPassword = ((PasswordBox)sender).Password;
        }

        private void BtnMinimizar_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }
    }
}