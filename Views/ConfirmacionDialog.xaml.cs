using System.Windows.Controls;

namespace ResidenciaMantenimiento.Views
{
    public partial class ConfirmacionDialog : UserControl
    {
        public string Mensaje { get; set; }= string.Empty;

        public ConfirmacionDialog()
        {
            InitializeComponent();
            DataContext = this;
        }
    }
}