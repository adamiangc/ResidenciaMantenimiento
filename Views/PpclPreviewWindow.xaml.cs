using ResidenciaMantenimiento.Models;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace ResidenciaMantenimiento.Views
{
    public partial class PpclPreviewWindow : Window
    {
        public bool Confirmado { get; private set; } = false;
        // 🆕 Valores editados en el preview (si el usuario los cambia)
        public string OperarioEditado { get; private set; } = "";
        public string FirmaEditada { get; private set; } = "";

        public PpclPreviewWindow(PpclPreviewData data, string textoConfirmar = "✅ Confirmar")
        {
            InitializeComponent();

            txtTitulo.Text = data.Titulo;
            txtSubtitulo.Text = data.Subtitulo;
            txtMes.Text = string.IsNullOrWhiteSpace(data.Mes) ? "-" : data.Mes;
            txtOperarioEdit.Text = string.IsNullOrWhiteSpace(data.Operario) ? "-" : data.Operario;
            txtFirmaEdit.Text = string.IsNullOrWhiteSpace(data.Firma) ? "-" : data.Firma;
            txtOrigen.Text = string.IsNullOrWhiteSpace(data.Origen) ? "-" : data.Origen;
          

            listaTablas.ItemsSource = data.Tablas;

            // Banner críticos
            if (data.TieneCriticos)
            {
                txtCriticosTitulo.Text = $"🚫 {data.AvisosCriticos.Count} errores que impiden continuar";
                listaCriticos.ItemsSource = data.AvisosCriticos;
                bannerCriticos.Visibility = Visibility.Visible;

                btnConfirmar.IsEnabled = false;
                btnConfirmar.Opacity = 0.5;
                btnConfirmar.Content = "🚫 Corregir antes";
            }

            // Banner avisos
            if (data.TieneAvisos)
            {
                txtAvisosTitulo.Text = $"⚠️ {data.Avisos.Count} avisos";
                listaAvisos.ItemsSource = data.Avisos;
                bannerAvisos.Visibility = Visibility.Visible;
            }
            else if (!data.TieneCriticos)
            {
                bannerAvisos.Background = new SolidColorBrush(Color.FromRgb(0xD1, 0xFA, 0xE5));
                bannerAvisos.BorderBrush = new SolidColorBrush(Color.FromRgb(0x6E, 0xE7, 0xB7));
                txtAvisosTitulo.Text = "✅ Sin incoherencias detectadas";
                txtAvisosTitulo.Foreground = new SolidColorBrush(Color.FromRgb(0x06, 0x5F, 0x46));
                bannerAvisos.Visibility = Visibility.Visible;
            }

            if (!data.TieneCriticos)
                btnConfirmar.Content = textoConfirmar;
        }

        // ============================================================
        // Generar columnas dinámicas en el DataGrid
        // ============================================================
        private void DataGridTabla_Loaded(object sender, RoutedEventArgs e)
        {
            var dg = sender as DataGrid;
            if (dg == null) return;

            // Evitar duplicar columnas si se recarga
            if (dg.Columns.Count > 0) return;

            var tabla = dg.DataContext as PpclPreviewTabla;
            if (tabla == null || tabla.Columnas == null || tabla.Columnas.Count == 0) return;

            for (int i = 0; i < tabla.Columnas.Count; i++)
            {
                dg.Columns.Add(new DataGridTextColumn
                {
                    Header = tabla.Columnas[i],
                    Binding = new Binding($"Col{i}"),
                    IsReadOnly = true
                });
            }
        }

        private void BtnConfirmar_Click(object sender, RoutedEventArgs e)
        {
            // 🆕 Guardar los valores editados antes de cerrar
            OperarioEditado = txtOperarioEdit.Text?.Trim() ?? "";
            FirmaEditada = txtFirmaEdit.Text?.Trim() ?? "";


            Confirmado = true;
            Close();
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            Confirmado = false;
            Close();
        }

        // ============================================================
        // Scroll encadenado · si el DataGrid no puede scrollear más,
        // pasa el scroll al ScrollViewer padre (la ventana).
        // ============================================================
        private void DataGrid_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var dataGrid = sender as DataGrid;
            if (dataGrid == null) return;

            var scrollViewer = FindVisualChild<ScrollViewer>(dataGrid);
            if (scrollViewer == null) return;

            bool enTope = scrollViewer.VerticalOffset <= 0 && e.Delta > 0;
            bool enFondo = scrollViewer.VerticalOffset >= scrollViewer.ScrollableHeight && e.Delta < 0;

            if (enTope || enFondo || scrollViewer.ScrollableHeight == 0)
            {
                e.Handled = true;
                var eventArgs = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
                {
                    RoutedEvent = UIElement.MouseWheelEvent,
                    Source = dataGrid
                };
                var parent = System.Windows.Media.VisualTreeHelper.GetParent(dataGrid);
                if (parent is UIElement parentUi)
                    parentUi.RaiseEvent(eventArgs);
            }
        }

        // Helper para buscar un hijo visual por tipo
        private static T? FindVisualChild<T>(System.Windows.DependencyObject parent) where T : System.Windows.DependencyObject
        {
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                if (child is T typed) return typed;

                var result = FindVisualChild<T>(child);
                if (result != null) return result;
            }
            return null;
        }
    }
}