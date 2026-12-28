using System.Windows.Controls;
using ResidenciaMantenimiento.ViewModels;

namespace ResidenciaMantenimiento.Views
{
    public partial class ControlSeguridadView : UserControl
    {
        public ControlSeguridadView()
        {
            InitializeComponent();
            DataContext = new ControlSeguridadViewModel();
        }
    }
}