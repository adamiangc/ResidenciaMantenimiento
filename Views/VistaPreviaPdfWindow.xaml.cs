using System;
using System.IO;
using System.Windows;
using ResidenciaMantenimiento.Services;

namespace ResidenciaMantenimiento.Views
{
    public partial class VistaPreviaPdfWindow : Window
    {
        private readonly string _rutaPdfOriginal;
        private readonly string _nombreSugerido;

        /// <summary>
        /// Abre una ventana de vista previa del PDF indicado.
        /// </summary>
        /// <param name="rutaPdf">Ruta del PDF temporal ya generado.</param>
        /// <param name="titulo">Título que se muestra en la cabecera.</param>
        /// <param name="nombreSugerido">Nombre sugerido al pulsar "Guardar como...".</param>
        public VistaPreviaPdfWindow(string rutaPdf, string? titulo = null, string? nombreSugerido = null)
        {
            InitializeComponent();

            _rutaPdfOriginal = rutaPdf;
            _nombreSugerido = nombreSugerido ?? Path.GetFileName(rutaPdf);

            if (!string.IsNullOrWhiteSpace(titulo))
                TxtTitulo.Text = titulo;

            Loaded += VistaPreviaPdfWindow_Loaded;
            Closed += VistaPreviaPdfWindow_Closed;
        }

        private async void VistaPreviaPdfWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var env = await WebView2Helper.GetEnvironmentAsync();
                await PdfViewer.EnsureCoreWebView2Async(env);
                PdfViewer.Source = new Uri(_rutaPdfOriginal);
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo abrir el visor del PDF:\n\n" + ex.Message,
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
            }
        }

        private void PdfViewer_NavigationStarting(
            object sender,
            Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs e)
        {
            LoadingIndicator.Visibility = Visibility.Visible;
        }

        private void PdfViewer_NavigationCompleted(
            object sender,
            Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
        {
            LoadingIndicator.Visibility = Visibility.Collapsed;
        }

        // ═══════════ Botones ═══════════

        private void BtnImprimir_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (PdfViewer.CoreWebView2 != null)
                {
                    PdfViewer.CoreWebView2.ShowPrintUI();
                }
                else
                {
                    MessageBox.Show(
                        "El visor aún no está listo. Espera un momento e inténtalo de nuevo.",
                        "Visor no disponible",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo abrir el diálogo de impresión:\n\n" + ex.Message,
                    "Error al imprimir", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnGuardarComo_Click(object sender, RoutedEventArgs e)
        {
            var saveDialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Documento PDF|*.pdf",
                FileName = _nombreSugerido
            };

            if (saveDialog.ShowDialog() != true) return;

            try
            {
                // Copiamos el PDF temporal a la ruta elegida
                File.Copy(_rutaPdfOriginal, saveDialog.FileName, overwrite: true);

                MessageBox.Show(
                    $"✅ PDF guardado correctamente.\n\n{saveDialog.FileName}",
                    "Guardado",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al guardar el PDF:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void VistaPreviaPdfWindow_Closed(object? sender, EventArgs e)
        {
            // Limpieza: liberamos el WebView y borramos el temporal
            try
            {
                if (PdfViewer != null)
                    PdfViewer.Source = new Uri("about:blank");
            }
            catch { }

            try
            {
                if (File.Exists(_rutaPdfOriginal))
                    File.Delete(_rutaPdfOriginal);
            }
            catch
            {
                // Si está bloqueado, se limpia en la siguiente generación
            }
        }
    }
}