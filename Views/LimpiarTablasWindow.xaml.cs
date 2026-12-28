using System.Windows;
using ResidenciaMantenimiento.ViewModels;

namespace ResidenciaMantenimiento.Views
{
    public partial class LimpiarTablasWindow : Window
    {
        public LimpiarTablasWindow()
        {
            InitializeComponent();
            DataContext = new LimpiarTablasViewModel(this);
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}