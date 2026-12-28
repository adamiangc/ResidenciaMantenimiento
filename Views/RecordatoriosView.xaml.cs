using System.Windows.Controls;

namespace ResidenciaMantenimiento.Views
{
    public partial class RecordatoriosView : UserControl
    {


        public RecordatoriosView()
        {
            InitializeComponent();
        }

        private void ItemsControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is ItemsControl ic && DataContext is ViewModels.RecordatoriosViewModel vm && vm.RecordatorioSeleccionado != null)
            {
                var container = ic.ItemContainerGenerator.ContainerFromItem(vm.RecordatorioSeleccionado) as FrameworkElement;
                if (container != null)
                {
                    container.BringIntoView();
                }
            }
        }

        private void ListBox_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is ListBox lb && DataContext is ViewModels.RecordatoriosViewModel vm && vm.RecordatorioSeleccionado != null)
            {
                lb.ScrollIntoView(vm.RecordatorioSeleccionado);
            }
        }
    }
}