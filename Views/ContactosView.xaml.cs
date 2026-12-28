using System;
using System.Windows;
using System.Windows.Controls;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.ViewModels;

namespace ResidenciaMantenimiento.Views
{
    public partial class ContactosView : UserControl
    {
        public ContactosView()
        {
            InitializeComponent();
            this.DataContext = new ContactosViewModel();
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
                    $"Contactos_{DateTime.Now:HHmmssfff}.pdf");

                var servicio = new Services.InformesPdfService();
                servicio.GenerarPdfContactos(tempPath);

                // 2. Abrir la ventana de vista previa
                var ventana = new VistaPreviaPdfWindow(
                    tempPath,
                    titulo: "Listado de Contactos",
                    nombreSugerido: $"Contactos_{DateTime.Now:yyyyMMdd}.pdf");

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
                $"✅ PDF generado.\n\n{ruta}\n\n¿Quieres abrirlo ahora?",
                "PDF", MessageBoxButton.YesNo, MessageBoxImage.Information);

            if (abrir == MessageBoxResult.Yes)
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = ruta,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"No se pudo abrir el PDF: {ex.Message}", "Aviso",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
    }
}