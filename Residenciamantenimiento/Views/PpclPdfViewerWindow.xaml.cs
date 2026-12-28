using Microsoft.Web.WebView2.Core;
using ResidenciaMantenimiento.Services;
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace ResidenciaMantenimiento.Views
{
    public partial class PpclPdfViewerWindow : Window
    {
        private readonly string _rutaPdf;
        private readonly Action? _onGuardarComo;

        public PpclPdfViewerWindow(string rutaPdf, Action? onGuardarComo = null)
        {
            InitializeComponent();

            _rutaPdf = rutaPdf;
            _onGuardarComo = onGuardarComo;

            Loaded += async (_, __) =>
            {
                try
                {
                    var env = await WebView2Helper.GetEnvironmentAsync();
                    await PdfViewer.EnsureCoreWebView2Async(env);
                    PdfViewer.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                    PdfViewer.CoreWebView2.Settings.AreDevToolsEnabled = false;

                    // ✅ URI correcto para archivos locales con esquema file:///
                    var uri = new Uri("file:///" + _rutaPdf.Replace("\\", "/"));
                    PdfViewer.Source = uri;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error al abrir el visor: {ex.Message}", "Vista previa",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
        }

        private void PdfViewer_NavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            LoadingIndicator.Visibility = Visibility.Visible;
        }

        private void PdfViewer_NavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            LoadingIndicator.Visibility = Visibility.Collapsed;
        }

        private void BtnImprimir_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Abre el PDF con el visor por defecto y desde ahí el usuario puede imprimir
                // (WebView2 no expone un diálogo de impresión directo)
                Process.Start(new ProcessStartInfo
                {
                    FileName = _rutaPdf,
                    Verb = "print",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudo imprimir: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnGuardarComo_Click(object sender, RoutedEventArgs e)
        {
            _onGuardarComo?.Invoke();
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            // Liberar el WebView2 antes de cerrar
            try { PdfViewer.Source = new Uri("about:blank"); } catch { }
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            // Intentar borrar el PDF temporal si está en TEMP
            try
            {
                if (_rutaPdf.Contains(Path.GetTempPath()) && File.Exists(_rutaPdf))
                    File.Delete(_rutaPdf);
            }
            catch { /* no bloquear si está en uso */ }

            base.OnClosed(e);
        }
    }
}