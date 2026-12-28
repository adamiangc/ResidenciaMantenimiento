using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ResidenciaMantenimiento.Models;

namespace ResidenciaMantenimiento.Views
{
    public partial class FinalizarMantenimientoWindow : Window
    {
        public Mantenimiento Mantenimiento { get; }
        public ObservableCollection<RepuestoUsadoItem> RepuestosUsados { get; } = new();
        private readonly ObservableCollection<Repuesto> _inventario;

        /// <summary>
        /// Resultado del diálogo:
        /// - true  → el usuario ha confirmado la finalización
        /// - false / null → el usuario ha cancelado
        /// </summary>
        public bool Confirmado { get; private set; } = false;

        public FinalizarMantenimientoWindow(Mantenimiento m, ObservableCollection<Repuesto> inventario)
        {
            InitializeComponent();
            Mantenimiento = m;
            _inventario = inventario ?? new ObservableCollection<Repuesto>();

            CargarInfoTarea();
            CargarInventario();
            ListaRepuestos.ItemsSource = RepuestosUsados;
        }

        private void CargarInfoTarea()
        {
            TxtUbicacion.Text = string.IsNullOrWhiteSpace(Mantenimiento.NombreUbicacion)
                ? "Sin ubicación"
                : Mantenimiento.NombreUbicacion;

            TxtDescripcion.Text = string.IsNullOrWhiteSpace(Mantenimiento.Descripcion)
                ? "Sin descripción"
                : Mantenimiento.Descripcion;

            TxtTecnico.Text = string.IsNullOrWhiteSpace(Mantenimiento.Tecnico)
                ? "Técnico: no asignado"
                : $"Técnico: {Mantenimiento.Tecnico}";
        }

        private void CargarInventario()
        {
            // Filtramos los que no están borrados y que tengan stock disponible
            var disponibles = _inventario
                .Where(r => !r.IsDeleted && r.Stock > 0)
                .OrderBy(r => r.Nombre)
                .ToList();

            CmbRepuesto.ItemsSource = disponibles;
        }

        private void BtnAnadirRepuesto_Click(object sender, RoutedEventArgs e)
        {
            if (CmbRepuesto.SelectedItem is not Repuesto rep)
            {
                MessageBox.Show("Selecciona un repuesto.", "Aviso",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!int.TryParse(TxtCantidad.Text?.Trim(), out int cantidad) || cantidad <= 0)
            {
                MessageBox.Show("La cantidad debe ser un número mayor que 0.", "Aviso",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (cantidad > rep.Stock)
            {
                MessageBox.Show($"No hay stock suficiente. Disponible: {rep.Stock}.",
                    "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Si ya está en la lista, acumulamos
            var existente = RepuestosUsados.FirstOrDefault(x => x.RepuestoId == rep.Id);
            if (existente != null)
            {
                existente.Cantidad += cantidad;
            }
            else
            {
                RepuestosUsados.Add(new RepuestoUsadoItem
                {
                    RepuestoId = rep.Id,
                    NombreMostrar = rep.Nombre,
                    Cantidad = cantidad
                });
            }

            ActualizarEstadoLista();
            TxtCantidad.Text = "1";
            CmbRepuesto.SelectedItem = null;
        }

        private void BtnQuitarRepuesto_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is RepuestoUsadoItem item)
            {
                RepuestosUsados.Remove(item);
                ActualizarEstadoLista();
            }
        }

        private void ActualizarEstadoLista()
        {
            TxtListaVacia.Visibility = RepuestosUsados.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void BtnNuevoRepuesto_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new NuevoRepuestoWindow { Owner = this };

            if (ventana.ShowDialog() != true || ventana.RepuestoCreado == null)
                return;   // Usuario canceló

            var rep = ventana.RepuestoCreado;
            int cantidad = ventana.CantidadUsada;

            // Si el repuesto ya estaba en la lista de usados (por ejemplo porque ya existía en inventario
            // y se añadió antes), acumulamos en vez de duplicar.
            var existente = RepuestosUsados.FirstOrDefault(x => x.RepuestoId == rep.Id);
            if (existente != null)
            {
                existente.Cantidad += cantidad;
            }
            else
            {
                RepuestosUsados.Add(new RepuestoUsadoItem
                {
                    RepuestoId = rep.Id,
                    NombreMostrar = string.IsNullOrWhiteSpace(rep.Codigo)
                        ? rep.Nombre
                        : $"{rep.Nombre} ({rep.Codigo})",
                    Cantidad = cantidad
                });
            }

            ActualizarEstadoLista();

            // Refrescamos el combo del inventario para que el nuevo repuesto esté disponible
            // si el usuario quiere añadir más de ese mismo repuesto manualmente.
            _inventario.Add(rep);
            CargarInventario();
        }

        private void BtnFinalizar_Click(object sender, RoutedEventArgs e)
        {
            // Convertimos los items del modal al modelo real
            var repuestosParaDb = RepuestosUsados
                .Select(r => new RepuestoUsado
                {
                    RepuestoId = r.RepuestoId,
                    Cantidad = r.Cantidad
                })
                .ToList();

            // Guardamos en el Mantenimiento (opcional, para que el llamador lo sepa)
            Confirmado = true;

            // Exponemos la lista para que el llamador la lea
            RepuestosParaDb = repuestosParaDb;

            DialogResult = true;
            Close();
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            Confirmado = false;
            DialogResult = false;
            Close();
        }

        /// <summary>
        /// Lista de repuestos usados lista para enviar a la BD.
        /// </summary>
        public List<RepuestoUsado> RepuestosParaDb { get; private set; }
            = new List<RepuestoUsado>();
    }

    /// <summary>
    /// Clase auxiliar para mostrar en el ItemsControl del modal.
    /// </summary>
    public class RepuestoUsadoItem
    {
        public int RepuestoId { get; set; }
        public string NombreMostrar { get; set; } = "";
        public int Cantidad { get; set; }
    }
}