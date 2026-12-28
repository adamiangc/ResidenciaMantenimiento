using ResidenciaMantenimiento.Services;
using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ResidenciaMantenimiento.Views
{
    public partial class DialogoPausaRecordatorio : Window
    {
        public TimeSpan? DuracionSeleccionada { get; private set; }

        public DialogoPausaRecordatorio()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                TxtValor.Focus();
                TxtValor.SelectAll();
                ActualizarResumen();
            };
            TxtValor.TextChanged += (s, e) => ActualizarResumen();
            CmbUnidad.SelectionChanged += (s, e) => ActualizarResumen();
        }

        private void TxtValor_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !Regex.IsMatch(e.Text, "^[0-9]+$");
        }

        private void Preset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag)
            {
                var partes = tag.Split(',');
                if (partes.Length == 2)
                {
                    TxtValor.Text = partes[0];
                    for (int i = 0; i < CmbUnidad.Items.Count; i++)
                    {
                        if (CmbUnidad.Items[i] is ComboBoxItem item &&
                            item.Tag?.ToString() == partes[1])
                        {
                            CmbUnidad.SelectedIndex = i;
                            break;
                        }
                    }
                    ActualizarResumen();
                }
            }
        }

        private void ActualizarResumen()
        {
            if (TxtResumen == null) return;

            if (!TryGetDuracion(out var duracion))
            {
                TxtResumen.Text = "⚠️ Introduce un valor válido";
                TxtResumen.Foreground = System.Windows.Media.Brushes.DarkRed;
                return;
            }

            string texto;
            if (duracion.TotalMinutes < 60)
                texto = $"Se pausará durante {(int)duracion.TotalMinutes} minutos";
            else if (duracion.TotalHours < 24)
                texto = $"Se pausará durante {(int)duracion.TotalHours}h {duracion.Minutes}m";
            else
                texto = $"Se pausará durante {(int)duracion.TotalDays} día(s) {duracion.Hours}h";

            TxtResumen.Text = texto;
            TxtResumen.Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52));
        }

        private bool TryGetDuracion(out TimeSpan duracion)
        {
            duracion = TimeSpan.Zero;

            if (!int.TryParse(TxtValor.Text, out int valor) || valor <= 0)
            {
                RotatingFileLogger.Instance.Info(
                    $"[DIALOGO-PAUSA] Valor inválido: '{TxtValor.Text}'");
                return false;
            }

            if (CmbUnidad.SelectedItem is not ComboBoxItem item)
            {
                RotatingFileLogger.Instance.Info("[DIALOGO-PAUSA] Unidad no seleccionada");
                return false;
            }

            string unidad = item.Tag?.ToString() ?? "min";

            duracion = unidad switch
            {
                "min" => TimeSpan.FromMinutes(valor),
                "h" => TimeSpan.FromHours(valor),
                "d" => TimeSpan.FromDays(valor),
                _ => TimeSpan.FromMinutes(valor)
            };

            if (duracion > TimeSpan.FromDays(30))
                duracion = TimeSpan.FromDays(30);

            RotatingFileLogger.Instance.Info(
                $"[DIALOGO-PAUSA] Duración: {valor} {unidad} = {duracion}");

            return true;
        }

        private void Aceptar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                RotatingFileLogger.Instance.Info("[DIALOGO-PAUSA] Botón Pausar pulsado");

                if (!TryGetDuracion(out var duracion))
                {
                    RotatingFileLogger.Instance.Info("[DIALOGO-PAUSA] Duración inválida");
                    MessageBox.Show("Introduce un valor válido (número mayor que 0).",
                        "Valor no válido",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                DuracionSeleccionada = duracion;
                RotatingFileLogger.Instance.Info(
                    $"[DIALOGO-PAUSA] ✅ Duración establecida: {duracion}");

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DIALOGO-PAUSA] Error: {ex.Message}");
            }
        }

        private void Cancelar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void Cerrar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}