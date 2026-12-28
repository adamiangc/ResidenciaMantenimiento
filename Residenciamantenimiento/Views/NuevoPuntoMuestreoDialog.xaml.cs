using System.Windows;

namespace ResidenciaMantenimiento.Views
{
    public partial class NuevoPuntoMuestreoDialog : Window
    {
        public string NombrePunto { get; private set; } = "";

        public NuevoPuntoMuestreoDialog(string nombreInicial = "")
        {
            InitializeComponent();
            txtNombre.Text = nombreInicial;
            txtNombre.SelectAll();
            txtNombre.Focus();
        }

        private void Aceptar_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(txtNombre.Text))
            {
                NombrePunto = txtNombre.Text.Trim();
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show("El nombre no puede estar vacío.", "Validación",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Cancelar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}