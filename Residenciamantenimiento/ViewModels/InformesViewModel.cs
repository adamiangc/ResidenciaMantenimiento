using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Services;
using System;
using System.Collections.ObjectModel;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class InformesViewModel : ObservableObject
    {
        private readonly Services.DatabaseService _db;

        [ObservableProperty] private DateTime? _fechaInicio;
        [ObservableProperty] private DateTime? _fechaFin;
        [ObservableProperty] private string _informeSeleccionado = "";
        [ObservableProperty] private DataTable _datosInforme = new DataTable();
        [ObservableProperty] private bool _hayVistaPreviaActiva;
        [ObservableProperty] private bool _modoFichaUbicacion;
        [ObservableProperty] private bool _soloFinalizadosInforme;

        public string TituloFichaActual =>
    $"🏢 Ficha · {VariablesGlobales.UbicacionNombreSeleccionada ?? "Ubicación"}";

        [ObservableProperty]
        private ObservableCollection<string> _tiposInforme = new()
        {
            "📍 Resumen por Ubicaciones",
            "📦 Estado de Stock Crítico",
            "🔔 Cumplimiento de Preventivos",
            "📋 Listado de Mantenimientos"
        };

        // Propiedad para saber si mostrar filtros de fecha
        // Usa Contains para funcionar con o sin emojis
        public bool EsInformeTemporal =>
      InformeSeleccionado?.Contains("Cumplimiento de Preventivos") == true ||
      InformeSeleccionado?.Contains("Ficha Técnica por Ubicación") == true ||
      InformeSeleccionado?.Contains("Listado de Mantenimientos") == true;

        public InformesViewModel()
        {
            _db = App.Database;

            if (VariablesGlobales.DebeCargarAutomaticamente)
            {
                if (VariablesGlobales.UbicacionIdSeleccionada.HasValue)
                {
                    // Modo especial: ficha desde Ubicaciones
                    ModoFichaUbicacion = true;
                    FechaInicio = null;
                    FechaFin = null;
                }
                else
                {
                    FechaInicio = VariablesGlobales.FechaInicioFiltro;
                    FechaFin = VariablesGlobales.FechaFinFiltro;
                    InformeSeleccionado = ResolverNombreConEmoji(VariablesGlobales.InformePorDefecto);

                    // 🆕 Recoger el flag de "solo finalizados" que viene de Historial
                    SoloFinalizadosInforme = VariablesGlobales.SoloFinalizadosInforme;
                }
                VariablesGlobales.DebeCargarAutomaticamente = false;
                CargarDatos();
            }
            else
            {
                // Modo normal: sin ficha
                InformeSeleccionado = TiposInforme[0];
                OnPropertyChanged(nameof(InformeSeleccionado));
            }
        }

        partial void OnInformeSeleccionadoChanged(string value)
        {
            // 🆕 Si el usuario cambia el combo manualmente, salimos del modo ficha
            if (ModoFichaUbicacion)
            {
                ModoFichaUbicacion = false;
            }

            OnPropertyChanged(nameof(EsInformeTemporal));
            CargarDatos();
        }

        partial void OnFechaInicioChanged(DateTime? value) => CargarDatos();
        partial void OnFechaFinChanged(DateTime? value) => CargarDatos();

        [RelayCommand]
        private void CargarDatos()
        {
            // 🔵 Modo ficha: viene desde Ubicaciones
            if (ModoFichaUbicacion && VariablesGlobales.UbicacionIdSeleccionada.HasValue)
            {
                var dtOriginal = _db.GetDetalleMantenimientoUbicacion(
                    VariablesGlobales.UbicacionIdSeleccionada.Value,
                    FechaInicio,
                    FechaFin);

                // 🆕 Si no hay mantenimientos, construimos un DataTable nuevo
                //    (no reutilizamos el vacío porque sus columnas son de tipo byte[])
                if (dtOriginal == null || dtOriginal.Rows.Count == 0)
                {
                    var aviso = new DataTable();
                    aviso.Columns.Add("FECHA", typeof(string));
                    aviso.Columns.Add("TAREA", typeof(string));
                    aviso.Columns.Add("TÉCNICO", typeof(string));
                    aviso.Columns.Add("TIPO", typeof(string));
                    aviso.Columns.Add("URGENTE", typeof(string));
                    aviso.Columns.Add("ESTADO", typeof(string));

                    aviso.Rows.Add(
                        "—",
                        $"⚠️ Esta ubicación no tiene mantenimientos registrados.",
                        "—",
                        "—",
                        "—",
                        "—"
                    );

                    DatosInforme = aviso;
                }
                else
                {
                    DatosInforme = dtOriginal;
                }

                ActualizarVistaPreviaSilenciosa();
                return;
            }
            if (string.IsNullOrEmpty(InformeSeleccionado)) return;

            // 🆕 Usamos Contains para que funcione con o sin emojis
            if (InformeSeleccionado.Contains("Resumen por Ubicaciones"))
            {
                DatosInforme = _db.GetInformeUbicaciones();
            }
            else if (InformeSeleccionado.Contains("Estado de Stock Crítico"))
            {
                DatosInforme = _db.GetInformeStock();
            }
            else if (InformeSeleccionado.Contains("Cumplimiento de Preventivos"))
            {
                if (FechaInicio.HasValue || FechaFin.HasValue)
                {
                    DatosInforme = _db.GetInformePreventivos(FechaInicio, FechaFin);
                }
                else
                {
                    // 🆕 Sin fechas: creamos un DataTable con las MISMAS columnas que el informe real
                    //    (así WPF no tiene que regenerar columnas y el DataGrid lo pinta bien)
                    var aviso = new DataTable();
                    aviso.Columns.Add("FECHA", typeof(string));
                    aviso.Columns.Add("UBICACIÓN", typeof(string));
                    aviso.Columns.Add("TIPO", typeof(string));
                    aviso.Columns.Add("TAREA", typeof(string));
                    aviso.Columns.Add("TÉCNICO", typeof(string));
                    aviso.Columns.Add("ESTADO", typeof(string));

                    aviso.Rows.Add(
                        "—",
                        "—",
                        "—",
                       "⚠️ Selecciona al menos una fecha (INICIO o FIN) para ver los preventivos.",
                        "—",
                        "—"
                    );

                    DatosInforme = aviso;
                }
            }
            else if (InformeSeleccionado.Contains("Ficha Técnica por Ubicación"))
            {
                if (VariablesGlobales.UbicacionIdSeleccionada.HasValue)
                {
                    DatosInforme = _db.GetDetalleMantenimientoUbicacion(VariablesGlobales.UbicacionIdSeleccionada.Value, FechaInicio, FechaFin);
                }
            }
            else if (InformeSeleccionado.Contains("Listado de Mantenimientos"))
            {
                DatosInforme = _db.GetInformeMantenimientos(
                    FechaInicio,
                    FechaFin,
                    SoloFinalizadosInforme);
            }

            // Refrescar la vista previa si ya estaba activa
            ActualizarVistaPreviaSilenciosa();
        }


        [RelayCommand]
        private void VerVistaPrevia()
        {
            if (DatosInforme == null || DatosInforme.Rows.Count == 0)
            {
                string mensaje = ModoFichaUbicacion
                    ? $"La ubicación '{VariablesGlobales.UbicacionNombreSeleccionada}' no tiene mantenimientos registrados."
                    : "No hay datos para mostrar. Selecciona un tipo de informe y ajusta los filtros.";

                MessageBox.Show(mensaje, "Sin datos", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Residencia_Preview");
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                LimpiarPreviewAntiguas(folder);
                string tempPath = Path.Combine(folder, $"temp_report_{DateTime.Now:HHmmssfff}.pdf");

                string tituloInforme = ModoFichaUbicacion
      ? $"Ficha Técnica · {VariablesGlobales.UbicacionNombreSeleccionada}"
      : InformeSeleccionado;

                string subtitulo = ConstruirSubtituloInforme();
                ReportService.GenerarCualquierInforme(tempPath, tituloInforme, subtitulo, DatosInforme);

                var view = Application.Current.Windows.OfType<Window>()
                    .Select(w => EncontrarControl<Views.InformesView>(w))
                    .FirstOrDefault(v => v != null);

                view?.ActualizarVisor(tempPath);

                // ✅ Marcar que hay vista previa activa (para auto-refresh al cambiar combo/fechas)
                HayVistaPreviaActiva = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al generar vista previa: {ex.Message}");
            }
        }

        [RelayCommand]
        private void ExportarFinal()
        {
            if (DatosInforme == null || DatosInforme.Rows.Count == 0) return;

            var saveFileDialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PDF|*.pdf",
                FileName = $"Informe_{InformeSeleccionado.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd}"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                string subtitulo = ConstruirSubtituloInforme();
                ReportService.GenerarCualquierInforme(saveFileDialog.FileName, InformeSeleccionado, subtitulo, DatosInforme);
                Process.Start(new ProcessStartInfo(saveFileDialog.FileName) { UseShellExecute = true });
            }
        }

        [RelayCommand]
        private void LimpiarVistaPrevia()
        {
            System.Diagnostics.Debug.WriteLine("[Limpiar] Ejecutando reset amigable...");

            // 1. Salir del modo ficha
            ModoFichaUbicacion = false;
            VariablesGlobales.UbicacionIdSeleccionada = null;
            VariablesGlobales.UbicacionNombreSeleccionada = string.Empty;

            // 2. Quitar vista previa activa
            HayVistaPreviaActiva = false;

            // 3. Limpiar filtros de fecha (dispara CargarDatos con el informe actual)
            FechaInicio = null;
            FechaFin = null;

            // 4. Resetear el combo al primer informe (dispara CargarDatos otra vez)
            if (TiposInforme != null && TiposInforme.Count > 0)
            {
                InformeSeleccionado = TiposInforme[0];
            }

            // 5. Ocultar el PDF en la vista
            var view = Application.Current.Windows.OfType<Window>()
                .Select(w => EncontrarControl<Views.InformesView>(w))
                .FirstOrDefault(v => v != null);

            view?.LimpiarControlNavegador();

            System.Diagnostics.Debug.WriteLine("[Limpiar] Reset completado");
        }

        [RelayCommand]
        private void LimpiarFechas()
        {
            System.Diagnostics.Debug.WriteLine("[LimpiarFechas] Reset de fechas");

            // Poner fechas a null. Cada asignación dispara CargarDatos()
            FechaInicio = null;
            FechaFin = null;
        }

        // Limpia PDFs temporales antiguos (más de 1 hora) en la carpeta de preview
        private static void LimpiarPreviewAntiguas(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                var limite = DateTime.Now.AddHours(-1);
                var viejos = Directory.GetFiles(folder, "temp_report_*.pdf")
                    .Where(f => File.GetLastWriteTime(f) < limite);

                foreach (var f in viejos)
                {
                    try { File.Delete(f); } catch { /* si está bloqueado, ignorar */ }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Informes] Error al limpiar previews: {ex.Message}");
            }
        }

        private T? EncontrarControl<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T target) return target;
                var result = EncontrarControl<T>(child);
                if (result != null) return result;
            }
            return null;
        }

        // Refresca el PDF solo si ya hay una vista previa abierta (sin mostrar MessageBox)
        private void ActualizarVistaPreviaSilenciosa()
        {
            if (!HayVistaPreviaActiva) return;

            // Buscar la vista para poder limpiar o actualizar el visor
            var view = Application.Current.Windows.OfType<Window>()
                .Select(w => EncontrarControl<Views.InformesView>(w))
                .FirstOrDefault(v => v != null);

            if (DatosInforme == null || DatosInforme.Rows.Count == 0)
            {
                view?.LimpiarControlNavegador();
                return;
            }

            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Residencia_Preview");
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

                LimpiarPreviewAntiguas(folder);

                string tempPath = Path.Combine(folder, $"temp_report_{DateTime.Now:HHmmssfff}.pdf");

                string subtitulo = ConstruirSubtituloInforme();
                string tituloInforme = ModoFichaUbicacion
                    ? $"Ficha Técnica · {VariablesGlobales.UbicacionNombreSeleccionada}"
                    : InformeSeleccionado;

                ReportService.GenerarCualquierInforme(tempPath, tituloInforme, subtitulo, DatosInforme);

                view?.ActualizarVisor(tempPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Informes] Error al refrescar vista previa: {ex.Message}");
            }
        }


        /// <summary>
        /// Devuelve el nombre del informe con emoji a partir de un nombre sin emoji.
        /// Si no encuentra coincidencia, devuelve el primero de la lista.
        /// </summary>
        private string ResolverNombreConEmoji(string nombreSinEmoji)
        {
            if (string.IsNullOrWhiteSpace(nombreSinEmoji))
                return TiposInforme.FirstOrDefault() ?? "";

            var encontrado = TiposInforme.FirstOrDefault(t =>
                t.Contains(nombreSinEmoji, StringComparison.OrdinalIgnoreCase));

            return encontrado ?? TiposInforme.FirstOrDefault() ?? nombreSinEmoji;
        }

        /// <summary>
        /// Construye el subtítulo del informe según su tipo y los filtros activos.
        /// </summary>
        private string ConstruirSubtituloInforme()
        {
            // Modo ficha: mostrar el nombre de la ubicación
            if (ModoFichaUbicacion && VariablesGlobales.UbicacionIdSeleccionada.HasValue)
            {
                string nombreUbic = VariablesGlobales.UbicacionNombreSeleccionada ?? "";
                string fechas = ConstruirSubtituloFechas();
                return string.IsNullOrEmpty(fechas)
                    ? $"Ubicación: {nombreUbic}"
                    : $"Ubicación: {nombreUbic} · {fechas}";
            }

            if (string.IsNullOrEmpty(InformeSeleccionado))
                return "";

            // Rango de fechas si aplica
            string rangoFechas = ConstruirSubtituloFechas();

            if (InformeSeleccionado.Contains("Resumen por Ubicaciones"))
                return $"Total: {DatosInforme?.Rows.Count ?? 0} ubicación(es)";

            if (InformeSeleccionado.Contains("Estado de Stock Crítico"))
                return $"Total: {DatosInforme?.Rows.Count ?? 0} repuesto(s) bajo mínimo";

            if (InformeSeleccionado.Contains("Cumplimiento de Preventivos"))
                return rangoFechas;

            if (InformeSeleccionado.Contains("Listado de Mantenimientos"))
                return rangoFechas;

            if (InformeSeleccionado.Contains("Ficha Técnica por Ubicación"))
                return rangoFechas;

            return rangoFechas;
        }

        /// <summary>
        /// Construye el subtítulo con el rango de fechas activo (o vacío si no hay filtro).
        /// </summary>
        private string ConstruirSubtituloFechas()
        {
            bool hayInicio = FechaInicio.HasValue;
            bool hayFin = FechaFin.HasValue;

            if (!hayInicio && !hayFin) return "";

            if (hayInicio && hayFin)
                return $"Desde {FechaInicio:dd/MM/yyyy} · Hasta {FechaFin:dd/MM/yyyy}";

            if (hayInicio)
                return $"Desde {FechaInicio:dd/MM/yyyy}";

            return $"Hasta {FechaFin:dd/MM/yyyy}";
        }
    }
}