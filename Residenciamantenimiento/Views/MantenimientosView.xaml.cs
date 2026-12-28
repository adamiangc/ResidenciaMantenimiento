using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ResidenciaMantenimiento.Views
{
    public partial class MantenimientosView : UserControl
    {
        public MantenimientosView()
        {
            InitializeComponent();
        }

        // Scroll automático al cargar. Diferimos con BeginInvoke a prioridad Loaded
        // para asegurarnos de que el DataGrid ya ha generado sus filas.
        private void DataGrid_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is not DataGrid dg) return;

            System.Diagnostics.Debug.WriteLine(
      $"[MANT-LOADED] Items={dg.Items.Count}, " +
      $"SelectedItem={(dg.SelectedItem as Models.Mantenimiento)?.Id.ToString() ?? "null"}, " +
      $"VM.Selected={(DataContext as ViewModels.MantenimientosViewModel)?.MantenimientoSeleccionado?.Id.ToString() ?? "null"}");



            dg.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (dg.SelectedItem != null)
                {
                    dg.UpdateLayout();
                    dg.ScrollIntoView(dg.SelectedItem);
                }
            }), DispatcherPriority.Loaded);
        }

        // Scroll cuando cambia la selección
        private void DataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is not DataGrid dg || dg.SelectedItem == null) return;

            dg.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (dg.SelectedItem != null)
                    dg.ScrollIntoView(dg.SelectedItem);
            }), DispatcherPriority.Loaded);
        }
    }
}