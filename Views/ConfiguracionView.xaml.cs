using System;
using System.Windows;
using System.Windows.Controls;
using ResidenciaMantenimiento.ViewModels;

namespace ResidenciaMantenimiento.Views
{
    public partial class ConfiguracionView : UserControl
    {
        public ConfiguracionView()
        {
            InitializeComponent();

            this.DataContextChanged += (s, e) =>
            {
                if (DataContext is ConfiguracionViewModel vm)
                    vm.OnLimpiarPasswordBoxes = LimpiarControlesFisicos;
            };
        }

        private void PasswordActual_Changed(object sender, RoutedEventArgs e)
        {
            if (DataContext is ConfiguracionViewModel vm)
                vm.PasswordActual = ((PasswordBox)sender).Password;
        }

        private void PasswordNueva_Changed(object sender, RoutedEventArgs e)
        {
            if (DataContext is ConfiguracionViewModel vm)
                vm.PasswordNueva = ((PasswordBox)sender).Password;
        }

        private void PasswordConfirmar_Changed(object sender, RoutedEventArgs e)
        {
            if (DataContext is ConfiguracionViewModel vm)
                vm.ConfirmarPassword = ((PasswordBox)sender).Password;
        }

        private void PasswordRegistro_Changed(object sender, RoutedEventArgs e)
        {
            if (DataContext is ConfiguracionViewModel vm)
                vm.NuevaPasswordAdmin = ((PasswordBox)sender).Password;
        }

        private void PasswordConfirmarRegistro_Changed(object sender, RoutedEventArgs e)
        {
            if (DataContext is ConfiguracionViewModel vm)
                vm.ConfirmarNuevaPassword = ((PasswordBox)sender).Password;
        }

        public void LimpiarControlesFisicos()
        {
            TxtActual.Password = string.Empty;
            TxtNueva.Password = string.Empty;
            TxtConfirmar.Password = string.Empty;

            if (TxtPasswordRegistro != null)
                TxtPasswordRegistro.Password = string.Empty;

            if (TxtConfirmarPasswordRegistro != null)
                TxtConfirmarPasswordRegistro.Password = string.Empty;
        }
    }
}