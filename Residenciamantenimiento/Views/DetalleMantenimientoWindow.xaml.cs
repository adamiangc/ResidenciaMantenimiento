using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using ResidenciaMantenimiento.Models;

namespace ResidenciaMantenimiento.Views
{
    public partial class DetalleMantenimientoWindow : Window
    {
        /// <summary>
        /// Referencia al mantenimiento actual. Necesaria para el botón "Revisar".
        /// </summary>
        public Mantenimiento? MantenimientoActual { get; private set; }

        public DetalleMantenimientoWindow(Mantenimiento m)
        {
            InitializeComponent();
            MantenimientoActual = m;
            CargarDetalles(m);
        }

        private void CargarDetalles(Mantenimiento m)
        {
            if (m == null) return;

            TxtEstado.Text = m.Estado;
            try
            {
                var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(m.ColorEstado)!;
                ElipEstado.Fill = brush;
            }
            catch
            {
                ElipEstado.Fill = Brushes.Gray;
            }

            BadgeUrgente.Visibility = m.Urgente == 1 ? Visibility.Visible : Visibility.Collapsed;

            // 🆕 ¿Es una tarea finalizada desde móvil pendiente de revisión?
            bool pendienteRevision =
                string.Equals(m.Estado, "Finalizado", StringComparison.OrdinalIgnoreCase)
                && string.Equals(m.FinalizadoDesde, "Movil", StringComparison.OrdinalIgnoreCase);

            BadgeRevision.Visibility = pendienteRevision ? Visibility.Visible : Visibility.Collapsed;
            PanelRevision.Visibility = pendienteRevision ? Visibility.Visible : Visibility.Collapsed;
            BtnRevisar.Visibility = pendienteRevision ? Visibility.Visible : Visibility.Collapsed;

            TxtUbicacion.Text = string.IsNullOrWhiteSpace(m.NombreUbicacion) ? "No especificada" : m.NombreUbicacion;
            TxtTecnico.Text = string.IsNullOrWhiteSpace(m.Tecnico) ? "No asignado" : m.Tecnico;
            TxtTipo.Text = m.Tipo;
            TxtCategoria.Text = m.Categoria;
            TxtFechaCreacion.Text = m.Fecha.HasValue ? m.Fecha.Value.ToString("dd/MM/yyyy HH:mm") : "N/A";
            TxtFechaProgramada.Text = m.FechaProgramada.HasValue ? m.FechaProgramada.Value.ToString("dd/MM/yyyy") : "N/A";
            TxtDescripcion.Text = string.IsNullOrWhiteSpace(m.Descripcion) ? "Sin descripción" : m.Descripcion;

            // Repuestos usados
            CargarRepuestosUsados(m.Id);
        }

        private void CargarRepuestosUsados(int mantenimientoId)
        {
            try
            {
                var db = App.Database;
                if (db == null) return;

                var repuestos = db.GetRepuestosUsadosDeMantenimiento(mantenimientoId);

                if (repuestos == null || repuestos.Count == 0)
                {
                    TxtSinRepuestos.Visibility = Visibility.Visible;
                    PanelRepuestos.Visibility = Visibility.Collapsed;
                    return;
                }

                TxtSinRepuestos.Visibility = Visibility.Collapsed;
                PanelRepuestos.Visibility = Visibility.Visible;

                ListaRepuestosUsados.ItemsSource = repuestos;

                int totalUnidades = repuestos.Sum(r => r.Cantidad);
                int totalDistintos = repuestos.Count;
                TxtTotalRepuestos.Text = $"Total: {totalUnidades} unidad(es) · {totalDistintos} repuesto(s)";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al cargar repuestos usados: {ex.Message}");
                TxtSinRepuestos.Visibility = Visibility.Visible;
                PanelRepuestos.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// Abre el modal de finalizar para revisar la tarea y pasar a "PC".
        /// </summary>
        private void BtnRevisar_Click(object sender, RoutedEventArgs e)
        {
            if (MantenimientoActual == null) return;

            try
            {
                var db = App.Database;
                if (db == null)
                {
                    MessageBox.Show("No hay conexión con la base de datos.");
                    return;
                }

                // Recuperamos el inventario actual
                var inventario = new ObservableCollection<Repuesto>(
                    db.GetRepuestos().Where(r => !r.IsDeleted).ToList());

                // Abrimos el modal de finalizar con la tarea actual
                var ventana = new FinalizarMantenimientoWindow(MantenimientoActual, inventario);
                ventana.Owner = this;

                if (ventana.ShowDialog() == true)
                {
                    // El usuario ha confirmado: se ha llamado a FinalizarMantenimiento
                    // y se ha puesto FinalizadoDesde = "PC".
                    MessageBox.Show(
                        "Tarea revisada y cerrada correctamente.",
                        "Revisión completada",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);

                    // Cerramos este detalle con resultado positivo
                    DialogResult = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al revisar: {ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public static void ShowDetalle(Mantenimiento m)
        {
            var window = new DetalleMantenimientoWindow(m);
            window.ShowDialog();
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}