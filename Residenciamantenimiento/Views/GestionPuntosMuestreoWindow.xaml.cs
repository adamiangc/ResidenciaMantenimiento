using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System.Collections.ObjectModel;
using System.Windows;

namespace ResidenciaMantenimiento.Views
{
    public partial class GestionPuntosMuestreoWindow : Window
    {
        private readonly DatabaseService _db;
        private readonly ObservableCollection<PuntoMuestreo> _puntos = new();

        public GestionPuntosMuestreoWindow()
        {
            InitializeComponent();

            _db = App.Database ?? new DatabaseService();
            listaPuntos.ItemsSource = _puntos;

            CargarPuntos();

            listaPuntos.SelectionChanged += (_, __) => ActualizarBotones();
            ActualizarBotones();
        }

        private void CargarPuntos()
        {
            _puntos.Clear();
            foreach (var p in _db.GetPuntosMuestreo())
                _puntos.Add(p);
        }

        private void ActualizarBotones()
        {
            bool haySeleccion = listaPuntos.SelectedItem != null;
            btnModificar.IsEnabled = haySeleccion;
            btnEliminar.IsEnabled = haySeleccion;
        }

        private void BtnAnadir_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new NuevoPuntoMuestreoDialog { Owner = this };
            if (dlg.ShowDialog() != true) return;

            var nuevo = new PuntoMuestreo
            {
                Nombre = dlg.NombrePunto,
                Uuid = System.Guid.NewGuid().ToString(),
                IsDeleted = false,
                FechaModificacion = System.DateTime.Now
            };

            _db.AddPuntoMuestreo(nuevo);
            CargarPuntos();
        }

        private void BtnModificar_Click(object sender, RoutedEventArgs e)
        {
            if (listaPuntos.SelectedItem is not PuntoMuestreo seleccionado) return;

            var dlg = new NuevoPuntoMuestreoDialog(seleccionado.Nombre) { Owner = this };
            if (dlg.ShowDialog() != true) return;

            seleccionado.Nombre = dlg.NombrePunto;
            seleccionado.FechaModificacion = System.DateTime.Now;

            _db.UpdatePuntoMuestreo(seleccionado);
            CargarPuntos();
        }

        private void BtnEliminar_Click(object sender, RoutedEventArgs e)
        {
            if (listaPuntos.SelectedItem is not PuntoMuestreo seleccionado) return;

            if (MessageBox.Show(
                    $"¿Eliminar el punto \"{seleccionado.Nombre}\"?\n\n" +
                    "Las mediciones ya guardadas en meses anteriores NO se borran.",
                    "Gestión de puntos",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            _db.SoftDeletePuntoMuestreo(seleccionado.Id);
            CargarPuntos();
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}