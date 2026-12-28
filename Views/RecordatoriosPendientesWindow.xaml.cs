using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace ResidenciaMantenimiento.Views
{
    public partial class RecordatoriosPendientesWindow : Window
    {
        private readonly DatabaseService _db;
        private ObservableCollection<RecordatorioPendienteItem> _items;

        public RecordatoriosPendientesWindow()
        {
            InitializeComponent();
            _db = App.Database ?? new DatabaseService();
            CargarRecordatorios();
        }

        private void CargarRecordatorios()
        {
            try
            {
                var hoy = DateTime.Today;
                var recs = _db.GetRecordatorios()
                    .Where(r => !r.IsDeleted && r.Activo && r.Fecha.Date <= hoy)
                    .OrderBy(r => r.Fecha)
                    .Select(r => new RecordatorioPendienteItem
                    {
                        Id = r.Id,
                        Uuid = r.Uuid,
                        Descripcion = r.Descripcion,
                        Fecha = r.Fecha,
                        Periodicidad = r.Periodicidad,
                        PausadoHasta = r.PausadoHasta,
                        NombreUbicacion = r.NombreUbicacion
                    })
                    .ToList();

                _items = new ObservableCollection<RecordatorioPendienteItem>(recs);
                ListaRecordatorios.ItemsSource = _items;

                // Mostrar/ocultar "Reanudar todos" según si hay pausados
                BtnReanudarTodos.Visibility = _items.Any(i => i.EstaPausado)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[REC-WINDOW] Error cargando: {ex.Message}");
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            this.Activate();
            this.Focus();
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e) => Close();

        private void BtnPausa2h_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is int id)
            {
                PausarRecordatorio(id, ConfiguracionAvisos.Pausa2h);
            }
        }

        private void BtnPausaCustom_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is int id)
            {
                var dlg = new DialogoPausaRecordatorio { Owner = this };
                if (dlg.ShowDialog() == true && dlg.DuracionSeleccionada.HasValue)
                {
                    PausarRecordatorio(id, dlg.DuracionSeleccionada.Value);
                }
            }
        }

        private void BtnOK_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is int id)
            {
                var rec = _db.GetRecordatorios().FirstOrDefault(r => r.Id == id);
                if (rec != null)
                {
                    rec.Activo = false;
                    rec.FechaModificacion = DateTime.Now;
                    _db.UpdateRecordatorio(rec);
                    CargarRecordatorios();
                }
            }
        }

        private void BtnReanudar_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is int id)
            {
                ReanudarRecordatorio(id);
            }
        }

        private void BtnPausarActivos30m_Click(object sender, RoutedEventArgs e)
        {
            PausarActivos(ConfiguracionAvisos.Pausa30m);
        }

        private void BtnPausarActivos2h_Click(object sender, RoutedEventArgs e)
        {
            PausarActivos(ConfiguracionAvisos.Pausa2h);
        }

        private void BtnSilenciarManana_Click(object sender, RoutedEventArgs e)
        {
            PausarActivosHasta(ConfiguracionAvisos.SilencioMananaFecha);
        }

        private void BtnReanudarTodos_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                foreach (var item in _items.Where(i => i.EstaPausado))
                {
                    var rec = _db.GetRecordatorios().FirstOrDefault(r => r.Id == item.Id);
                    if (rec != null)
                    {
                        rec.PausadoHasta = null;
                        rec.FechaModificacion = DateTime.Now;
                        _db.UpdateRecordatorio(rec);
                    }
                }
                CargarRecordatorios();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[REC-WINDOW] Error reanudando todos: {ex.Message}");
            }
        }

        private void PausarRecordatorio(int id, TimeSpan duracion)
        {
            try
            {
                var rec = _db.GetRecordatorios().FirstOrDefault(r => r.Id == id);
                if (rec == null) return;

                var hasta = DateTime.Now.Add(duracion);
                rec.PausadoHasta = hasta.ToString("O");
                rec.FechaModificacion = DateTime.Now;
                _db.UpdateRecordatorio(rec);

                RotatingFileLogger.Instance.Info(
                    $"[REC-WINDOW] Recordatorio '{rec.Descripcion}' pausado hasta {hasta:HH:mm}");

                CargarRecordatorios();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[REC-WINDOW] Error pausando: {ex.Message}");
            }
        }

        private void ReanudarRecordatorio(int id)
        {
            try
            {
                var rec = _db.GetRecordatorios().FirstOrDefault(r => r.Id == id);
                if (rec == null) return;

                rec.PausadoHasta = null;
                rec.FechaModificacion = DateTime.Now;
                _db.UpdateRecordatorio(rec);

                CargarRecordatorios();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[REC-WINDOW] Error reanudando: {ex.Message}");
            }
        }

        private void PausarActivos(TimeSpan duracion)
        {
            try
            {
                var hasta = DateTime.Now.Add(duracion);
                foreach (var item in _items.Where(i => !i.EstaPausado))
                {
                    var rec = _db.GetRecordatorios().FirstOrDefault(r => r.Id == item.Id);
                    if (rec != null)
                    {
                        rec.PausadoHasta = hasta.ToString("O");
                        rec.FechaModificacion = DateTime.Now;
                        _db.UpdateRecordatorio(rec);
                    }
                }
                CargarRecordatorios();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[REC-WINDOW] Error pausando activos: {ex.Message}");
            }
        }

        private void PausarActivosHasta(DateTime hasta)
        {
            try
            {
                foreach (var item in _items.Where(i => !i.EstaPausado))
                {
                    var rec = _db.GetRecordatorios().FirstOrDefault(r => r.Id == item.Id);
                    if (rec != null)
                    {
                        rec.PausadoHasta = hasta.ToString("O");
                        rec.FechaModificacion = DateTime.Now;
                        _db.UpdateRecordatorio(rec);
                    }
                }
                CargarRecordatorios();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[REC-WINDOW] Error pausando hasta mañana: {ex.Message}");
            }
        }
    }

    // Clase auxiliar para el binding
    public class RecordatorioPendienteItem
    {
        public int Id { get; set; }
        public string Uuid { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public DateTime Fecha { get; set; }
        public string Periodicidad { get; set; } = "";
        public string? PausadoHasta { get; set; }
        public string NombreUbicacion { get; set; } = "";

        public bool EstaPausado
        {
            get
            {
                if (string.IsNullOrEmpty(PausadoHasta)) return false;
                if (DateTime.TryParse(PausadoHasta, out var hasta))
                    return hasta > DateTime.Now;
                return false;
            }
        }

        public string FechaFormateada => Fecha.ToString("dd/MM HH:mm");

        public string EstadoTexto
        {
            get
            {
                if (!EstaPausado) return "Activo";
                if (DateTime.TryParse(PausadoHasta, out var hasta))
                    return $"⏸️ {hasta:HH:mm}";
                return "⏸️";
            }
        }
    }
}