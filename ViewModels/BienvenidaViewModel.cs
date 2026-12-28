using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dapper;
using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class BienvenidaViewModel : ObservableObject
    {
        private readonly Services.DatabaseService _db;

        // ── KPIs ──
        [ObservableProperty] private int _pendientesCount;
        [ObservableProperty] private int _completadosCount;
        [ObservableProperty] private int _stockBajoCount;
        [ObservableProperty] private int _tareasHoyCount;
        [ObservableProperty] private int _tareasRetrasadasCount;
        [ObservableProperty] private int _notasPendientesCount;
        [ObservableProperty] private int _repuestosCount;
        [ObservableProperty] private int _recordatoriosCount;

        // ── Cabecera ──
        [ObservableProperty] private string _turnoTexto = string.Empty;
        [ObservableProperty] private string _fechaHoyTexto = "";
        [ObservableProperty] private string _saludoTexto = "";

        // ── Listas ──
        [ObservableProperty] private ObservableCollection<TareaUrgenteItem> _tareasUrgentes = new();
        [ObservableProperty] private ObservableCollection<RecordatorioItem> _proximosRecordatorios = new();
        [ObservableProperty] private ObservableCollection<NotaProximaItem> _notasProximas = new();
        [ObservableProperty] private ObservableCollection<ProductoStockBajoItem> _productosStockBajo = new();

        // ── Gráficos ──
        [ObservableProperty] private ObservableCollection<BarraMesItem> _mantenimientosPorMes = new();
        [ObservableProperty] private string _ultimaActualizacion = "";

        public BienvenidaViewModel()
        {
            _db = App.Database ?? new ResidenciaMantenimiento.Services.DatabaseService();

            int hora = DateTime.Now.Hour;
            TurnoTexto = hora < 15 ? "Turno de Mañana" : "Turno de Tarde/Noche";
            SaludoTexto = hora < 12 ? "Buenos días" :
                          hora < 20 ? "Buenas tardes" : "Buenas noches";

            var cultura = new System.Globalization.CultureInfo("es-ES");
            FechaHoyTexto = DateTime.Now.ToString("dddd, d 'de' MMMM 'de' yyyy", cultura);
            FechaHoyTexto = char.ToUpper(FechaHoyTexto[0]) + FechaHoyTexto.Substring(1);

            RefreshData();
        }

        public void RefreshData()
        {
            CargarKPIs();
            CargarTareasUrgentes();
            CargarProximosRecordatorios();
            CargarNotasProximas();       // 🆕
            CargarProductosStockBajo();
            CargarMantenimientosPorMes();

            UltimaActualizacion = $"Actualizado: {DateTime.Now:HH:mm:ss}";
        }

        [RelayCommand]
        private void Refrescar() => RefreshData();

        // ═══════════════════════════════════════════════════════════
        // COMANDOS DE NAVEGACIÓN
        // ═══════════════════════════════════════════════════════════

        [RelayCommand]
        private void IrARecordatorios()
        {
            if (System.Windows.Application.Current is App app && app.MainVM != null)
            {
                app.MainVM.ShowRecordatoriosCommand.Execute(null);
            }
        }

        // 🆕 Para marcar visualmente el recordatorio seleccionado en el dashboard
        [ObservableProperty]
        private RecordatorioItem? _recordatorioSeleccionado;

        [RelayCommand]
        private void IrARecordatorioConcreto(RecordatorioItem item)
        {
            if (item == null) return;

            // 🆕 Marcar el seleccionado y desmarcar el resto
            foreach (var r in ProximosRecordatorios) r.EstaSeleccionado = false;
            item.EstaSeleccionado = true;

            // 🆕 Forzar refresh del ItemsControl
            var copia = new ObservableCollection<RecordatorioItem>(ProximosRecordatorios);
            ProximosRecordatorios = copia;

            if (System.Windows.Application.Current is App app && app.MainVM != null)
            {
                app.MainVM.ShowRecordatoriosConId(item.Id);
            }
        }

        // 🆕 Ir a la pestaña Notas
        [RelayCommand]
        private void IrANotas()
        {
            if (System.Windows.Application.Current is App app && app.MainVM != null)
            {
                app.MainVM.ShowNotasCommand.Execute(null);
            }
        }

        // 🆕 Ir a una nota concreta (solo abre la vista Notas;
        //    seleccionar la nota concreta se puede hacer más adelante)
        [RelayCommand]
        private void IrANotaConcreta(NotaProximaItem item)
        {
            if (item == null) return;
            if (System.Windows.Application.Current is App app && app.MainVM != null)
            {
                app.MainVM.ShowNotasConId(item.Id);   // ✅ ahora sí pasa el Id
            }
        }

        // 🆕 Ir a la pestaña Inventario y seleccionar el repuesto
        [RelayCommand]
        private void IrAInventario(int repuestoId)
        {
            if (System.Windows.Application.Current is App app && app.MainVM != null)
            {
                app.MainVM.ShowInventarioConId(repuestoId);
            }
        }

        // 🆕 Ir a la vista Inventario (sin seleccionar nada concreto)
        [RelayCommand]
        private void IrAInventarioGeneral()
        {
            if (System.Windows.Application.Current is App app && app.MainVM != null)
            {
                app.MainVM.ShowInventarioCommand.Execute(null);
            }
        }

        // 🆕 Ir a la pestaña Mantenimientos y seleccionar la tarea
        [RelayCommand]
        private void IrATareaConcreta(TareaUrgenteItem item)
        {
            if (item == null) return;
            if (System.Windows.Application.Current is App app && app.MainVM != null)
            {
                app.MainVM.ShowMantenimientosConId(item.Id);
            }
        }

        // 🆕 Ir a la vista Mantenimientos (sin seleccionar nada concreto)
        [RelayCommand]
        private void IrAMantenimientosGeneral()
        {
            if (System.Windows.Application.Current is App app && app.MainVM != null)
            {
                app.MainVM.ShowMantenimientosCommand.Execute(null);
            }
        }

        // ============================================================
        // KPIs
        // ============================================================
        private void CargarKPIs()
        {
            try
            {
                var hoy = DateTime.Today;

                PendientesCount = _db.GetCount("Mantenimientos", "Estado != 'Finalizado' AND IsDeleted = 0");
                CompletadosCount = _db.GetCount("Mantenimientos", "Estado = 'Finalizado' AND IsDeleted = 0");

                var tareasHoy = _db.GetConnection()
                    .Query<Mantenimiento>("SELECT * FROM Mantenimientos WHERE Estado != 'Finalizado' AND IsDeleted = 0")
                    .Where(x => x.FechaProgramada.HasValue &&
                                x.FechaProgramada.Value.Date == hoy)
                    .ToList();
                TareasHoyCount = tareasHoy.Count;

                var tareasRetrasadas = _db.GetConnection()
                    .Query<Mantenimiento>("SELECT * FROM Mantenimientos WHERE Estado != 'Finalizado' AND IsDeleted = 0")
                    .Where(x => x.FechaProgramada.HasValue &&
                                x.FechaProgramada.Value.Date < hoy)
                    .ToList();
                TareasRetrasadasCount = tareasRetrasadas.Count;

                StockBajoCount = _db.GetCount("Repuestos", "Stock <= Minimo AND IsDeleted = 0");
                RepuestosCount = _db.GetCount("Repuestos", "IsDeleted = 0");

                RecordatoriosCount = _db.GetCount("Recordatorios", "Activo = 1 AND IsDeleted = 0");

                NotasPendientesCount = _db.GetCount("Notas", "Completada = 0 AND IsDeleted = 0");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error KPIs: {ex.Message}");
            }
        }

        // ============================================================
        // Tareas urgentes (hoy + retrasadas + próximas)
        // ============================================================
        private void CargarTareasUrgentes()
        {
            var hoy = DateTime.Today;
            var proximaSemana = hoy.AddDays(7);

            var tareas = _db.GetConnection()
                .Query<Mantenimiento>(@"
            SELECT m.*, IFNULL(u.Nombre, '') AS NombreUbicacion
            FROM Mantenimientos m
            LEFT JOIN Ubicaciones u ON u.Id = m.UbicacionId
            WHERE m.Estado != 'Finalizado' AND m.IsDeleted = 0")
                .Where(x => x.FechaProgramada.HasValue &&
                            x.FechaProgramada.Value.Date <= proximaSemana)
                .OrderBy(x => x.FechaProgramada)
                .Take(50)
                .ToList();

            var items = tareas
                .Where(x => x.FechaProgramada.HasValue)
                .Select(x =>
                {
                    var fecha = x.FechaProgramada!.Value;
                    string estado;
                    if (fecha.Date < hoy)
                        estado = "Retrasada";
                    else if (fecha.Date == hoy)
                        estado = "Urgente";
                    else
                        estado = "Programada";

                    return new TareaUrgenteItem
                    {
                        Id = x.Id,
                        NombreUbicacion = x.NombreUbicacion ?? "",
                        Descripcion = x.Descripcion ?? "",
                        FechaProgramada = x.FechaProgramada,
                        Estado = estado,
                        IsOverdue = estado == "Retrasada",
                        UrgenteBD = x.Urgente == 1,
                        EsRecurrente = x.RecordatorioId.HasValue && x.RecordatorioId.Value > 0,
                        EsUrgenteBD = x.Urgente == 1
                    };
                }).ToList();

            TareasUrgentes = new ObservableCollection<TareaUrgenteItem>(items);
        }

        // ============================================================
        // Próximos recordatorios activos
        // ============================================================
        private void CargarProximosRecordatorios()
        {
            try
            {
                var hoy = DateTime.Today;

                var recs = _db.GetConnection()
                    .Query<Recordatorio>(@"
                        SELECT r.*, IFNULL(u.Nombre, '') AS NombreUbicacion
                        FROM Recordatorios r
                        LEFT JOIN Ubicaciones u ON u.Id = r.UbicacionId")
                    .Where(x => x.Activo && !x.IsDeleted)
                    .OrderBy(x => x.Fecha)
                    .Take(10)
                    .ToList();

                var items = recs.Select(x =>
                {
                    int dias = (int)Math.Ceiling((x.Fecha.Date - hoy).TotalDays);
                    string venceTexto;
                    if (dias < 0) venceTexto = $"Vencido ({Math.Abs(dias)}d)";
                    else if (dias == 0) venceTexto = "Hoy";
                    else if (dias == 1) venceTexto = "Mañana";
                    else venceTexto = $"En {dias} días";

                    return new RecordatorioItem
                    {
                        Id = x.Id,
                        Descripcion = x.Descripcion ?? "",
                        Periodicidad = x.Periodicidad ?? "Único",
                        Ubicacion = x.NombreUbicacion ?? "",   // 🆕
                        VenceTexto = venceTexto
                    };
                }).ToList();

                ProximosRecordatorios = new ObservableCollection<RecordatorioItem>(items);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error recordatorios: {ex.Message}");
            }
        }

        // ============================================================
        // 🆕 NOTAS PRÓXIMAS (pendientes)
        // ============================================================
        private void CargarNotasProximas()
        {
            try
            {
                var hoy = DateTime.Today;

                var notasList = _db.GetNotas() ?? new List<Notas>();

                var items = notasList
                    .Where(x => !x.Completada && !x.IsDeleted)
                    .OrderBy(x => x.Fecha)
                    .ThenBy(x => x.Hora)
                    .Take(10)
                    .Select(x =>
                    {
                        DateTime fecha;
                        if (!DateTime.TryParse(x.Fecha, out fecha))
                            fecha = hoy;

                        int dias = (int)Math.Ceiling((fecha.Date - hoy).TotalDays);

                        string venceTexto;
                        string venceColor;
                        if (dias < 0)
                        {
                            venceTexto = $"Retrasada ({Math.Abs(dias)}d)";
                            venceColor = "#dc2626";
                        }
                        else if (dias == 0)
                        {
                            venceTexto = "Hoy";
                            venceColor = "#f59e0b";
                        }
                        else if (dias == 1)
                        {
                            venceTexto = "Mañana";
                            venceColor = "#f59e0b";
                        }
                        else
                        {
                            venceTexto = $"En {dias} días";
                            venceColor = "#64748b";
                        }

                        string colorPrioridad = "#64748b";
                        if (x.Prioridad == "alta") colorPrioridad = "#dc2626";
                        else if (x.Prioridad == "media") colorPrioridad = "#f59e0b";
                        else if (x.Prioridad == "baja") colorPrioridad = "#10b981";

                        return new NotaProximaItem
                        {
                            Id = x.Id,
                            Titulo = x.Titulo ?? "",
                            Descripcion = x.Descripcion ?? "",
                            Ubicacion = x.NombreUbicacion ?? "",
                            VenceTexto = venceTexto,
                            VenceColor = venceColor,
                            PrioridadColor = colorPrioridad,
                            PausadoHastaTexto = x.PausadoHastaTexto,   // 🆕
                            EstaPausado = x.EstaPausado                 // 🆕
                        };
                    }).ToList();

                NotasProximas = new ObservableCollection<NotaProximaItem>(items);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error notas próximas: {ex.Message}");
            }
        }

        // ============================================================
        // Productos con stock bajo
        // ============================================================
        private void CargarProductosStockBajo()
        {
            try
            {
                var reps = _db.GetConnection()
                    .Query<Repuesto>("SELECT * FROM Repuestos WHERE IsDeleted = 0")
                    .Where(x => x.Stock <= x.Minimo)
                    .OrderBy(x => x.Stock)
                    .ToList();

                var items = reps.Select(x => new ProductoStockBajoItem
                {
                    Id= x.Id,
                    Codigo = x.Codigo ?? "",
                    Nombre = x.Nombre ?? "",
                    StockTexto = $"{x.Stock} / {x.Minimo} uds"
                }).ToList();

                ProductosStockBajo = new ObservableCollection<ProductoStockBajoItem>(items);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error stock: {ex.Message}");
            }
        }

        // ============================================================
        // Gráfico de barras · Mantenimientos por mes
        // ============================================================
        private void CargarMantenimientosPorMes()
        {
            try
            {
                var hace12 = DateTime.Today.AddMonths(-11);
                var inicioMes = new DateTime(hace12.Year, hace12.Month, 1);

                var filas = _db.GetConnection().Query<dynamic>(@"
                    SELECT strftime('%Y-%m', Fecha) AS Mes, COUNT(*) AS Total
                    FROM Mantenimientos
                    WHERE IsDeleted = 0
                      AND Fecha IS NOT NULL
                      AND date(Fecha) >= date(@inicio)
                    GROUP BY Mes
                    ORDER BY Mes",
                    new { inicio = inicioMes.ToString("yyyy-MM-dd") }).ToList();

                var meses = new List<BarraMesItem>();
                for (int i = 0; i < 12; i++)
                {
                    var mes = inicioMes.AddMonths(i);
                    string clave = mes.ToString("yyyy-MM");
                    int total = 0;

                    var fila = filas.FirstOrDefault(f => (string)f.Mes == clave);
                    if (fila != null) total = (int)(long)fila.Total;

                    meses.Add(new BarraMesItem
                    {
                        Etiqueta = mes.ToString("MMM", new System.Globalization.CultureInfo("es-ES")).TrimEnd('.'),
                        Total = total
                    });
                }

                int max = meses.Count > 0 ? meses.Max(m => m.Total) : 0;
                if (max == 0) max = 1;
                foreach (var m in meses)
                    m.AlturaPorcentaje = (double)m.Total / max * 100.0;

                MantenimientosPorMes = new ObservableCollection<BarraMesItem>(meses);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error gráfico meses: {ex.Message}");
            }
        }
    }

    // ============================================================
    // Clases auxiliares
    // ============================================================
    public class TareaUrgenteItem
    {
        public int Id { get; set; }
        public string NombreUbicacion { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public DateTime? FechaProgramada { get; set; }
        public bool IsOverdue { get; set; }
        public string Estado { get; set; } = "Programada";
        public bool UrgenteBD { get; set; }
        public bool EsRecurrente { get; set; }
        public bool EsUrgenteBD { get; set; }

        public string TipoTexto =>
            EsUrgenteBD ? "Urgente"
          : EsRecurrente ? "Programada"
          : "Normal";

        // 🆕 Texto formateado "📍 Habitación 102" (vacío si no hay ubicación)
        public string UbicacionTexto =>
            string.IsNullOrWhiteSpace(NombreUbicacion) ? "" : $"📍 {NombreUbicacion}";
    }

    public class RecordatorioItem
    {
        public int Id { get; set; }
        public string Descripcion { get; set; } = "";
        public string Periodicidad { get; set; } = "";
        public string Ubicacion { get; set; } = "";      // 🆕
        public string VenceTexto { get; set; } = "";
        public bool EstaSeleccionado { get; set; }

        // 🆕 Para mostrar "🔄 Mensual · 📍 Cocina"
        public string PeriodicidadConUbicacion
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Ubicacion))
                    return Periodicidad;
                return $"{Periodicidad} · 📍 {Ubicacion}";
            }
        }
    }

    // 🆕
    public class NotaProximaItem
    {
        public int Id { get; set; }
        public string Titulo { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public string Ubicacion { get; set; } = "";
        public string VenceTexto { get; set; } = "";
        public string VenceColor { get; set; } = "#64748b";
        public string PrioridadColor { get; set; } = "#64748b";
        public string PausadoHastaTexto { get; set; } = "";
        public bool EstaPausado { get; set; }

        public string UbicacionTexto =>
    string.IsNullOrWhiteSpace(Ubicacion) ? "" : $"📍 {Ubicacion}";
    }

    public class ProductoStockBajoItem
    {
        public int Id { get; set; }

        public string Codigo { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string StockTexto { get; set; } = "";
    }

    public class BarraMesItem
    {
        public string Etiqueta { get; set; } = "";
        public int Total { get; set; }
        public double AlturaPorcentaje { get; set; }
    }
}