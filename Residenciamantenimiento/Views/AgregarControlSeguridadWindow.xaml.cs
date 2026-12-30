using System;
using System.Collections.Generic;
using System.Linq;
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

            // Si la habitación original ya no está en el desplegable (renombrada),
            // la añadimos para no perder el valor al editar.
            var actuales = (CmbHabitacion.ItemsSource as IEnumerable<string>)?.ToList() ?? new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Habitacion) && !actuales.Contains(item.Habitacion))
            {
                actuales.Add(item.Habitacion);
                actuales.Sort(StringComparer.OrdinalIgnoreCase);
                CmbHabitacion.ItemsSource = actuales;
            }

            CmbHabitacion.SelectedItem = item.Habitacion;
            CmbHabitacion.IsEnabled = false;

            CmbHabTimbre.SelectedItem = item.HabTimbre;
            CmbHabBusca.SelectedItem = item.HabBusca;
            CmbHabPila.SelectedItem = item.HabPila;

            CmbAseoTimbre.SelectedItem = item.AseoTimbre;
            CmbAseoBusca.SelectedItem = item.AseoBusca;
            CmbAseoPila.SelectedItem = item.AseoPila;
        }

        private void CargarOpciones()
        {
            // ═══════ Habitaciones desde la tabla Ubicaciones ═══════
            try
            {
                var todas = App.Database?.GetUbicaciones() ?? new List<Ubicacion>();

                string Normalizar(string? s) =>
                    (s ?? "").Trim().ToLowerInvariant()
                        .Replace("á", "a").Replace("é", "e").Replace("í", "i")
                        .Replace("ó", "o").Replace("ú", "u");

                var activas = todas.Where(u => !u.IsDeleted).ToList();

                // 1) Preferir las de tipo "Habitación"
                var habitaciones = activas
                    .Where(u => Normalizar(u.Tipo) == "habitacion")
                    .Select(u => (u.Nombre ?? "").Trim())
                    .Where(n => n.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                // 2) Fallback: si no hay de tipo Habitación, mostrar todas las activas
                if (habitaciones.Count == 0)
                {
                    habitaciones = activas
                        .Select(u => (u.Nombre ?? "").Trim())
                        .Where(n => n.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }

                CmbHabitacion.ItemsSource = habitaciones;
                if (habitaciones.Count > 0) CmbHabitacion.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ControlSeguridad] Error cargando ubicaciones: {ex.Message}");
                CmbHabitacion.ItemsSource = Array.Empty<string>();
            }

            // ═══════ Opciones timbre / busca / pila ═══════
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