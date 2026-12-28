using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.ViewModels;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace ResidenciaMantenimiento.Views
{
    public partial class InventarioView : UserControl
    {
        public InventarioView()
        {
            InitializeComponent();
        }

        // Este método causaba errores porque buscaba "RepuestosItemsControl" y "Repuestos"
        private void BuscarInventario_TextChanged(object sender, TextChangedEventArgs e)
        {
            var viewModel = DataContext as InventarioViewModel;
            if (viewModel == null) return;

            var textoBusqueda = ((TextBox)sender).Text.ToLower();

            // Usamos ListaRepuestos que es la propiedad del ViewModel
            var listaCompleta = viewModel.ListaRepuestos;

            if (string.IsNullOrWhiteSpace(textoBusqueda))
            {
                // En lugar de asignar al control, dejamos que el DataGrid use el binding original
                // Si quieres filtrar de verdad en MVVM, lo ideal es una propiedad Filtrada en el VM,
                // pero para limpiar el error rápido, simplemente refrescamos la vista:
                ICollectionView view = CollectionViewSource.GetDefaultView(viewModel.ListaRepuestos);
                view.Filter = null;
            }
            else
            {
                ICollectionView view = CollectionViewSource.GetDefaultView(viewModel.ListaRepuestos);
                view.Filter = item =>
                {
                    if (item is not Repuesto repuesto) return false;
                    return (repuesto.Codigo?.ToLower().Contains(textoBusqueda) ?? false) ||
                           (repuesto.Nombre?.ToLower().Contains(textoBusqueda) ?? false);
                };
            }
        }

        private void SoloNumeros_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            // Solo permite dígitos del 0 al 9
            Regex regex = new Regex("[^0-9]+");
            e.Handled = regex.IsMatch(e.Text);
        }

        private void BtnImprimirPdf_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 1. Generar el PDF en un archivo temporal
                string folder = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Residencia_Preview");

                if (!System.IO.Directory.Exists(folder))
                    System.IO.Directory.CreateDirectory(folder);

                string tempPath = System.IO.Path.Combine(
                    folder,
                    $"Repuestos_{DateTime.Now:HHmmssfff}.pdf");

                var servicio = new Services.InformesPdfService();
                servicio.GenerarPdfRepuestos(tempPath);

                // 2. Abrir la ventana de vista previa
                var ventana = new VistaPreviaPdfWindow(
                    tempPath,
                    titulo: "Listado de Repuestos",
                    nombreSugerido: $"Repuestos_{DateTime.Now:yyyyMMdd}.pdf");

                ventana.Owner = Window.GetWindow(this);
                ventana.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al generar la vista previa:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AbrirPdf(string ruta)
        {
            var abrir = MessageBox.Show(
                $"✅ PDF generado.\n\n{ruta}\n\n¿Quieres abrirlo?",
                "PDF", MessageBoxButton.YesNo, MessageBoxImage.Information);

            if (abrir == MessageBoxResult.Yes)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = ruta,
                    UseShellExecute = true
                });
        }

        // 🆕 Scroll automático al repuesto seleccionado
        private void DataGrid_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is DataGrid dg && dg.SelectedItem != null)
            {
                dg.ScrollIntoView(dg.SelectedItem);
            }
        }

        private void DataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is not DataGrid dg) return;
            if (dg.SelectedItem is not Repuesto rep) return;
            if (!rep.IsDeleted) return;

            // 🆕 No permitir seleccionar tombstones (solo mirar)
            dg.SelectedItem = null;

            if (DataContext is InventarioViewModel vm)
                vm.RepuestoSeleccionado = null;
        }


    }
}