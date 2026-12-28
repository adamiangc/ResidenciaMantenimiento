using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using ResidenciaMantenimiento.Views;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class CalendarioViewModel : ObservableObject
    {
        private readonly Services.DatabaseService _db;

        [ObservableProperty] private DateTime _mesVisualizado;
        [ObservableProperty] private string _nombreMesAnio = string.Empty;
        [ObservableProperty] private DiaCalendario? _diaSeleccionado;

        public ObservableCollection<TareaCalendario> TareasDiaSeleccionado { get; } = new();
        public ObservableCollection<DiaCalendario> Dias { get; } = new();

        public CalendarioViewModel()
        {
            _db = App.Database;
            MesVisualizado = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            GenerarCalendario();
            // Seleccionamos hoy por defecto al entrar
            DiaSeleccionado = Dias.FirstOrDefault(d => d.Fecha.Date == DateTime.Today.Date);
        }

        [RelayCommand]
        public void GenerarCalendario()
        {
            NombreMesAnio = MesVisualizado.ToString("MMMM yyyy").ToUpper();

            // Guardamos qué fecha estaba seleccionada antes de limpiar
            DateTime? fechaPrevia = DiaSeleccionado?.Fecha;

            Dias.Clear();
            DateTime primerDiaMes = new DateTime(MesVisualizado.Year, MesVisualizado.Month, 1);
            int offset = ((int)primerDiaMes.DayOfWeek - 1 + 7) % 7;
            DateTime fechaInicioCuadricula = primerDiaMes.AddDays(-offset);

            var mantenimientos = _db.GetMantenimientosCompletos();
            var recordatorios = _db.GetRecordatorios();

            for (int i = 0; i < 42; i++)
            {
                DateTime fechaActual = fechaInicioCuadricula.AddDays(i);
                Dias.Add(new DiaCalendario
                {
                    Fecha = fechaActual,
                    EsMesActual = fechaActual.Month == MesVisualizado.Month,
                    TieneMantenimientos = mantenimientos.Any(m => m.FechaProgramada?.Date == fechaActual.Date),
                    TieneRecordatorios = recordatorios.Any(r => r.Fecha.Date == fechaActual.Date),
                    TieneUrgentes = mantenimientos.Any(m => m.FechaProgramada?.Date == fechaActual.Date && m.Urgente == 1 && m.Estado != "Finalizado")
                });
            }

            // REFRESH: Volvemos a seleccionar la fecha para que la lista de tareas se cargue
            DiaSeleccionado = Dias.FirstOrDefault(d => d.Fecha.Date == (fechaPrevia?.Date ?? DateTime.Today.Date));
        }

        // --- NUEVA FUNCIÓN: INFORME MENSUAL RÁPIDO ---
        [RelayCommand]
        private void GenerarInformeMensual()
        {
            // Calculamos el rango del mes que se está viendo en el calendario
            DateTime inicio = new DateTime(MesVisualizado.Year, MesVisualizado.Month, 1);
            DateTime fin = inicio.AddMonths(1).AddDays(-1);

            // Configuramos el "puente" de datos para la pantalla de informes
            VariablesGlobales.FechaInicioFiltro = inicio;
            VariablesGlobales.FechaFinFiltro = fin;
            VariablesGlobales.DebeCargarAutomaticamente = true;

            // Navegamos a la pestaña de Informes
            if (Application.Current.MainWindow.DataContext is MainViewModel mainVM)
            {
                mainVM.ShowInformes();
            }
        }

        [RelayCommand]
        private void IrAHoy()
        {
            MesVisualizado = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            GenerarCalendario();
        }

        partial void OnDiaSeleccionadoChanged(DiaCalendario? value)
        {
            if (value == null)
            {
                TareasDiaSeleccionado.Clear();   // 🆕
                return;
            }
            CargarDetallesDia(value);
        }


        // ═══════════════════════════════════════════════════════
        //  🖨️ Informe mensual (con vista previa mejorada)
        // ═══════════════════════════════════════════════════════
        [RelayCommand]
        private void ImprimirInformeMes()
        {
            var inicio = new DateTime(MesVisualizado.Year, MesVisualizado.Month, 1);
            var fin = inicio.AddMonths(1).AddDays(-1);

            var tareasMes = _db.GetMantenimientosCompletos()
                .Where(m => m.FechaProgramada >= inicio && m.FechaProgramada <= fin)
                .OrderBy(m => m.FechaProgramada)
                .ThenByDescending(m => m.Urgente)
                .ToList();

            if (tareasMes.Count == 0)
            {
                MessageBox.Show("No hay tareas este mes para imprimir.", "Aviso",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            GenerarYMostrarInforme(
                tareasMes,
                $"Informe Mensual · {NombreMesAnio}",
                $"Informe_Mensual_{MesVisualizado:yyyyMM}.pdf"
            );
        }

        // ═══════════════════════════════════════════════════════
        //  🖨️ Informe diario (chuleta para el técnico)
        // ═══════════════════════════════════════════════════════
        [RelayCommand]
        private void ImprimirInformeDia()
        {
            if (DiaSeleccionado == null)
            {
                MessageBox.Show("Selecciona un día en el calendario.", "Aviso",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var fecha = DiaSeleccionado.Fecha.Date;

            var tareasDia = _db.GetMantenimientosCompletos()
                .Where(m => m.FechaProgramada?.Date == fecha)
                .ToList();

            if (tareasDia.Count == 0)
            {
                MessageBox.Show(
                    $"No hay tareas el {fecha:dd/MM/yyyy}.",
                    "Sin tareas", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                // Carpeta temporal
                string folder = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Residencia_Preview");

                if (!System.IO.Directory.Exists(folder))
                    System.IO.Directory.CreateDirectory(folder);

                string tempPath = System.IO.Path.Combine(
                    folder,
                    $"Chuleta_{fecha:yyyyMMdd}_{DateTime.Now:HHmmss}.pdf");

                // Generar chuleta con el nuevo método
                ReportService.GenerarChuletaDia(tempPath, fecha, tareasDia);

                // Abrir vista previa
                var ventana = new Views.VistaPreviaPdfWindow(
                    tempPath,
                    titulo: $"Tareas del día · {fecha:dd/MM/yyyy}",
                    nombreSugerido: $"Tareas_{fecha:yyyyMMdd}.pdf");

                ventana.Owner = Application.Current.MainWindow;
                ventana.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al generar la chuleta:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ═══════════════════════════════════════════════════════
        //  Helper común
        // ═══════════════════════════════════════════════════════
        private void GenerarYMostrarInforme(List<Mantenimiento> tareas, string titulo, string nombreArchivo)
        {
            try
            {
                // 1. Carpeta temporal
                string folder = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Residencia_Preview");

                if (!System.IO.Directory.Exists(folder))
                    System.IO.Directory.CreateDirectory(folder);

                string tempPath = System.IO.Path.Combine(
                    folder,
                    $"Temp_{DateTime.Now:HHmmssfff}.pdf");

                // 2. Convertir a DataTable
                var dt = new System.Data.DataTable();
                dt.Columns.Add("FECHA", typeof(string));
                dt.Columns.Add("HORA", typeof(string));
                dt.Columns.Add("UBICACIÓN", typeof(string));
                dt.Columns.Add("URGENTE", typeof(string));
                dt.Columns.Add("DESCRIPCIÓN", typeof(string));
                dt.Columns.Add("TÉCNICO", typeof(string));
                dt.Columns.Add("ESTADO", typeof(string));

                foreach (var t in tareas)
                {
                    string hora = "—";
                    if (t.FechaProgramada.HasValue && t.FechaProgramada.Value.TimeOfDay != TimeSpan.Zero)
                        hora = t.FechaProgramada.Value.ToString("HH:mm");

                    dt.Rows.Add(
                        t.FechaProgramada?.ToString("dd/MM/yyyy") ?? "—",
                        hora,
                        t.NombreUbicacion ?? "—",
                        t.Urgente == 1 ? "⚠️ SÍ" : "—",
                        t.Descripcion ?? "—",
                        t.Tecnico ?? "—",
                        t.Estado ?? "—"
                    );
                }

                // 3. Generar PDF
                ReportService.GenerarCualquierInforme(tempPath, titulo, dt);

                // 4. Abrir ventana de vista previa
                var ventana = new Views.VistaPreviaPdfWindow(
                    tempPath,
                    titulo: titulo,
                    nombreSugerido: nombreArchivo);

                ventana.Owner = Application.Current.MainWindow;
                ventana.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al generar el informe:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Actualización de la carga de detalles para detectar el estado
        private void CargarDetallesDia(DiaCalendario dia)
        {
            TareasDiaSeleccionado.Clear();
            var mantenimientos = _db.GetMantenimientosCompletos().Where(m => m.FechaProgramada?.Date == dia.Fecha.Date);
            foreach (var m in mantenimientos)
            {
                TareasDiaSeleccionado.Add(new TareaCalendario
                {
                    Id = m.Id,
                    Titulo = m.Urgente == 1 ? "⚠️ URGENTE" : "🛠️ Tarea",
                    Descripcion = m.Descripcion,
                    NombreUbicacion = m.NombreUbicacion,
                    EsUrgente = m.Urgente == 1,
                    IsFinalizado = m.Estado == "Finalizado" // <--- NUEVO
                });
            }
        }

        [RelayCommand]
        private void IrATareaConcreta(TareaCalendario? tarea)
        {
            if (tarea == null) return;
            if (System.Windows.Application.Current is App app && app.MainVM != null)
            {
                app.MainVM.ShowMantenimientosConId(tarea.Id);
            }
        }


        [RelayCommand] private void MesAnterior() { MesVisualizado = MesVisualizado.AddMonths(-1); GenerarCalendario(); }
        [RelayCommand] private void MesSiguiente() { MesVisualizado = MesVisualizado.AddMonths(1); GenerarCalendario(); }
    }

    // Clase TareaCalendario actualizada
    public class TareaCalendario
    {
        public int Id { get; set; }                    // 🆕
        public string Titulo { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string NombreUbicacion { get; set; } = string.Empty;
        public bool EsUrgente { get; set; }
        public bool IsFinalizado { get; set; }
    }



}