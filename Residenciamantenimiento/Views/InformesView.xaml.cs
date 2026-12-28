using System;
using System.Windows;
using System.Windows.Controls;
using ResidenciaMantenimiento.Services;

namespace ResidenciaMantenimiento.Views
{
    public partial class InformesView : UserControl
    {
        public InformesView()
        {
            InitializeComponent();
            InicializarWebView();
        }

        private async void InicializarWebView()
        {
            var env = await WebView2Helper.GetEnvironmentAsync();
            await PdfViewer.EnsureCoreWebView2Async(env);
        }

        /// <summary>
        /// Ajusta el ancho de las columnas del DataGrid tras cargar datos.
        /// </summary>
        public void AjustarColumnasDatos()
        {
            // Buscar el DataGrid de datos por su nombre en el XAML (le pondremos x:Name)
            var grid = this.FindName("GridDatos") as DataGrid;
            if (grid == null) return;

            // Dar un poco de aire a cada columna
            foreach (var col in grid.Columns)
            {
                if (col.Width.DisplayValue < 80)
                    col.Width = new DataGridLength(80);
            }
        }

        // ═══════════ API pública ═══════════
        public void ActualizarVisor(string rutaPdf)
        {
            // 🆕 Mostramos el WebView2 y ocultamos el placeholder
            if (PlaceholderPreview != null)
                PlaceholderPreview.Visibility = Visibility.Collapsed;

            if (PdfViewer != null)
            {
                PdfViewer.Visibility = Visibility.Visible;

                if (!string.IsNullOrEmpty(rutaPdf))
                {
                    PdfViewer.Source = new Uri(rutaPdf);
                }
                else
                {
                    PdfViewer.Source = null;
                }
            }
        }

        public void LimpiarControlNavegador()
        {
            // 🆕 Ocultamos el WebView2 (más fiable que about:blank)
            if (PdfViewer != null)
                PdfViewer.Visibility = Visibility.Collapsed;

            if (PlaceholderPreview != null)
                PlaceholderPreview.Visibility = Visibility.Visible;
        }

        // ═══════════ Eventos de la vista ═══════════
        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            LimpiarControlNavegador();
        }

        private void PdfViewer_NavigationStarting(
            object sender,
            Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs e)
        {
            if (e.Uri != null && e.Uri.StartsWith("about:blank", StringComparison.OrdinalIgnoreCase))
                return;

            LoadingIndicator.Visibility = Visibility.Visible;
        }

        private void PdfViewer_NavigationCompleted(
            object sender,
            Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
        {
            LoadingIndicator.Visibility = Visibility.Collapsed;
        }

        // ═══════════ Botón Imprimir ═══════════
        private void Imprimir_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (PdfViewer.Source == null ||
                    PdfViewer.Source.ToString().StartsWith("about:blank", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        "Primero genera la vista previa para poder imprimir.",
                        "Sin vista previa",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                if (PdfViewer.CoreWebView2 != null)
                {
                    PdfViewer.CoreWebView2.ShowPrintUI();
                }
                else
                {
                    MessageBox.Show(
                        "El visor aún no está listo. Espera un momento e inténtalo de nuevo.",
                        "Visor no disponible",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "No se pudo abrir el diálogo de impresión:\n\n" + ex.Message,
                    "Error al imprimir",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}