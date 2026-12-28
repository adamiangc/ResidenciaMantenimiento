using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ResidenciaMantenimiento.Views
{
    public partial class ProductosView : UserControl
    {
        private static ProductosViewModel? _sharedVm;

        public ProductosView()
        {
            InitializeComponent();

            _sharedVm ??= new ProductosViewModel();
            this.DataContext = _sharedVm;

            this.Loaded += (s, e) => _sharedVm?.RefrescarDesdeDb();
        }

        // ✅ Handler que conecta el clic de la fila con el comando del ViewModel
        private void FilaProducto_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is not DataGridRow row) return;
            if (row.Item is not Producto producto) return;
            if (DataContext is not ProductosViewModel vm) return;

            if (vm.CargarProductoCommand.CanExecute(producto))
                vm.CargarProductoCommand.Execute(producto);
        }
        // ═══════════════════════════════════════════════════════
        //  🖨️ Imprimir / Exportar a PDF (con vista previa)
        // ═══════════════════════════════════════════════════════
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
                    $"Codigos_{DateTime.Now:HHmmssfff}.pdf");

                var servicio = new Services.InformesPdfService();
                servicio.GenerarPdfProductos(tempPath);

                // 2. Abrir la ventana de vista previa
                var ventana = new VistaPreviaPdfWindow(
                    tempPath,
                    titulo: "Catálogo de Códigos",
                    nombreSugerido: $"Codigos_{DateTime.Now:yyyyMMdd}.pdf");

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


    }
}