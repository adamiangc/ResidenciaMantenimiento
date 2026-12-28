using System.Windows;
using ResidenciaMantenimiento.Models;

namespace ResidenciaMantenimiento.Views
{
    public partial class AgregarControlSeguridadWindow : Window
    {
        public ControlSeguridadItem? Resultado { get; private set; }

        // Constructor para AÑADIR
        public AgregarControlSeguridadWindow()
        {
            InitializeComponent();
            CargarOpciones();
            Title = "Añadir comprobación de seguridad";
        }

        // Constructor para EDITAR
        public AgregarControlSeguridadWindow(ControlSeguridadItem item) : this()
        {
            Title = $"Editar comprobación · Hab. {item.Habitacion}";

            CmbHabitacion.SelectedItem = item.Habitacion;
            CmbHabitacion.IsEnabled = false; // no cambiar habitación al editar

            CmbHabTimbre.SelectedItem = item.HabTimbre;
            CmbHabBusca.SelectedItem = item.HabBusca;
            CmbHabPila.SelectedItem = item.HabPila;

            CmbAseoTimbre.SelectedItem = item.AseoTimbre;
            CmbAseoBusca.SelectedItem = item.AseoBusca;
            CmbAseoPila.SelectedItem = item.AseoPila;
        }

        private void CargarOpciones()
        {
            for (int i = 101; i <= 120; i++) CmbHabitacion.Items.Add(i.ToString());
            for (int i = 201; i <= 230; i++) CmbHabitacion.Items.Add(i.ToString());
            CmbHabitacion.SelectedIndex = 0;

            string[] timbre = { "Funciona", "No funciona" };
            string[] busca = { "Llega señal", "No llega" };
            string[] pila = { "Cambiar", "No cambiar" };

            CmbHabTimbre.ItemsSource = timbre;
            CmbHabBusca.ItemsSource = busca;
            CmbHabPila.ItemsSource = pila;

            CmbAseoTimbre.ItemsSource = timbre;
            CmbAseoBusca.ItemsSource = busca;
            CmbAseoPila.ItemsSource = pila;

            CmbHabTimbre.SelectedIndex = 0;
            CmbHabBusca.SelectedIndex = 0;
            CmbHabPila.SelectedIndex = 1;

            CmbAseoTimbre.SelectedIndex = 0;
            CmbAseoBusca.SelectedIndex = 0;
            CmbAseoPila.SelectedIndex = 1;
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            if (CmbHabitacion.SelectedItem == null)
            {
                MessageBox.Show("Selecciona una habitación.", "Aviso",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Resultado = new ControlSeguridadItem
            {
                Habitacion = CmbHabitacion.SelectedItem.ToString()!,
                HabTimbre = CmbHabTimbre.SelectedItem?.ToString() ?? "",
                HabBusca = CmbHabBusca.SelectedItem?.ToString() ?? "",
                HabPila = CmbHabPila.SelectedItem?.ToString() ?? "",
                AseoTimbre = CmbAseoTimbre.SelectedItem?.ToString() ?? "",
                AseoBusca = CmbAseoBusca.SelectedItem?.ToString() ?? "",
                AseoPila = CmbAseoPila.SelectedItem?.ToString() ?? ""
            };

            DialogResult = true;
        }
    }
}