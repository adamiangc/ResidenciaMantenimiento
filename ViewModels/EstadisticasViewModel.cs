using ClosedXML.Excel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DocumentFormat.OpenXml.Spreadsheet;
using LiveCharts;
using LiveCharts.Wpf;
using Microsoft.Win32;
using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class EstadisticasViewModel : ObservableObject
    {
        private readonly Services.DatabaseService _db;

        // ── Filtros ──
        [ObservableProperty] private DateTime? _fechaInicio = DateTime.Today.AddMonths(-12);
        [ObservableProperty] private DateTime? _fechaFin = DateTime.Today;
        [ObservableProperty] private Ubicacion? _ubicacionSeleccionada;
        [ObservableProperty] private ObservableCollection<Ubicacion> _ubicaciones = new();

        // ── KPIs superiores ──
        [ObservableProperty] private int _totalMantenimientos;
        [ObservableProperty] private int _tareasCerradas;
        [ObservableProperty] private int _tareasAbiertas;
        [ObservableProperty] private double _ratioPreventivos;
        [ObservableProperty] private double _porcentajePreventivosCumplidos;

        // ── KPIs secundarios ──
        [ObservableProperty] private int _mantenimientosUrgentes;
        [ObservableProperty] private int _totalStockBajo;
        [ObservableProperty] private double _tiempoMedioRespuesta;
        [ObservableProperty] private int _reincidencias;
        [ObservableProperty] private double _porcentajeReincidencia;

        // ── Resumen ──
        [ObservableProperty] private string _resumenKpi = string.Empty;

        // ── Objetivo mensual (configurable) ──
        [ObservableProperty] private int _objetivoMensual = 30;

        // ── Gráficos ──
        public SeriesCollection SeriesCumplimientoMes { get; set; } = new();
        public SeriesCollection SeriesDonut { get; set; } = new();
        public SeriesCollection SeriesPorUrgencia { get; set; } = new();
        public ObservableCollection<string> EjeXMeses { get; } = new();
        public ObservableCollection<string> EjeXUbicaciones { get; } = new();

        // ── Tabla diagnóstico ──
        public ObservableCollection<UbicacionProblematicaItem> TopUbicacionesProblematicas { get; } = new();

        // ── Comandos ──
        public IRelayCommand RefrescarCommand { get; }
        public IRelayCommand ExportarExcelCommand { get; }

        private List<Mantenimiento> _ultimaListaFiltrada = new();

        [ObservableProperty] private int _preventivosFinalizados;
        [ObservableProperty] private int _preventivosTotales;

        public EstadisticasViewModel()
        {
            _db = App.Database;
            RefrescarCommand = new RelayCommand(RefrescarDatos);
            ExportarExcelCommand = new RelayCommand(ExportarExcel);
            CargarUbicaciones();
            RefrescarDatos();
        }

        private void CargarUbicaciones()
        {
            var ubi = _db.GetUbicacionesActivas();
            Ubicaciones.Clear();
            Ubicaciones.Add(new Ubicacion { Id = 0, Nombre = "Todas" });
            foreach (var u in ubi) Ubicaciones.Add(u);
            UbicacionSeleccionada = Ubicaciones.FirstOrDefault();
        }

        private void RefrescarDatos()
        {
            Task.Run(() =>
            {
                int? ubId = (UbicacionSeleccionada?.Id ?? 0) > 0 ? UbicacionSeleccionada!.Id : (int?)null;
                var lista = _db.GetMantenimientosFiltrados(FechaInicio, FechaFin, ubId);
                _ultimaListaFiltrada = lista;

                // ── KPIs principales ──
                TotalMantenimientos = lista.Count;
                TareasCerradas = lista.Count(m => m.Estado == "Finalizado");
                TareasAbiertas = TotalMantenimientos - TareasCerradas;
                MantenimientosUrgentes = lista.Count(m => m.Urgente == 1);
                TotalStockBajo = _db.GetCount("Repuestos", "Stock <= Minimo AND IsDeleted = 0");

                var preventivos = lista.Where(m => m.Tipo == "Preventivo").ToList();

                RatioPreventivos = lista.Any()
                    ? Math.Round((double)preventivos.Count / lista.Count * 100, 0)
                    : 0;

                PorcentajePreventivosCumplidos = preventivos.Any()
                    ? Math.Round((double)preventivos.Count(m => m.Estado == "Finalizado") / preventivos.Count * 100, 0)
                    : 0;
                // Asignar totales para el donut
                PreventivosTotales = preventivos.Count;
                PreventivosFinalizados = preventivos.Count(m => m.Estado == "Finalizado");

                // Tiempo medio respuesta
                var completados = lista
                    .Where(m => m.Estado == "Finalizado" && m.Fecha.HasValue && m.FechaModificacion > m.Fecha)
                    .ToList();
                TiempoMedioRespuesta = completados.Any()
                    ? Math.Round(completados.Average(m => (m.FechaModificacion - m.Fecha!.Value).TotalDays), 1)
                    : 0;

                // Reincidencias
                var correctivos = lista.Where(m => m.Tipo == "Correctivo").ToList();
                var correctivosPorUbicacion = correctivos
                    .Where(m => m.UbicacionId > 0)
                    .GroupBy(m => m.UbicacionId)
                    .Where(g => g.Count() > 1)
                    .ToList();
                Reincidencias = correctivosPorUbicacion.Sum(g => g.Count() - 1);
                PorcentajeReincidencia = correctivos.Any()
                    ? Math.Round((double)Reincidencias / correctivos.Count * 100, 0)
                    : 0;

                ResumenKpi = $"Período: {FechaInicio:dd/MM/yyyy} — {FechaFin:dd/MM/yyyy}";

                App.Current.Dispatcher.Invoke(() =>
                {
                    CargarGraficoCumplimientoMes(lista);
                    CargarGraficoDonut(lista);
                    CargarGraficoPorUrgencia(lista);
                    CargarTablaProblematicas(lista);
                });
            });
        }

        /// <summary>
        /// Gráfico de barras: tareas finalizadas por mes + línea de objetivo.
        /// </summary>
        private void CargarGraficoCumplimientoMes(List<Mantenimiento> mantenimientos)
        {
            SeriesCumplimientoMes.Clear();
            EjeXMeses.Clear();

            // ── Rango de meses, con soporte para fechas nulas y límite de 12 meses ──
            var finReal = FechaFin ?? DateTime.Today;
            var inicioReal = FechaInicio ?? finReal.AddMonths(-12);

            // Si el rango es mayor de 12 meses, recortar a los últimos 12
            if ((finReal.Year - inicioReal.Year) * 12 + (finReal.Month - inicioReal.Month) > 11)
            {
                inicioReal = finReal.AddMonths(-11);
            }

            var meses = new List<DateTime>();
            var cursor = new DateTime(inicioReal.Year, inicioReal.Month, 1);
            var fin = new DateTime(finReal.Year, finReal.Month, 1);
            while (cursor <= fin)
            {
                meses.Add(cursor);
                cursor = cursor.AddMonths(1);
            }

            // ── Etiquetas del eje X: con año si el rango abarca dos años distintos ──
            bool rangoConAnio = meses.Any() && meses.First().Year != meses.Last().Year;

            var cerradas = new ChartValues<int>();
            var abiertas = new ChartValues<int>();
            var objetivo = new ChartValues<int>();

            foreach (var mes in meses)
            {
                // Etiqueta: "ene" o "ene/26" según el rango
                EjeXMeses.Add(
                    rangoConAnio
                        ? mes.ToString("MMM/yy", new System.Globalization.CultureInfo("es-ES")).TrimEnd('.')
                        : mes.ToString("MMM", new System.Globalization.CultureInfo("es-ES")).TrimEnd('.')
                );

                var delMes = mantenimientos.Where(m =>
                    m.Fecha.HasValue &&
                    m.Fecha.Value.Year == mes.Year &&
                    m.Fecha.Value.Month == mes.Month).ToList();

                cerradas.Add(delMes.Count(m => m.Estado == "Finalizado"));
                abiertas.Add(delMes.Count(m => m.Estado != "Finalizado"));
                objetivo.Add(ObjetivoMensual);
            }

            SeriesCumplimientoMes.Add(new ColumnSeries
            {
                Title = "Cerradas",
                Values = cerradas,
                Fill = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                DataLabels = true,
                FontSize = 10
            });

            SeriesCumplimientoMes.Add(new ColumnSeries
            {
                Title = "Abiertas",
                Values = abiertas,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xF5, 0x9E, 0x0B)),
                DataLabels = true,
                FontSize = 10
            });

            SeriesCumplimientoMes.Add(new LineSeries
            {
                Title = $"Objetivo ({ObjetivoMensual})",
                Values = objetivo,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xDC, 0x26, 0x26)),
                StrokeThickness = 2,
                Fill = System.Windows.Media.Brushes.Transparent,
                PointGeometry = null,
                LineSmoothness = 0
            });
        }
        /// <summary>
        /// Donut grande con % de preventivos cumplidos en el centro.
        /// </summary>
        private void CargarGraficoDonut(List<Mantenimiento> mantenimientos)
        {
            SeriesDonut.Clear();

            double valor = PorcentajePreventivosCumplidos;
            double resto = 100 - valor;

            SeriesDonut.Add(new PieSeries
            {
                Title = "Cumplido",
                Values = new ChartValues<double> { valor },
                DataLabels = false,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x10, 0xB9, 0x81))  // verde
                
            });

            SeriesDonut.Add(new PieSeries
            {
                Title = "Pendiente",
                Values = new ChartValues<double> { resto },
                DataLabels = false,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE2, 0xE8, 0xF0))  // gris claro
                
            });
        }

        /// <summary>
        /// Barras agrupadas: Top 5 ubicaciones, con 2 barras (cerradas y abiertas).
        /// </summary>
        private void CargarGraficoPorUrgencia(List<Mantenimiento> mantenimientos)
        {
            SeriesPorUrgencia.Clear();
            EjeXUbicaciones.Clear();

            var top = mantenimientos
                .GroupBy(m => m.NombreUbicacion ?? "Sin ubicación")
                .Select(g => new { Nombre = g.Key, Total = g.Count() })
                .OrderByDescending(x => x.Total)
                .Take(5)
                .ToList();

            var cerradas = new ChartValues<int>();
            var abiertas = new ChartValues<int>();

            foreach (var item in top)
            {
                EjeXUbicaciones.Add(item.Nombre);
                var tareas = mantenimientos.Where(m => (m.NombreUbicacion ?? "Sin ubicación") == item.Nombre);
                cerradas.Add(tareas.Count(m => m.Estado == "Finalizado"));
                abiertas.Add(tareas.Count(m => m.Estado != "Finalizado"));
            }

            SeriesPorUrgencia.Add(new ColumnSeries
            {
                Title = "Cerradas",
                Values = cerradas,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x10, 0xB9, 0x81)),
                DataLabels = true,
                FontSize = 10
            });

            SeriesPorUrgencia.Add(new ColumnSeries
            {
                Title = "Abiertas",
                Values = abiertas,
                Fill = new SolidColorBrush(Color.FromRgb(0xEA, 0x58, 0x0C)),
                DataLabels = true,
                FontSize = 10
            });
        }

        private void CargarTablaProblematicas(List<Mantenimiento> mantenimientos)
        {
            TopUbicacionesProblematicas.Clear();

            var agrupadas = mantenimientos
                .GroupBy(m => m.NombreUbicacion ?? "Sin ubicación")
                .Select(g => new UbicacionProblematicaItem
                {
                    Ubicacion = g.Key,
                    Total = g.Count(),
                    Correctivos = g.Count(m => m.Tipo == "Correctivo"),
                    Preventivos = g.Count(m => m.Tipo == "Preventivo"),
                    PorcentajeCorrectivos = g.Any()
                        ? Math.Round((double)g.Count(m => m.Tipo == "Correctivo") / g.Count() * 100, 0)
                        : 0
                })
                .OrderByDescending(x => x.Correctivos)
                .ThenByDescending(x => x.Total)
                .Take(10)
                .ToList();

            foreach (var item in agrupadas)
                TopUbicacionesProblematicas.Add(item);
        }

        private void ExportarExcel()
        {
            if (_ultimaListaFiltrada == null || _ultimaListaFiltrada.Count == 0)
            {
                MessageBox.Show("No hay datos para exportar con los filtros actuales.",
                    "Sin datos", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Exportar Estadísticas a Excel",
                FileName = $"Estadisticas_Residencia_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
                DefaultExt = ".xlsx",
                Filter = "Excel (*.xlsx)|*.xlsx"
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                using var wb = new XLWorkbook();

                // ── Colores corporativos ──
                var colorCabecera = XLColor.FromHtml("#1E3A8A");
                var colorVerde = XLColor.FromHtml("#10B981");
                var colorNaranja = XLColor.FromHtml("#EA580C");
                var colorRojo = XLColor.FromHtml("#E11D48");
                var colorAzul = XLColor.FromHtml("#3B82F6");
                var colorGris = XLColor.FromHtml("#64748B");
                var colorGrisClaro = XLColor.FromHtml("#F1F5F9");
                var colorBorde = XLColor.FromHtml("#CBD5E1");
                var colorBlanco = XLColor.White;

                // ═══════════════════════════════════════════════════════
                //  CONFIGURACIÓN COMÚN DE HOJAS
                // ═══════════════════════════════════════════════════════
                void ConfigurarHoja(IXLWorksheet ws)
                {
                    // Ocultar cuadrícula
                    ws.ShowGridLines = false;

                    // Zoom al abrir
                    ws.SheetView.ZoomScale = 90;

                    // Anchos de columna: A=margen, B-J=contenido (14 cada una), K=margen
                    ws.Column(1).Width = 2;
                    for (int c = 2; c <= 10; c++)
                        ws.Column(c).Width = 14;
                    ws.Column(11).Width = 2;

                    // Fondo general de toda la hoja visible
                    var fondo = ws.Range(1, 1, 500, 11);
                    fondo.Style.Fill.BackgroundColor = colorGrisClaro;

                    // Ajustes de impresión
                    ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
                    ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
                    ws.PageSetup.FitToPages(1, 0);
                    ws.PageSetup.Margins.SetLeft(0.3).SetRight(0.3);
                    ws.PageSetup.Margins.SetTop(0.5).SetBottom(0.5);
                }

                // ═══════════════════════════════════════════════════════
                //  HELPERS PARA BLOQUES
                // ═══════════════════════════════════════════════════════
                void DibujarCabeceraBloque(IXLWorksheet ws, int fila, int colIni, int colFin,
                                           string titulo, XLColor color, int altura = 32)
                {
                    var rango = ws.Range(fila, colIni, fila, colFin);
                    rango.Merge();
                    rango.Value = titulo;
                    rango.Style.Font.Bold = true;
                    rango.Style.Font.FontSize = 13;
                    rango.Style.Font.FontColor = colorBlanco;
                    rango.Style.Fill.BackgroundColor = color;
                    rango.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    rango.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    rango.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    rango.Style.Border.OutsideBorderColor = colorBorde;
                    ws.Row(fila).Height = altura;
                }

                void DibujarCuerpoBloque(IXLWorksheet ws, int filaIni, int filaFin, int colIni, int colFin)
                {
                    var rango = ws.Range(filaIni, colIni, filaFin, colFin);
                    rango.Style.Fill.BackgroundColor = colorBlanco;
                    rango.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    rango.Style.Border.OutsideBorderColor = colorBorde;
                }

                // ═══════════════════════════════════════════════════════
                //  HOJA 1 · PORTADA
                // ═══════════════════════════════════════════════════════
                var wsPortada = wb.Worksheets.Add("Portada");
                ConfigurarHoja(wsPortada);

                // Cabecera principal
                DibujarCabeceraBloque(wsPortada, 3, 2, 10,
                    "🏥  RESIDENCIA «VIRGEN DE LAS NIEVES»", colorCabecera, 45);

                // Título del informe
                var bloqueTitulo = wsPortada.Range(4, 2, 5, 10);
                bloqueTitulo.Merge();
                bloqueTitulo.Value = "📊  INFORME DE ESTADÍSTICAS DE MANTENIMIENTO";
                bloqueTitulo.Style.Font.Bold = true;
                bloqueTitulo.Style.Font.FontSize = 18;
                bloqueTitulo.Style.Font.FontColor = colorCabecera;
                bloqueTitulo.Style.Fill.BackgroundColor = colorBlanco;
                bloqueTitulo.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                bloqueTitulo.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                bloqueTitulo.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                bloqueTitulo.Style.Border.OutsideBorderColor = colorBorde;
                wsPortada.Row(4).Height = 40;
                wsPortada.Row(5).Height = 40;

                // Bloque datos
                DibujarCabeceraBloque(wsPortada, 7, 2, 10, "📋  DATOS DEL INFORME", colorAzul);
                DibujarCuerpoBloque(wsPortada, 8, 14, 2, 10);

                int filaP = 8;
                void AddDatoPortada(string etiqueta, string valor)
                {
                    // Etiqueta (columnas 2-4)
                    var etiq = wsPortada.Range(filaP, 2, filaP, 4);
                    etiq.Merge();
                    etiq.Value = etiqueta;
                    etiq.Style.Font.Bold = true;
                    etiq.Style.Font.FontColor = colorCabecera;
                    etiq.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    etiq.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    etiq.Style.Fill.BackgroundColor = colorBlanco;

                    // Valor (columnas 5-10)
                    var val = wsPortada.Range(filaP, 5, filaP, 10);
                    val.Merge();
                    val.Value = valor;
                    val.Style.Font.FontColor = XLColor.Black;
                    val.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    val.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    val.Style.Fill.BackgroundColor = colorBlanco;

                    wsPortada.Row(filaP).Height = 26;
                    filaP++;
                }

                AddDatoPortada("Fecha de generación", DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
                AddDatoPortada("Período analizado",
                    $"{FechaInicio?.ToString("dd/MM/yyyy") ?? "inicio"} — {FechaFin?.ToString("dd/MM/yyyy") ?? "hoy"}");
                AddDatoPortada("Ubicación",
                    UbicacionSeleccionada?.Id == 0 || UbicacionSeleccionada == null
                        ? "Todas"
                        : UbicacionSeleccionada.Nombre);
                AddDatoPortada("Total de tareas", TotalMantenimientos.ToString());
                AddDatoPortada("Ratio preventivos", $"{RatioPreventivos}%");
                AddDatoPortada("Preventivos cumplidos", $"{PorcentajePreventivosCumplidos}%");
                AddDatoPortada("Emisor", "Sistema de Gestión de Mantenimiento");

                // Bloque información
                DibujarCabeceraBloque(wsPortada, 16, 2, 10, "ℹ️  INFORMACIÓN", colorGris);
                DibujarCuerpoBloque(wsPortada, 17, 19, 2, 10);

                var pie = wsPortada.Range(17, 2, 19, 10);
                pie.Merge();
                pie.Value = "Este informe ha sido generado automáticamente por el sistema de gestión " +
                            "de mantenimiento de la Residencia «Virgen de las Nieves». " +
                            "Los datos aquí mostrados reflejan la actividad del período seleccionado.";
                pie.Style.Font.Italic = true;
                pie.Style.Font.FontColor = colorGris;
                pie.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                pie.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                pie.Style.Alignment.WrapText = true;
                pie.Style.Fill.BackgroundColor = colorBlanco;

                // ═══════════════════════════════════════════════════════
                //  HOJA 2 · RESUMEN EJECUTIVO
                // ═══════════════════════════════════════════════════════
                var wsResumen = wb.Worksheets.Add("Resumen ejecutivo");
                ConfigurarHoja(wsResumen);

                DibujarCabeceraBloque(wsResumen, 2, 2, 10, "📊  RESUMEN EJECUTIVO", colorCabecera, 40);

                // Cabeceras de la tabla
                int filaRes = 3;
                // Indicador: columnas 2-4
                var cabInd = wsResumen.Range(filaRes, 2, filaRes, 4);
                cabInd.Merge();
                cabInd.Value = "Indicador";
                cabInd.Style.Font.Bold = true;
                cabInd.Style.Font.FontColor = colorBlanco;
                cabInd.Style.Fill.BackgroundColor = colorAzul;
                cabInd.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cabInd.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

                // Valor: columnas 5-6
                var cabVal = wsResumen.Range(filaRes, 5, filaRes, 6);
                cabVal.Merge();
                cabVal.Value = "Valor";
                cabVal.Style.Font.Bold = true;
                cabVal.Style.Font.FontColor = colorBlanco;
                cabVal.Style.Fill.BackgroundColor = colorAzul;
                cabVal.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cabVal.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

                // Valoración: columna 7
                var cabValor = wsResumen.Cell(filaRes, 7);
                cabValor.Value = "Valoración";
                cabValor.Style.Font.Bold = true;
                cabValor.Style.Font.FontColor = colorBlanco;
                cabValor.Style.Fill.BackgroundColor = colorAzul;
                cabValor.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cabValor.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

                // Significado: columnas 8-10
                var cabSig = wsResumen.Range(filaRes, 8, filaRes, 10);
                cabSig.Merge();
                cabSig.Value = "¿Qué significa?";
                cabSig.Style.Font.Bold = true;
                cabSig.Style.Font.FontColor = colorBlanco;
                cabSig.Style.Fill.BackgroundColor = colorAzul;
                cabSig.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cabSig.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

                wsResumen.Row(filaRes).Height = 28;
                filaRes++;

                int inicioDatosRes = filaRes;

                void AddKpiEjecutivo(string indicador, string valor, string valoracion,
                                     string significado, XLColor? colorValor = null)
                {
                    // Indicador
                    var ind = wsResumen.Range(filaRes, 2, filaRes, 4);
                    ind.Merge();
                    ind.Value = indicador;
                    ind.Style.Font.Bold = true;
                    ind.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    ind.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    ind.Style.Fill.BackgroundColor = colorBlanco;

                    // Valor
                    var val = wsResumen.Range(filaRes, 5, filaRes, 6);
                    val.Merge();
                    val.Value = valor;
                    val.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    val.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    if (colorValor != null)
                    {
                        val.Style.Font.FontColor = colorValor;
                        val.Style.Font.Bold = true;
                        val.Style.Font.FontSize = 14;
                    }
                    val.Style.Fill.BackgroundColor = colorBlanco;

                    // Valoración
                    var valorac = wsResumen.Cell(filaRes, 7);
                    valorac.Value = valoracion;
                    valorac.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    valorac.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    valorac.Style.Font.Bold = true;
                    valorac.Style.Fill.BackgroundColor = colorBlanco;

                    // Significado
                    var sig = wsResumen.Range(filaRes, 8, filaRes, 10);
                    sig.Merge();
                    sig.Value = significado;
                    sig.Style.Font.FontSize = 10;
                    sig.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    sig.Style.Alignment.WrapText = true;
                    sig.Style.Fill.BackgroundColor = colorBlanco;

                    wsResumen.Row(filaRes).Height = 32;
                    filaRes++;
                }

                string valRatio = RatioPreventivos >= 60 ? "✅ Bien" :
                                  RatioPreventivos >= 40 ? "⚠️ Revisar" : "❌ Alerta";
                XLColor colorValRatio = RatioPreventivos >= 60 ? colorVerde :
                                        RatioPreventivos >= 40 ? colorNaranja : colorRojo;

                string valCumplidos = PorcentajePreventivosCumplidos >= 80 ? "✅ Bien" :
                                      PorcentajePreventivosCumplidos >= 60 ? "⚠️ Revisar" : "❌ Alerta";
                XLColor colorValCumplidos = PorcentajePreventivosCumplidos >= 80 ? colorVerde :
                                            PorcentajePreventivosCumplidos >= 60 ? colorNaranja : colorRojo;

                string valReinc = PorcentajeReincidencia <= 10 ? "✅ Bien" :
                                  PorcentajeReincidencia <= 20 ? "⚠️ Revisar" : "❌ Alerta";
                XLColor colorValReinc = PorcentajeReincidencia <= 10 ? colorVerde :
                                        PorcentajeReincidencia <= 20 ? colorNaranja : colorRojo;

                string valUrgentes = MantenimientosUrgentes == 0 ? "✅ Bien" :
                                     MantenimientosUrgentes <= 3 ? "⚠️ Revisar" : "❌ Alerta";
                XLColor colorValUrgentes = MantenimientosUrgentes == 0 ? colorVerde :
                                           MantenimientosUrgentes <= 3 ? colorNaranja : colorRojo;

                string valStock = TotalStockBajo == 0 ? "✅ Bien" :
                                  TotalStockBajo <= 3 ? "⚠️ Revisar" : "❌ Alerta";
                XLColor colorValStock = TotalStockBajo == 0 ? colorVerde :
                                        TotalStockBajo <= 3 ? colorNaranja : colorRojo;

                AddKpiEjecutivo("Total de tareas", TotalMantenimientos.ToString(), "—",
                    "Número total de tareas registradas en el período.", colorCabecera);
                AddKpiEjecutivo("Tareas cerradas", TareasCerradas.ToString(), "—",
                    "Tareas finalizadas en el período.", colorVerde);
                AddKpiEjecutivo("Tareas abiertas", TareasAbiertas.ToString(), "—",
                    "Tareas pendientes al cierre del período.", colorNaranja);
                AddKpiEjecutivo("Ratio preventivos", $"{RatioPreventivos}%", valRatio,
                    "% de tareas preventivas sobre el total. Objetivo: ≥ 60%.", colorValRatio);
                AddKpiEjecutivo("Preventivos cumplidos", $"{PorcentajePreventivosCumplidos}%", valCumplidos,
                    "Preventivos finalizados sobre planificados. Objetivo: ≥ 80%.", colorValCumplidos);
                AddKpiEjecutivo("Mantenimientos urgentes", MantenimientosUrgentes.ToString(), valUrgentes,
                    "Tareas urgentes. Cuantas menos, mejor.", colorValUrgentes);
                AddKpiEjecutivo("Stock crítico", TotalStockBajo.ToString(), valStock,
                    "Productos por debajo del mínimo. Requiere reposición.", colorValStock);
                AddKpiEjecutivo("Tiempo medio de respuesta", $"{TiempoMedioRespuesta} días",
                    TiempoMedioRespuesta <= 3 ? "✅ Bien" : TiempoMedioRespuesta <= 7 ? "⚠️ Revisar" : "❌ Alerta",
                    "Días desde creación hasta finalización. < 3 días: excelente.", colorGris);
                AddKpiEjecutivo("Reincidencias", $"{Reincidencias} ({PorcentajeReincidencia}%)", valReinc,
                    "Correctivos repetidos en ubicaciones ya falladas. Objetivo: ≤ 10%.", colorValReinc);

                // Borde al bloque completo
                var bloqueResumen = wsResumen.Range(inicioDatosRes - 1, 2, filaRes - 1, 10);
                bloqueResumen.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                bloqueResumen.Style.Border.OutsideBorderColor = colorBorde;

                // ═══════════════════════════════════════════════════════
                //  HOJA 3 · ANÁLISIS
                // ═══════════════════════════════════════════════════════
                var wsAn = wb.Worksheets.Add("Análisis");
                ConfigurarHoja(wsAn);

                int filaAn = 2;

                // ── Bloque por ubicación ──
                DibujarCabeceraBloque(wsAn, filaAn, 2, 10, "📈  ANÁLISIS POR UBICACIÓN", colorCabecera, 40);
                filaAn++;

                wsAn.Cell(filaAn, 2).Value = "Ubicación";
                wsAn.Range(filaAn, 2, filaAn, 4).Merge();
                wsAn.Cell(filaAn, 5).Value = "Total";
                wsAn.Cell(filaAn, 6).Value = "Correctivos";
                wsAn.Cell(filaAn, 7).Value = "Preventivos";
                wsAn.Cell(filaAn, 8).Value = "% Correctivos";
                wsAn.Range(filaAn, 8, filaAn, 10).Merge();

                var rangoCabAn = wsAn.Range(filaAn, 2, filaAn, 10);
                rangoCabAn.Style.Font.Bold = true;
                rangoCabAn.Style.Font.FontColor = colorBlanco;
                rangoCabAn.Style.Fill.BackgroundColor = colorAzul;
                rangoCabAn.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rangoCabAn.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                wsAn.Row(filaAn).Height = 28;
                filaAn++;

                int iniUbi = filaAn;
                var porUbicacion = _ultimaListaFiltrada
                    .GroupBy(m => m.NombreUbicacion ?? "Sin ubicación")
                    .Select(g => new
                    {
                        Nombre = g.Key,
                        Total = g.Count(),
                        Correctivos = g.Count(m => m.Tipo == "Correctivo"),
                        Preventivos = g.Count(m => m.Tipo == "Preventivo")
                    })
                    .OrderByDescending(x => x.Total)
                    .ToList();

                foreach (var item in porUbicacion)
                {
                    var nombre = wsAn.Range(filaAn, 2, filaAn, 4);
                    nombre.Merge();
                    nombre.Value = item.Nombre;
                    nombre.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    nombre.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    nombre.Style.Fill.BackgroundColor = colorBlanco;

                    wsAn.Cell(filaAn, 5).Value = item.Total;
                    wsAn.Cell(filaAn, 6).Value = item.Correctivos;
                    wsAn.Cell(filaAn, 7).Value = item.Preventivos;
                    wsAn.Cell(filaAn, 8).Value = item.Total > 0 ? (double)item.Correctivos / item.Total : 0;
                    wsAn.Cell(filaAn, 8).Style.NumberFormat.Format = "0.0%";
                    wsAn.Range(filaAn, 8, filaAn, 10).Merge();

                    for (int c = 5; c <= 10; c++)
                    {
                        wsAn.Cell(filaAn, c).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        wsAn.Cell(filaAn, c).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                        wsAn.Cell(filaAn, c).Style.Fill.BackgroundColor = colorBlanco;
                    }

                    wsAn.Row(filaAn).Height = 26;
                    filaAn++;
                }

                wsAn.Range(iniUbi - 1, 2, filaAn - 1, 10).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                wsAn.Range(iniUbi - 1, 2, filaAn - 1, 10).Style.Border.OutsideBorderColor = colorBorde;

                // ── Bloque por técnico ──
                filaAn += 2;
                DibujarCabeceraBloque(wsAn, filaAn, 2, 10, "👷  ANÁLISIS POR TÉCNICO", colorCabecera, 40);
                filaAn++;

                wsAn.Range(filaAn, 2, filaAn, 4).Merge();
                wsAn.Cell(filaAn, 2).Value = "Técnico";
                wsAn.Cell(filaAn, 5).Value = "Total";
                wsAn.Cell(filaAn, 6).Value = "Cerradas";
                wsAn.Cell(filaAn, 7).Value = "Abiertas";
                wsAn.Range(filaAn, 8, filaAn, 10).Merge();
                wsAn.Cell(filaAn, 8).Value = "% Cierre";

                var rangoCabTec = wsAn.Range(filaAn, 2, filaAn, 10);
                rangoCabTec.Style.Font.Bold = true;
                rangoCabTec.Style.Font.FontColor = colorBlanco;
                rangoCabTec.Style.Fill.BackgroundColor = colorAzul;
                rangoCabTec.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rangoCabTec.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                wsAn.Row(filaAn).Height = 28;
                filaAn++;

                int iniTec = filaAn;
                var porTecnico = _ultimaListaFiltrada
                    .GroupBy(m => string.IsNullOrWhiteSpace(m.Tecnico) ? "Sin asignar" : m.Tecnico)
                    .Select(g => new
                    {
                        Nombre = g.Key,
                        Total = g.Count(),
                        Cerradas = g.Count(m => m.Estado == "Finalizado"),
                        Abiertas = g.Count(m => m.Estado != "Finalizado")
                    })
                    .OrderByDescending(x => x.Total)
                    .ToList();

                foreach (var item in porTecnico)
                {
                    var nombre = wsAn.Range(filaAn, 2, filaAn, 4);
                    nombre.Merge();
                    nombre.Value = item.Nombre;
                    nombre.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    nombre.Style.Fill.BackgroundColor = colorBlanco;

                    wsAn.Cell(filaAn, 5).Value = item.Total;
                    wsAn.Cell(filaAn, 6).Value = item.Cerradas;
                    wsAn.Cell(filaAn, 7).Value = item.Abiertas;
                    wsAn.Cell(filaAn, 8).Value = item.Total > 0 ? (double)item.Cerradas / item.Total : 0;
                    wsAn.Cell(filaAn, 8).Style.NumberFormat.Format = "0.0%";
                    wsAn.Range(filaAn, 8, filaAn, 10).Merge();

                    for (int c = 5; c <= 10; c++)
                    {
                        wsAn.Cell(filaAn, c).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        wsAn.Cell(filaAn, c).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                        wsAn.Cell(filaAn, c).Style.Fill.BackgroundColor = colorBlanco;
                    }

                    wsAn.Row(filaAn).Height = 26;
                    filaAn++;
                }
                wsAn.Range(iniTec - 1, 2, filaAn - 1, 10).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                wsAn.Range(iniTec - 1, 2, filaAn - 1, 10).Style.Border.OutsideBorderColor = colorBorde;

                // ── Bloque por categoría ──
                filaAn += 2;
                DibujarCabeceraBloque(wsAn, filaAn, 2, 10, "🏷️  ANÁLISIS POR CATEGORÍA", colorCabecera, 40);
                filaAn++;

                wsAn.Range(filaAn, 2, filaAn, 9).Merge();
                wsAn.Cell(filaAn, 2).Value = "Categoría";
                wsAn.Cell(filaAn, 10).Value = "Total";

                var rangoCabCat = wsAn.Range(filaAn, 2, filaAn, 10);
                rangoCabCat.Style.Font.Bold = true;
                rangoCabCat.Style.Font.FontColor = colorBlanco;
                rangoCabCat.Style.Fill.BackgroundColor = colorAzul;
                rangoCabCat.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rangoCabCat.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                wsAn.Row(filaAn).Height = 28;
                filaAn++;

                int iniCat = filaAn;
                var porCategoria = _ultimaListaFiltrada
                    .GroupBy(m => string.IsNullOrWhiteSpace(m.Categoria) ? "Sin categoría" : m.Categoria)
                    .Select(g => new { Nombre = g.Key, Total = g.Count() })
                    .OrderByDescending(x => x.Total)
                    .ToList();

                foreach (var item in porCategoria)
                {
                    var nombre = wsAn.Range(filaAn, 2, filaAn, 9);
                    nombre.Merge();
                    nombre.Value = item.Nombre;
                    nombre.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    nombre.Style.Fill.BackgroundColor = colorBlanco;

                    wsAn.Cell(filaAn, 10).Value = item.Total;
                    wsAn.Cell(filaAn, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    wsAn.Cell(filaAn, 10).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    wsAn.Cell(filaAn, 10).Style.Fill.BackgroundColor = colorBlanco;

                    wsAn.Row(filaAn).Height = 26;
                    filaAn++;
                }
                wsAn.Range(iniCat - 1, 2, filaAn - 1, 10).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                wsAn.Range(iniCat - 1, 2, filaAn - 1, 10).Style.Border.OutsideBorderColor = colorBorde;

                // ═══════════════════════════════════════════════════════
                //  HOJA 4 · DETALLE
                // ═══════════════════════════════════════════════════════
                var wsDet = wb.Worksheets.Add("Detalle");
                // Configuración específica para la hoja Detalle (anchos según contenido)
                wsDet.ShowGridLines = false;
                wsDet.SheetView.ZoomScale = 90;

                wsDet.Column(1).Width = 2;    // margen
                wsDet.Column(2).Width = 12;   // Fecha
                wsDet.Column(3).Width = 20;   // Ubicación
                wsDet.Column(4).Width = 14;   // Tipo
                wsDet.Column(5).Width = 16;   // Categoría
                wsDet.Column(6).Width = 40;   // Descripción
                wsDet.Column(7).Width = 18;   // Técnico
                wsDet.Column(8).Width = 12;   // Estado
                wsDet.Column(9).Width = 10;   // Urgente
                wsDet.Column(10).Width = 10;  // Origen
                wsDet.Column(11).Width = 2;   // margen

                var fondoDet = wsDet.Range(1, 1, 500, 11);
                fondoDet.Style.Fill.BackgroundColor = colorGrisClaro;

                // Ajustes de impresión
                wsDet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
                wsDet.PageSetup.PaperSize = XLPaperSize.A4Paper;
                wsDet.PageSetup.FitToPages(1, 0);
                wsDet.PageSetup.Margins.SetLeft(0.3).SetRight(0.3);
                DibujarCabeceraBloque(wsDet, 2, 2, 10, "📋  LISTADO DETALLADO DE TAREAS", colorCabecera, 40);

                // Cabeceras de columnas
                var headers = new[] { "Fecha", "Ubicación", "Tipo", "Categoría", "Descripción",
                              "Técnico", "Estado", "Urgente", "Origen" };

                // Distribuir en columnas 2-10 (9 columnas)
                for (int c = 0; c < headers.Length; c++)
                {
                    var cell = wsDet.Cell(3, c + 2);
                    cell.Value = headers[c];
                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.BackgroundColor = colorAzul;
                    cell.Style.Font.FontColor = colorBlanco;
                    cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                }
                wsDet.Row(3).Height = 28;

                int dr = 4;
                foreach (var m in _ultimaListaFiltrada.OrderByDescending(x => x.Fecha))
                {
                    wsDet.Cell(dr, 2).Value = m.Fecha?.ToString("dd/MM/yyyy") ?? "-";
                    wsDet.Cell(dr, 3).Value = m.NombreUbicacion ?? "-";
                    wsDet.Cell(dr, 4).Value = m.Tipo ?? "-";
                    wsDet.Cell(dr, 5).Value = m.Categoria ?? "-";
                    wsDet.Cell(dr, 6).Value = m.Descripcion ?? "-";
                    wsDet.Cell(dr, 7).Value = m.Tecnico ?? "-";
                    wsDet.Cell(dr, 8).Value = m.Estado ?? "-";
                    wsDet.Cell(dr, 9).Value = m.Urgente == 1 ? "Sí" : "No";
                    wsDet.Cell(dr, 10).Value = m.FinalizadoDesde ?? "-";

                    for (int c = 2; c <= 10; c++)
                    {
                        wsDet.Cell(dr, c).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                        wsDet.Cell(dr, c).Style.Fill.BackgroundColor = colorBlanco;
                    }
                    wsDet.Cell(dr, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    wsDet.Cell(dr, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                    if (m.Urgente == 1)
                        wsDet.Range(dr, 2, dr, 10).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF2F2");
                    else if (m.Estado == "Finalizado")
                        wsDet.Range(dr, 2, dr, 10).Style.Fill.BackgroundColor = XLColor.FromHtml("#D1FAE5");

                    wsDet.Row(dr).Height = 22;
                    dr++;
                }

                wsDet.Range(3, 2, dr - 1, 10).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                wsDet.Range(3, 2, dr - 1, 10).Style.Border.OutsideBorderColor = colorBorde;
                wsDet.SheetView.FreezeRows(3);
                wsDet.Range(3, 2, dr - 1, 10).SetAutoFilter();

                // ═══════════════════════════════════════════════════════
                //  HOJA 5 · CONCLUSIONES
                // ═══════════════════════════════════════════════════════
                var wsConcl = wb.Worksheets.Add("Conclusiones");
                ConfigurarHoja(wsConcl);

                DibujarCabeceraBloque(wsConcl, 2, 2, 10, "💡  CONCLUSIONES Y RECOMENDACIONES", colorCabecera, 40);

                int filaCo = 3;

                void AnadirConclusion(string icono, string titulo, string texto, XLColor color)
                {
                    // Cabecera del bloque
                    var cab = wsConcl.Range(filaCo, 2, filaCo, 10);
                    cab.Merge();
                    cab.Value = $"{icono}  {titulo}";
                    cab.Style.Font.Bold = true;
                    cab.Style.Font.FontSize = 12;
                    cab.Style.Font.FontColor = colorBlanco;
                    cab.Style.Fill.BackgroundColor = color;
                    cab.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    cab.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    cab.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    cab.Style.Border.OutsideBorderColor = colorBorde;
                    wsConcl.Row(filaCo).Height = 26;
                    filaCo++;

                    // Cuerpo
                    var cuerpo = wsConcl.Range(filaCo, 2, filaCo + 1, 10);
                    cuerpo.Merge();
                    cuerpo.Value = texto;
                    cuerpo.Style.Font.FontSize = 10;
                    cuerpo.Style.Fill.BackgroundColor = colorBlanco;
                    cuerpo.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    cuerpo.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    cuerpo.Style.Alignment.WrapText = true;
                    cuerpo.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    cuerpo.Style.Border.OutsideBorderColor = colorBorde;
                    wsConcl.Row(filaCo).Height = 30;
                    wsConcl.Row(filaCo + 1).Height = 30;
                    filaCo += 3;
                }

                if (RatioPreventivos >= 60)
                    AnadirConclusion("✅", "Ratio de preventivos adecuado",
                        $"El ratio de preventivos es del {RatioPreventivos}%, por encima del objetivo del 60%. " +
                        "Se está trabajando de forma proactiva, reduciendo averías a largo plazo.", colorVerde);
                else if (RatioPreventivos >= 40)
                    AnadirConclusion("⚠️", "Ratio de preventivos mejorable",
                        $"El ratio es del {RatioPreventivos}%, por debajo del objetivo del 60%. " +
                        "Se recomienda aumentar las tareas preventivas programadas.", colorNaranja);
                else
                    AnadirConclusion("❌", "Ratio de preventivos bajo",
                        $"El ratio es del {RatioPreventivos}%, muy por debajo del 60% recomendado. " +
                        "Se trabaja principalmente en modo reactivo. Revisar plan preventivo.", colorRojo);

                if (PorcentajePreventivosCumplidos < 80 && PreventivosTotales > 0)
                    AnadirConclusion("⚠️", "Preventivos sin completar",
                        $"De {PreventivosTotales} preventivos planificados, se completaron " +
                        $"{PreventivosFinalizados} ({PorcentajePreventivosCumplidos}%). Revisar pendientes.",
                        colorNaranja);

                if (MantenimientosUrgentes > 3)
                    AnadirConclusion("⚠️", "Nivel alto de urgencias",
                        $"Se registraron {MantenimientosUrgentes} tareas urgentes. " +
                        "Un número elevado suele indicar falta de preventivo.", colorNaranja);

                if (TotalStockBajo > 0)
                    AnadirConclusion("📦", "Reposición de stock necesaria",
                        $"Hay {TotalStockBajo} productos por debajo del mínimo. " +
                        "Revisar inventario y pedir reposición.", colorNaranja);

                var topCorrectivos = _ultimaListaFiltrada
                    .Where(m => m.Tipo == "Correctivo")
                    .GroupBy(m => m.NombreUbicacion ?? "Sin ubicación")
                    .Select(g => new { Nombre = g.Key, Total = g.Count() })
                    .OrderByDescending(x => x.Total)
                    .Take(3)
                    .ToList();

                if (topCorrectivos.Any())
                {
                    string lista = string.Join(", ", topCorrectivos.Select(x => $"{x.Nombre} ({x.Total})"));
                    AnadirConclusion("🔧", "Ubicaciones con más correctivos",
                        $"Las 3 ubicaciones con más tareas correctivas son: {lista}. " +
                        "Revisar si hay problemas recurrentes.", colorAzul);
                }

                if (PorcentajeReincidencia > 20)
                    AnadirConclusion("🔁", "Reincidencias detectadas",
                        $"El {PorcentajeReincidencia}% de los correctivos son reincidencias. " +
                        "Investigar la causa raíz de las averías repetidas.", colorRojo);

                if (TiempoMedioRespuesta > 7)
                    AnadirConclusion("⏱️", "Tiempo medio de respuesta elevado",
                        $"El tiempo medio es de {TiempoMedioRespuesta} días. Revisar el proceso de cierre.",
                        colorNaranja);

                if (RatioPreventivos >= 60 && PorcentajePreventivosCumplidos >= 80
                    && MantenimientosUrgentes <= 3 && TotalStockBajo == 0
                    && PorcentajeReincidencia <= 10 && TiempoMedioRespuesta <= 3)
                {
                    AnadirConclusion("✅", "Situación óptima",
                        "Todos los indicadores están dentro de los objetivos. " +
                        "El mantenimiento funciona de forma eficiente y proactiva.", colorVerde);
                }

                // ═══════════════════════════════════════════════════════
                //  GUARDAR
                // ═══════════════════════════════════════════════════════
                wb.SaveAs(dialog.FileName);

                MessageBox.Show($"✅ Estadísticas exportadas:\n{dialog.FileName}",
                    "Exportación exitosa", MessageBoxButton.OK, MessageBoxImage.Information);

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al exportar: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public class UbicacionProblematicaItem
    {
        public string Ubicacion { get; set; } = "";
        public int Total { get; set; }
        public int Correctivos { get; set; }
        public int Preventivos { get; set; }
        public double PorcentajeCorrectivos { get; set; }
    }
}