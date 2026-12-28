using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace ResidenciaMantenimiento.Views
{
    public partial class TareasPendientesWindow : Window
    {
        private readonly DatabaseService _dbService;
        private readonly HashSet<int> _idsMarcadasComoVistas = new();

        public TareasPendientesWindow()
        {
            InitializeComponent();
            _dbService = App.Database ?? new DatabaseService();

            // 🆕 Asignar Owner solo si la MainWindow es visible
            try
            {
                var mainWin = Application.Current.MainWindow;
                if (mainWin != null && mainWin != this && mainWin.IsVisible)
                {
                    this.Owner = mainWin;
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error(
                    $"[TAREAS-WINDOW] Error asignando Owner: {ex.Message}");
            }

            CargarTareas();
        }

        private void CargarTareas()
        {
            try
            {
                var tareas = _dbService.GetMantenimientosPendientes()
                    .Where(m => !m.EstaPausada)
                    .Where(m => m.FechaProgramada.HasValue
                                && m.FechaProgramada.Value.Date <= DateTime.Today)
                    .Where(m => !_idsMarcadasComoVistas.Contains(m.Id))
                    .OrderByDescending(m => m.Urgente)
                    .ThenBy(m => m.FechaProgramada)
                    .ToList();

                ListaTareas.ItemsSource = tareas;
                TxtContador.Text = tareas.Count.ToString();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[TAREAS-WINDOW] Error cargando: {ex.Message}");
            }
        }

        private void BtnPausa30_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is int id)
            {
                _dbService.PausarTarea(id, DateTime.Now.AddMinutes(30));
                _idsMarcadasComoVistas.Add(id);
                CargarTareas();
            }
        }

        private void BtnPausa2h_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is int id)
            {
                _dbService.PausarTarea(id, DateTime.Now.AddHours(2));
                _idsMarcadasComoVistas.Add(id);
                CargarTareas();
            }
        }

        private void BtnSilenciarManana_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is int id)
            {
                var manana = DateTime.Today.AddDays(1).AddHours(7);
                _dbService.PausarTarea(id, manana);
                _idsMarcadasComoVistas.Add(id);
                CargarTareas();
            }
        }

        private void BtnPausaCustom_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement fe && fe.Tag is int id)) return;

            try
            {
                var dlg = new DialogoPausaNotas { Owner = this };
                if (dlg.ShowDialog() == true && dlg.DuracionSeleccionada.HasValue)
                {
                    _dbService.PausarTarea(id, DateTime.Now.Add(dlg.DuracionSeleccionada.Value));
                    _idsMarcadasComoVistas.Add(id);
                    CargarTareas();
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[TAREAS-WINDOW] Error pausa custom: {ex.Message}");
            }
        }

        private void BtnVer_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement fe && fe.Tag is int id)) return;

            try
            {
                var tarea = _dbService.GetMantenimientosCompletos()
                    .FirstOrDefault(m => m.Id == id);
                if (tarea == null) return;

                MessageBox.Show(
                    $"📍 Ubicación: {tarea.NombreUbicacion}\n" +
                    $"📝 Descripción: {tarea.Descripcion}\n" +
                    $"📅 Fecha programada: {tarea.FechaProgramada:dd/MM/yyyy}\n" +
                    $"👷 Técnico: {tarea.Tecnico}\n" +
                    $"🏷️ Categoría: {tarea.Categoria}\n" +
                    $"📊 Estado: {tarea.EstadoMostrar}\n" +
                    $"⚠️ Urgente: {(tarea.Urgente == 1 ? "Sí" : "No")}",
                    $"Tarea #{id}",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[TAREAS-WINDOW] Error Ver: {ex.Message}");
            }
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is int id)
            {
                _idsMarcadasComoVistas.Add(id);
                CargarTareas();
            }
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}