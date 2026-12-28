using ClosedXML.Excel;
using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Xps.Packaging;

namespace ResidenciaMantenimiento.Services
{
    // ====================================================================================
    // CLASE PARA LA GENERACIÓN DE INFORMES PPCL (PDF, XPS, EXCEL) CON FORMATO PROFESIONAL
    // ====================================================================================
    public class InformesPpclService
    {
        private readonly DatabaseService _db;
        private readonly PpclDatabaseService _ppclDb;

        public InformesPpclService()
        {
            _db = App.Database;
            _ppclDb = new PpclDatabaseService();
        }

        // ================================================================================
        // SECCIÓN 1: GENERACIÓN DE FLOWDOCUMENT PARA VISTA PREVIA, IMPRESIÓN Y EXPORTACIÓN XPS
        // ================================================================================
        public FlowDocument GenerarInformeCompleto(string mes, string operario, string firmaResponsable)
        {
            var doc = new FlowDocument
            {
                PageWidth = 793.7,
                PageHeight = 1122.5,
                ColumnWidth = double.PositiveInfinity,
                FontFamily = new FontFamily("Arial"),
                FontSize = 10
            };

            doc.Blocks.Add(CrearMembrete(mes, operario, firmaResponsable));

            // Tabla 1: Puntos Terminales
            doc.Blocks.Add(CrearTituloSeccion("CONTROL DE TEMPERATURA Y CLORO EN PUNTOS TERMINALES"));
            doc.Blocks.Add(CrearTablaPuntosTerminales(mes));
            doc.Blocks.Add(SaltoLinea());

            // Tabla 2: Apertura Semanal
            doc.Blocks.Add(CrearTituloSeccion("APERTURA SEMANAL DE GRIFOS Y DUCHAS NO USADOS"));
            doc.Blocks.Add(CrearTablaAperturaSemanal(mes));
            doc.Blocks.Add(SaltoLinea());

            // Tabla 3: Purga Acumulador
            doc.Blocks.Add(CrearTituloSeccion("PURGA SEMANAL DE ACUMULADOR FINAL"));
            doc.Blocks.Add(CrearTablaPurgaAcumulador(mes));
            doc.Blocks.Add(SaltoLinea());

            // Tabla 4: Turbidez
            doc.Blocks.Add(CrearTituloSeccion("MEDICIÓN SEMANAL DE TURBIDEZ <4 NTU"));
            doc.Blocks.Add(CrearTablaTurbidez(mes));
            doc.Blocks.Add(SaltoLinea());

            // Tabla 5: Cloro y pH
            doc.Blocks.Add(CrearTituloSeccion("REGISTRO DIARIO DE CLORO (0,4-1 ppm) Y pH"));
            doc.Blocks.Add(CrearTablaCloroPh(mes));
            doc.Blocks.Add(SaltoLinea());

            // Tabla 6: Purga Mensual
            doc.Blocks.Add(CrearTituloSeccion("PURGA MENSUAL DE TUBERÍAS EN EL PUNTO MÁS BAJO"));
            doc.Blocks.Add(CrearTablaPurgaMensual(mes));
            doc.Blocks.Add(SaltoLinea());

            // Tabla 7: Depósitos AFCH
            doc.Blocks.Add(CrearTituloSeccion("MEDICIÓN SEMANAL DE TEMPERATURA EN DEPÓSITO DE AFCH"));
            doc.Blocks.Add(CrearTablaDepositosAfch(mes));
            doc.Blocks.Add(SaltoLinea());

            // Tabla 8: Acumulador/Retorno
            doc.Blocks.Add(CrearTituloSeccion("REGISTRO DIARIO DE TEMPERATURA DEL ACUMULADOR FINAL >60°C Y RETORNO >50°C"));
            doc.Blocks.Add(CrearTablaAcumuladorRetorno(mes));
            doc.Blocks.Add(SaltoLinea());

            // Tabla 9: Incendios
            doc.Blocks.Add(CrearTituloSeccion("REVISIONES MENSUALES DE AGUA CONTRA INCENDIOS"));
            doc.Blocks.Add(CrearTablaIncendios(mes));

            doc.Blocks.Add(CrearPieFirma(firmaResponsable));

            return doc;
        }

        private Paragraph SaltoLinea() => new Paragraph(new Run(" ")) { FontSize = 4 };

        // ================================================================================
        // SECCIÓN 2: MEMBRETE Y TÍTULOS (comunes para todo el documento)
        // ================================================================================
        private Block CrearMembrete(string mes, string operario, string firmaResponsable)
        {
            var section = new Section();
            var table = new Table { CellSpacing = 0, BorderThickness = new Thickness(0) };
            table.Columns.Add(new TableColumn { Width = new GridLength(400) });
            table.Columns.Add(new TableColumn { Width = new GridLength(350) });

            var row = new TableRow();

            // Columna izquierda: Datos empresa
            var cellIzq = new TableCell { BorderThickness = new Thickness(0), Padding = new Thickness(10) };
            var stackIzq = new StackPanel();
            stackIzq.Children.Add(new TextBlock(new Run("GAR-SAN C.P., S.L.")) { FontWeight = FontWeights.Bold, FontSize = 14 });
            stackIzq.Children.Add(new TextBlock(new Run("C.I.F. B 03245099")) { FontSize = 9 });
            stackIzq.Children.Add(new TextBlock(new Run("C/ Pintor Sorolla nº 23")) { FontSize = 9 });
            stackIzq.Children.Add(new TextBlock(new Run("03500 BENIDORM (ALICANTE)")) { FontSize = 9 });
            cellIzq.Blocks.Add(new BlockUIContainer(stackIzq) { Margin = new Thickness(0) });

            // Columna derecha: Título del documento
            var cellDer = new TableCell { BorderThickness = new Thickness(0), Padding = new Thickness(10), TextAlignment = TextAlignment.Center };
            var stackDer = new StackPanel();
            stackDer.Children.Add(new TextBlock(new Run("RESIDENCIA NUESTRA SEÑORA DE LAS NIEVES")) { FontWeight = FontWeights.Bold, FontSize = 12 });
            stackDer.Children.Add(new TextBlock(new Run("REVISIONES MENSUALES, SEMANALES Y DIARIAS DE AGUA SANITARIA")) { FontWeight = FontWeights.Bold, FontSize = 10, Foreground = Brushes.DarkBlue });
            stackDer.Children.Add(new TextBlock(new Run("")) { FontSize = 4 });
            stackDer.Children.Add(new TextBlock(new Run($"REGISTROS PPCL {DateTime.Now.Year}")) { FontWeight = FontWeights.Bold, FontSize = 11 });
            stackDer.Children.Add(new TextBlock(new Run($"MES: {mes.ToUpper()}")) { FontWeight = FontWeights.Bold, FontSize = 13, Foreground = Brushes.DarkRed });
            stackDer.Children.Add(new TextBlock(new Run($"OPERARIO: {operario}")) { FontSize = 10 });
            stackDer.Children.Add(new TextBlock(new Run($"FIRMA RESPONSABLE PPCL: {firmaResponsable}")) { FontSize = 9, FontStyle = FontStyles.Italic });
            cellDer.Blocks.Add(new BlockUIContainer(stackDer) { Margin = new Thickness(0) });

            row.Cells.Add(cellIzq);
            row.Cells.Add(cellDer);
            table.RowGroups.Add(new TableRowGroup { Rows = { row } });

            section.Blocks.Add(table);
            section.Blocks.Add(new Paragraph(new Run("─".PadRight(100, '─'))) { FontSize = 6, Foreground = Brushes.DarkBlue, Margin = new Thickness(0, 5, 0, 10) });
            return section;
        }

        private Paragraph CrearTituloSeccion(string titulo)
        {
            return new Paragraph(new Run(titulo))
            {
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Foreground = Brushes.DarkBlue,
                Margin = new Thickness(0, 10, 0, 5),
                BorderBrush = Brushes.DarkBlue,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 3)
            };
        }

        // ================================================================================
        // SECCIÓN 3: FUNCIONES PARA CREAR CADA TABLA EN EL FLOWDOCUMENT
        // ================================================================================

        // ----- Tabla 1: Puntos Terminales -----
        private Table CrearTablaPuntosTerminales(string mes)
        {
            var puntosMuestreo = ObtenerPuntosMuestreo();
            var dictPuntos = puntosMuestreo.ToDictionary(p => p.Id, p => p.Nombre);
            var datos = _ppclDb.GetPpclPuntosTerminales(mes) ?? new List<PpclPuntoTerminal>();
            if (!datos.Any())
            {
                datos = puntosMuestreo.Select(p => new PpclPuntoTerminal
                {
                    PuntoMuestreoId = p.Id,
                    Fecha = "",
                    TFria = "",
                    TCal = "",
                    Cloro = "",
                    Estado = "OK",
                    Observaciones = "",
                    Firma = ""
                }).ToList();
            }

            int numColumnas = 7;
            int[] anchos = { 180, 70, 70, 65, 65, 65, 200 };
            var table = CrearTablaBase(numColumnas, anchos);
            AgregarFilaCabecera(table, new[] { "Punto de muestreo", "Fecha", "Tª Fría\n<20°C", "Tª Cal\n≥50°C", "Cloro\n(0,2-1 ppm)", "Estado", "Observaciones" });

            foreach (var p in datos)
            {
                string nombre = dictPuntos.TryGetValue(p.PuntoMuestreoId, out var nom) ? nom : $"ID {p.PuntoMuestreoId}";
                AgregarFilaDatos(table, new[] { nombre, p.Fecha ?? "", p.TFria ?? "", p.TCal ?? "", p.Cloro ?? "", p.Estado ?? "OK", p.Observaciones ?? "" });
            }
            return table;
        }

        // ----- Tabla 2: Apertura Semanal -----
        private Table CrearTablaAperturaSemanal(string mes)
        {
            var datos = _ppclDb.GetAperturaSemanal(mes) ?? new List<PpclAperturaSemanal>();
            if (!datos.Any())
                datos = Enumerable.Range(1, 4).Select(i => new PpclAperturaSemanal { Semana = i.ToString() }).ToList();

            int numColumnas = 6;
            int[] anchos = { 50, 70, 150, 150, 120, 120 };
            var table = CrearTablaBase(numColumnas, anchos);

            var tituloRow = new TableRow();
            var celdaTitulo = new TableCell(new Paragraph(new Run("APERTURA DE GRIFOS Y DUCHAS NO USADOS")));
            celdaTitulo.ColumnSpan = numColumnas;
            celdaTitulo.Background = Brushes.LightGray;
            celdaTitulo.FontWeight = FontWeights.Bold;
            celdaTitulo.TextAlignment = TextAlignment.Center;
            celdaTitulo.Padding = new Thickness(5);
            tituloRow.Cells.Add(celdaTitulo);
            table.RowGroups[0].Rows.Add(tituloRow);

            AgregarFilaCabecera(table, new[] { "Semana", "Fecha", "OBSERVACIONES", "MEDIDAS CORRECTORAS", "PUNTOS ABIERTOS", "Firma" });

            foreach (var p in datos)
            {
                AgregarFilaDatos(table, new[] { p.Semana ?? "", p.Fecha ?? "", p.Observaciones ?? "", p.Medidas ?? "", p.PuntosAbiertos ?? "", p.Firma ?? "" });
            }
            return table;
        }

        // ----- Tabla 3: Purga Acumulador -----
        private Table CrearTablaPurgaAcumulador(string mes)
        {
            var datos = _ppclDb.GetPurgaAcumulador(mes) ?? new List<PpclPurgaAcumulador>();
            if (!datos.Any())
                datos = Enumerable.Range(1, 4).Select(i => new PpclPurgaAcumulador { Semana = i.ToString() }).ToList();

            int numColumnas = 5;
            int[] anchos = { 50, 70, 250, 250, 120 };
            var table = CrearTablaBase(numColumnas, anchos);

            var tituloRow = new TableRow();
            var celdaTitulo = new TableCell(new Paragraph(new Run("PURGA SEMANAL DE ACUMULADOR FINAL")));
            celdaTitulo.ColumnSpan = numColumnas;
            celdaTitulo.Background = Brushes.LightGray;
            celdaTitulo.FontWeight = FontWeights.Bold;
            celdaTitulo.TextAlignment = TextAlignment.Center;
            celdaTitulo.Padding = new Thickness(5);
            tituloRow.Cells.Add(celdaTitulo);
            table.RowGroups[0].Rows.Add(tituloRow);

            AgregarFilaCabecera(table, new[] { "Semana", "Fecha", "OBSERVACIONES", "MEDIDAS CORRECTORAS", "Firma" });

            foreach (var p in datos)
            {
                AgregarFilaDatos(table, new[] { p.Semana ?? "", p.Fecha ?? "", p.Observaciones ?? "", p.Medidas ?? "", p.Firma ?? "" });
            }
            return table;
        }

        // ----- Tabla 4: Turbidez (fría y caliente) -----
        private Table CrearTablaTurbidez(string mes)
        {
            var datos = _ppclDb.GetTurbidez(mes) ?? new List<PpclTurbidez>();
            if (!datos.Any())
                datos = Enumerable.Range(1, 4).Select(i => new PpclTurbidez { Semana = i.ToString() }).ToList();

            int numColumnas = 7;
            int[] anchos = { 45, 65, 65, 65, 130, 180, 120 };
            var table = CrearTablaBase(numColumnas, anchos);

            var tituloRow = new TableRow();
            var celdaTitulo = new TableCell(new Paragraph(new Run("MEDICIÓN SEMANAL DE TURBIDEZ <4 NTU")));
            celdaTitulo.ColumnSpan = numColumnas;
            celdaTitulo.Background = Brushes.LightGray;
            celdaTitulo.FontWeight = FontWeights.Bold;
            celdaTitulo.TextAlignment = TextAlignment.Center;
            celdaTitulo.Padding = new Thickness(5);
            tituloRow.Cells.Add(celdaTitulo);
            table.RowGroups[0].Rows.Add(tituloRow);

            AgregarFilaCabecera(table, new[]
            {
                "Semana", "Fecha", "Turb. Fría (NTU)", "Turb. Caliente (NTU)",
                "MEDIDAS CORRECTORAS", "PUNTO REVISADO", "Firma"
            });

            foreach (var p in datos)
            {
                AgregarFilaDatos(table, new[]
                {
                    p.Semana ?? "", p.Fecha ?? "",
                    p.TurbidezFria ?? "", p.TurbidezCal ?? "",
                    p.Medidas ?? "", p.PuntoRevisado ?? "", p.Firma ?? ""
                });
            }
            return table;
        }

        // ----- Tabla 5: Cloro y pH -----
        private Table CrearTablaCloroPh(string mes)
        {
            var datos = _ppclDb.GetCloroPh(mes) ?? new List<PpclCloroPh>();
            if (!datos.Any())
                datos = Enumerable.Range(1, 31).Select(i => new PpclCloroPh()).ToList();

            int numColumnas = 6;
            int[] anchos = { 80, 80, 70, 70, 200, 130 };
            var table = CrearTablaBase(numColumnas, anchos);
            AgregarFilaCabecera(table, new[] { "FECHA", "Cloro (ppm)", "pH", "ESTADO", "MEDIDAS CORRECTORAS", "Firma" });

            foreach (var p in datos)
            {
                string estado = string.IsNullOrWhiteSpace(p.Estado) ? "OK" : p.Estado;
                AgregarFilaDatos(table, new[] { p.Fecha ?? "", p.Cloro ?? "", p.Ph ?? "", estado, p.Medidas ?? "", p.Firma ?? "" });
            }
            return table;
        }

        // ----- Tabla 6: Purga Mensual -----
        private Table CrearTablaPurgaMensual(string mes)
        {
            var datos = _ppclDb.GetPurgaMensual(mes) ?? new List<PpclPurgaMensual>();
            if (!datos.Any())
                datos = new List<PpclPurgaMensual> { new PpclPurgaMensual() };

            int numColumnas = 4;
            int[] anchos = { 250, 250, 250, 150 };
            var table = CrearTablaBase(numColumnas, anchos);
            AgregarFilaCabecera(table, new[] { "FECHA", "OBSERVACIONES", "MEDIDAS CORRECTORAS", "Firma" });

            foreach (var p in datos)
            {
                AgregarFilaDatos(table, new[] { p.Fecha ?? "", p.Observaciones ?? "", p.Medidas ?? "", p.Firma ?? "" });
            }
            return table;
        }

        // ----- Tabla 7: Depósitos AFCH -----
        private Table CrearTablaDepositosAfch(string mes)
        {
            var datos = _ppclDb.GetDepositosAfch(mes) ?? new List<PpclDepositoAfch>();
            if (!datos.Any())
                datos = Enumerable.Range(1, 4).Select(i => new PpclDepositoAfch { Semana = i.ToString() }).ToList();

            int numColumnas = 6;
            int[] anchos = { 50, 70, 80, 150, 150, 120 };
            var table = CrearTablaBase(numColumnas, anchos);

            var tituloRow = new TableRow();
            var celdaTitulo = new TableCell(new Paragraph(new Run("MEDICIÓN SEMANAL DE TEMPERATURA EN DEPÓSITO DE AFCH")));
            celdaTitulo.ColumnSpan = numColumnas;
            celdaTitulo.Background = Brushes.LightGray;
            celdaTitulo.FontWeight = FontWeights.Bold;
            celdaTitulo.TextAlignment = TextAlignment.Center;
            celdaTitulo.Padding = new Thickness(5);
            tituloRow.Cells.Add(celdaTitulo);
            table.RowGroups[0].Rows.Add(tituloRow);

            AgregarFilaCabecera(table, new[] { "Semana", "Fecha", "Temperatura (°C)", "DEPÓSITO", "MEDIDAS", "Firma" });

            foreach (var p in datos)
            {
                AgregarFilaDatos(table, new[] { p.Semana ?? "", p.Fecha ?? "", p.Temperatura ?? "", p.Deposito ?? "", p.Medidas ?? "", p.Firma ?? "" });
            }
            return table;
        }

        // ----- Tabla 8: Acumulador/Retorno -----
        private Table CrearTablaAcumuladorRetorno(string mes)
        {
            var datos = _ppclDb.GetAcumuladorRetorno(mes) ?? new List<PpclAcumuladorRetorno>();
            if (!datos.Any())
                datos = Enumerable.Range(1, 31).Select(i => new PpclAcumuladorRetorno()).ToList();

            int numColumnas = 4;
            int[] anchos = { 100, 100, 300, 150 };
            var table = CrearTablaBase(numColumnas, anchos);
            AgregarFilaCabecera(table, new[] { "FECHA", "ACUMULADOR (°C)", "RETORNO (°C)", "Firma" });

            foreach (var p in datos)
            {
                AgregarFilaDatos(table, new[] { p.Fecha ?? "", p.Acumulador ?? "", p.Retorno ?? "", p.Firma ?? "" });
            }
            return table;
        }

        // ----- Tabla 9: Incendios -----
        private Table CrearTablaIncendios(string mes)
        {
            var datos = _ppclDb.GetIncendios(mes) ?? new List<PpclIncendios>();
            if (!datos.Any())
                datos = new List<PpclIncendios> { new PpclIncendios() };

            int numColumnas = 6;
            int[] anchos = { 80, 70, 80, 60, 250, 130 };
            var table = CrearTablaBase(numColumnas, anchos);
            AgregarFilaCabecera(table, new[] { "FECHA", "Tª (°C)", "Cloro (ppm)", "pH", "MEDIDAS CORRECTORAS", "Firma" });

            foreach (var p in datos)
            {
                AgregarFilaDatos(table, new[] { p.Fecha ?? "", p.Temperatura ?? "", p.Cloro ?? "", p.Ph ?? "", p.Medidas ?? "", p.Firma ?? "" });
            }
            return table;
        }

        // ================================================================================
        // SECCIÓN 4: MÉTODOS AUXILIARES PARA CONSTRUIR TABLAS EN FLOWDOCUMENT
        // ================================================================================
        private Table CrearTablaBase(int numColumnas, int[] anchos)
        {
            if (anchos == null || anchos.Length < numColumnas)
                throw new ArgumentException($"El array de anchos tiene {anchos?.Length ?? 0} elementos, pero se necesitan {numColumnas} columnas.");

            var table = new Table
            {
                CellSpacing = 0,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0.5)
            };
            for (int i = 0; i < numColumnas; i++)
                table.Columns.Add(new TableColumn { Width = new GridLength(anchos[i]) });

            table.RowGroups.Add(new TableRowGroup());
            return table;
        }

        private void AgregarFilaCabecera(Table table, string[] textos)
        {
            if (textos.Length != table.Columns.Count)
                throw new InvalidOperationException($"La cabecera tiene {textos.Length} celdas pero la tabla tiene {table.Columns.Count} columnas.");

            var row = new TableRow { Background = Brushes.AliceBlue, FontWeight = FontWeights.Bold, FontSize = 9 };
            foreach (var texto in textos)
                AgregarCelda(row, texto, true, 0);
            table.RowGroups[0].Rows.Add(row);
        }

        private void AgregarFilaDatos(Table table, string[] textos)
        {
            if (textos.Length != table.Columns.Count)
                throw new InvalidOperationException($"La fila de datos tiene {textos.Length} celdas pero la tabla tiene {table.Columns.Count} columnas.");

            var row = new TableRow();
            foreach (var texto in textos)
                AgregarCelda(row, texto ?? "", false, 0);
            table.RowGroups[0].Rows.Add(row);
        }

        private void AgregarCelda(TableRow row, string texto, bool esCabecera, int ancho)
        {
            var cell = new TableCell(new Paragraph(new Run(texto))
            {
                FontSize = esCabecera ? 9 : 9,
                FontWeight = esCabecera ? FontWeights.Bold : FontWeights.Normal,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(2)
            })
            {
                BorderBrush = Brushes.DarkGray,
                BorderThickness = new Thickness(0.5),
                Padding = new Thickness(3),
                Background = esCabecera ? Brushes.AliceBlue : Brushes.White
            };
            row.Cells.Add(cell);
        }

        // ================================================================================
        // SECCIÓN 5: PIE DE FIRMA
        // ================================================================================
        private Block CrearPieFirma(string firmaResponsable)
        {
            var section = new Section { Margin = new Thickness(0, 30, 0, 0) };
            var line = new Paragraph(new Run("─".PadRight(80, '─'))) { FontSize = 4, Foreground = Brushes.DarkBlue, Margin = new Thickness(0, 10, 0, 5) };
            section.Blocks.Add(line);
            section.Blocks.Add(new Paragraph(new Run($"Firma del Responsable PPCL: {firmaResponsable}")) { FontSize = 10, FontStyle = FontStyles.Italic, Margin = new Thickness(10, 0, 0, 0) });
            section.Blocks.Add(new Paragraph(new Run($"Fecha de impresión: {DateTime.Now:dd/MM/yyyy HH:mm}")) { FontSize = 8, Foreground = Brushes.Gray, Margin = new Thickness(10, 5, 0, 0) });
            return section;
        }

        // ================================================================================
        // SECCIÓN 6: EXPORTACIÓN A EXCEL
        // ================================================================================
        public void ExportarExcel(string rutaArchivo, string? mesUnico = null)
        {
            using (var workbook = new XLWorkbook())
            {
                var meses = ObtenerMesesAExportar(mesUnico);
                foreach (var mes in meses)
                {
                    var ws = workbook.Worksheets.Add(mes);
                    GenerarHojaMes(ws, mes);
                }
                workbook.SaveAs(rutaArchivo);
            }
        }

        private List<string> ObtenerMesesAExportar(string? mesUnico)
        {
            if (!string.IsNullOrEmpty(mesUnico))
                return new List<string> { mesUnico };

            return new List<string>
            {
                "ENERO", "FEBRERO", "MARZO", "ABRIL", "MAYO", "JUNIO",
                "JULIO", "AGOSTO", "SEPTIEMBRE", "OCTUBRE", "NOVIEMBRE", "DICIEMBRE"
            };
        }

        private void GenerarHojaMes(IXLWorksheet ws, string mes)
        {
            var puntosMuestreo = ObtenerPuntosMuestreo();
            var dictPuntos = puntosMuestreo.ToDictionary(p => p.Id, p => p.Nombre);
            var puntosTerminales = ObtenerDatosPuntosTerminales(mes, puntosMuestreo);
            var aperturaSemanal = ObtenerDatosAperturaSemanal(mes);
            var purgaAcumulador = ObtenerDatosPurgaAcumulador(mes);
            var turbidez = ObtenerDatosTurbidez(mes);
            var cloroPh = ObtenerDatosCloroPh(mes);
            var purgaMensual = ObtenerDatosPurgaMensual(mes);
            var depositosAfch = ObtenerDatosDepositosAfch(mes);
            var acumuladorRetorno = ObtenerDatosAcumuladorRetorno(mes);
            var incendios = ObtenerDatosIncendios(mes);

            int fila = 1;

            // Cabecera principal
            ws.Range(fila, 1, fila, 8).Merge().Value = "RESIDENCIA NUESTRA SEÑORA DE LAS NIEVES";
            ws.Cell(fila, 1).Style.Font.Bold = true; ws.Cell(fila, 1).Style.Font.FontSize = 14;
            ws.Cell(fila, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            fila++;

            ws.Range(fila, 1, fila, 8).Merge().Value = "REVISIONES MENSUALES, SEMANALES Y DIARIAS DE AGUA SANITARIA";
            ws.Cell(fila, 1).Style.Font.Italic = true;
            ws.Cell(fila, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            fila++;

            ws.Range(fila, 1, fila, 4).Merge().Value = $"MES: {mes.ToUpper()}";
            ws.Cell(fila, 1).Style.Font.Bold = true; ws.Cell(fila, 1).Style.Font.FontColor = XLColor.Red;
            ws.Cell(fila, 5).Value = "FIRMA RESPONSABLE PPCL:";
            ws.Cell(fila, 6).Value = "";
            fila++;

            // Tablas
            fila = EscribirTablaPuntosTerminalesExcel(ws, fila, puntosTerminales, dictPuntos);
            fila++;

            fila = EscribirTablaAperturaSemanalExcel(ws, fila, aperturaSemanal);
            fila++;

            fila = EscribirTablaPurgaAcumuladorExcel(ws, fila, purgaAcumulador);
            fila++;

            fila = EscribirTablaTurbidezExcel(ws, fila, turbidez);
            fila++;

            fila = EscribirTablaCloroPhExcel(ws, fila, cloroPh);
            fila++;

            fila = EscribirTablaPurgaMensualExcel(ws, fila, purgaMensual);
            fila++;

            fila = EscribirTablaDepositosAfchExcel(ws, fila, depositosAfch);
            fila++;

            fila = EscribirTablaAcumuladorRetornoExcel(ws, fila, acumuladorRetorno);
            fila++;

            fila = EscribirTablaIncendiosExcel(ws, fila, incendios);

            ws.Columns().AdjustToContents();
        }

        // Métodos auxiliares para obtener datos
        private List<PpclPuntoTerminal> ObtenerDatosPuntosTerminales(string mes, List<PuntoMuestreo> puntosMuestreo)
        {
            var datos = _ppclDb.GetPpclPuntosTerminales(mes) ?? new List<PpclPuntoTerminal>();
            if (!datos.Any())
                return puntosMuestreo.Select(p => new PpclPuntoTerminal { PuntoMuestreoId = p.Id }).ToList();
            return datos;
        }

        private List<PpclAperturaSemanal> ObtenerDatosAperturaSemanal(string mes) =>
            _ppclDb.GetAperturaSemanal(mes) ?? Enumerable.Range(1, 4).Select(i => new PpclAperturaSemanal { Semana = i.ToString() }).ToList();

        private List<PpclPurgaAcumulador> ObtenerDatosPurgaAcumulador(string mes) =>
            _ppclDb.GetPurgaAcumulador(mes) ?? Enumerable.Range(1, 4).Select(i => new PpclPurgaAcumulador { Semana = i.ToString() }).ToList();

        private List<PpclTurbidez> ObtenerDatosTurbidez(string mes) =>
            _ppclDb.GetTurbidez(mes) ?? Enumerable.Range(1, 4).Select(i => new PpclTurbidez { Semana = i.ToString() }).ToList();

        private List<PpclCloroPh> ObtenerDatosCloroPh(string mes) =>
            _ppclDb.GetCloroPh(mes) ?? Enumerable.Range(1, 31).Select(i => new PpclCloroPh()).ToList();

        private List<PpclPurgaMensual> ObtenerDatosPurgaMensual(string mes) =>
            _ppclDb.GetPurgaMensual(mes) ?? new List<PpclPurgaMensual> { new PpclPurgaMensual() };

        private List<PpclDepositoAfch> ObtenerDatosDepositosAfch(string mes) =>
            _ppclDb.GetDepositosAfch(mes) ?? Enumerable.Range(1, 4).Select(i => new PpclDepositoAfch { Semana = i.ToString() }).ToList();

        private List<PpclAcumuladorRetorno> ObtenerDatosAcumuladorRetorno(string mes) =>
            _ppclDb.GetAcumuladorRetorno(mes) ?? Enumerable.Range(1, 31).Select(i => new PpclAcumuladorRetorno()).ToList();

        private List<PpclIncendios> ObtenerDatosIncendios(string mes) =>
            _ppclDb.GetIncendios(mes) ?? new List<PpclIncendios> { new PpclIncendios() };

        // Funciones de escritura de tablas en Excel
        private int EscribirTablaPuntosTerminalesExcel(IXLWorksheet ws, int inicioFila, List<PpclPuntoTerminal> datos, Dictionary<int, string> dictPuntos)
        {
            string[] cabeceras = { "Elemento terminal", "Fecha", "TFRÍA <20º C", "TCALIENTE >50º C", "Cloro (0,4-1 ppm)", "Estado:", "Observaciones:", "Firma Responsable" };
            for (int i = 0; i < cabeceras.Length; i++)
                ws.Cell(inicioFila, i + 1).Value = cabeceras[i];
            var rangoCabecera = ws.Range(inicioFila, 1, inicioFila, cabeceras.Length);
            rangoCabecera.Style.Font.Bold = true;
            rangoCabecera.Style.Fill.BackgroundColor = XLColor.LightGray;
            rangoCabecera.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rangoCabecera.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            inicioFila++;

            foreach (var p in datos)
            {
                string nombre = dictPuntos.TryGetValue(p.PuntoMuestreoId, out var nom) ? nom : $"ID {p.PuntoMuestreoId}";
                ws.Cell(inicioFila, 1).Value = nombre;
                ws.Cell(inicioFila, 2).Value = p.Fecha;
                ws.Cell(inicioFila, 3).Value = p.TFria;
                ws.Cell(inicioFila, 4).Value = p.TCal;
                ws.Cell(inicioFila, 5).Value = p.Cloro;
                ws.Cell(inicioFila, 6).Value = p.Estado ?? "OK";
                ws.Cell(inicioFila, 7).Value = p.Observaciones;
                ws.Cell(inicioFila, 8).Value = p.Firma;
                AplicarEstiloFilaExcel(ws.Row(inicioFila));
                inicioFila++;
            }
            return inicioFila;
        }

        private int EscribirTablaAperturaSemanalExcel(IXLWorksheet ws, int inicioFila, List<PpclAperturaSemanal> datos)
        {
            ws.Range(inicioFila, 1, inicioFila, 8).Merge().Value = "APERTURA SEMANAL DE GRIFOS Y DUCHAS NO USADOS";
            ws.Cell(inicioFila, 1).Style.Font.Bold = true;
            ws.Cell(inicioFila, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            inicioFila++;

            string[] cabeceras = { "Semana", "Fecha", "OBSERVACIONES", "MEDIDAS CORRECTORAS", "PUNTOS TERMINALES ABIERTOS", "Firma Responsable", "", "" };
            for (int i = 0; i < cabeceras.Length; i++)
                ws.Cell(inicioFila, i + 1).Value = cabeceras[i];
            var rangoCab = ws.Range(inicioFila, 1, inicioFila, 6);
            rangoCab.Style.Font.Bold = true;
            rangoCab.Style.Fill.BackgroundColor = XLColor.LightGray;
            rangoCab.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rangoCab.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            inicioFila++;

            foreach (var p in datos)
            {
                ws.Cell(inicioFila, 1).Value = p.Semana;
                ws.Cell(inicioFila, 2).Value = p.Fecha;
                ws.Cell(inicioFila, 3).Value = p.Observaciones;
                ws.Cell(inicioFila, 4).Value = p.Medidas;
                ws.Cell(inicioFila, 5).Value = p.PuntosAbiertos;
                ws.Cell(inicioFila, 6).Value = p.Firma;
                AplicarEstiloFilaExcel(ws.Row(inicioFila));
                inicioFila++;
            }
            return inicioFila;
        }

        private int EscribirTablaPurgaAcumuladorExcel(IXLWorksheet ws, int inicioFila, List<PpclPurgaAcumulador> datos)
        {
            ws.Range(inicioFila, 1, inicioFila, 8).Merge().Value = "PURGA SEMANAL DE ACUMULADOR FINAL";
            ws.Cell(inicioFila, 1).Style.Font.Bold = true;
            ws.Cell(inicioFila, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            inicioFila++;

            string[] cabeceras = { "Semana", "Fecha", "OBSERVACIONES", "MEDIDAS CORRECTORAS", "Firma Responsable", "", "", "" };
            for (int i = 0; i < cabeceras.Length; i++)
                ws.Cell(inicioFila, i + 1).Value = cabeceras[i];
            var rangoCab = ws.Range(inicioFila, 1, inicioFila, 5);
            rangoCab.Style.Font.Bold = true;
            rangoCab.Style.Fill.BackgroundColor = XLColor.LightGray;
            rangoCab.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rangoCab.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            inicioFila++;

            foreach (var p in datos)
            {
                ws.Cell(inicioFila, 1).Value = p.Semana;
                ws.Cell(inicioFila, 2).Value = p.Fecha;
                ws.Cell(inicioFila, 3).Value = p.Observaciones;
                ws.Cell(inicioFila, 4).Value = p.Medidas;
                ws.Cell(inicioFila, 5).Value = p.Firma;
                AplicarEstiloFilaExcel(ws.Row(inicioFila));
                inicioFila++;
            }
            return inicioFila;
        }

        private int EscribirTablaTurbidezExcel(IXLWorksheet ws, int inicioFila, List<PpclTurbidez> datos)
        {
            ws.Range(inicioFila, 1, inicioFila, 8).Merge().Value = "MEDICIÓN SEMANAL DE TURBIDEZ <4";
            ws.Cell(inicioFila, 1).Style.Font.Bold = true;
            ws.Cell(inicioFila, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            inicioFila++;

            string[] cabeceras = {
                "Semana", "Fecha", "Turb. Fría (UNF)", "Turb. Caliente (UNF)",
                "MEDIDAS CORRECTORAS", "PUNTO TERMINAL REVISADO", "Firma Responsable", ""
            };
            for (int i = 0; i < cabeceras.Length; i++)
                ws.Cell(inicioFila, i + 1).Value = cabeceras[i];
            var rangoCab = ws.Range(inicioFila, 1, inicioFila, 7);
            rangoCab.Style.Font.Bold = true;
            rangoCab.Style.Fill.BackgroundColor = XLColor.LightGray;
            rangoCab.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rangoCab.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            inicioFila++;

            foreach (var p in datos)
            {
                ws.Cell(inicioFila, 1).Value = p.Semana;
                ws.Cell(inicioFila, 2).Value = p.Fecha;
                ws.Cell(inicioFila, 3).Value = p.TurbidezFria;
                ws.Cell(inicioFila, 4).Value = p.TurbidezCal;
                ws.Cell(inicioFila, 5).Value = p.Medidas;
                ws.Cell(inicioFila, 6).Value = p.PuntoRevisado;
                ws.Cell(inicioFila, 7).Value = p.Firma;
                AplicarEstiloFilaExcel(ws.Row(inicioFila));
                inicioFila++;
            }
            return inicioFila;
        }

        private int EscribirTablaCloroPhExcel(IXLWorksheet ws, int inicioFila, List<PpclCloroPh> datos)
        {
            ws.Range(inicioFila, 1, inicioFila, 8).Merge().Value = "REGISTRO DIARIO DE CLORO (0,4-1 ppm) Y pH";
            ws.Cell(inicioFila, 1).Style.Font.Bold = true;
            ws.Cell(inicioFila, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            inicioFila++;

            string[] cabeceras = { "FECHA", "pH", "Cloro", "ESTADO", "MEDIDAS CORRECTORAS", "Firma Responsable", "", "" };
            for (int i = 0; i < cabeceras.Length; i++)
                ws.Cell(inicioFila, i + 1).Value = cabeceras[i];
            var rangoCab = ws.Range(inicioFila, 1, inicioFila, 5);
            rangoCab.Style.Font.Bold = true;
            rangoCab.Style.Fill.BackgroundColor = XLColor.LightGray;
            rangoCab.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rangoCab.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            inicioFila++;

            foreach (var p in datos)
            {
                ws.Cell(inicioFila, 1).Value = p.Fecha;
                ws.Cell(inicioFila, 2).Value = p.Ph;
                ws.Cell(inicioFila, 3).Value = p.Cloro;
                ws.Cell(inicioFila, 4).Value = string.IsNullOrWhiteSpace(p.Estado) ? "OK" : p.Estado;
                ws.Cell(inicioFila, 5).Value = p.Medidas;
                ws.Cell(inicioFila, 6).Value = p.Firma;
                AplicarEstiloFilaExcel(ws.Row(inicioFila));
                inicioFila++;
            }
            return inicioFila;
        }

        private int EscribirTablaPurgaMensualExcel(IXLWorksheet ws, int inicioFila, List<PpclPurgaMensual> datos)
        {
            ws.Range(inicioFila, 1, inicioFila, 8).Merge().Value = "PURGA MENSUAL DE TUBERÍAS";
            ws.Cell(inicioFila, 1).Style.Font.Bold = true;
            ws.Cell(inicioFila, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            inicioFila++;

            string[] cabeceras = { "FECHA", "OBSERVACIONES", "MEDIDAS CORRECTORAS", "Firma Responsable", "", "", "", "" };
            for (int i = 0; i < cabeceras.Length; i++)
                ws.Cell(inicioFila, i + 1).Value = cabeceras[i];
            var rangoCab = ws.Range(inicioFila, 1, inicioFila, 4);
            rangoCab.Style.Font.Bold = true;
            rangoCab.Style.Fill.BackgroundColor = XLColor.LightGray;
            rangoCab.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rangoCab.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            inicioFila++;

            foreach (var p in datos)
            {
                ws.Cell(inicioFila, 1).Value = p.Fecha;
                ws.Cell(inicioFila, 2).Value = p.Observaciones;
                ws.Cell(inicioFila, 3).Value = p.Medidas;
                ws.Cell(inicioFila, 4).Value = p.Firma;
                AplicarEstiloFilaExcel(ws.Row(inicioFila));
                inicioFila++;
            }
            return inicioFila;
        }

        private int EscribirTablaDepositosAfchExcel(IXLWorksheet ws, int inicioFila, List<PpclDepositoAfch> datos)
        {
            ws.Range(inicioFila, 1, inicioFila, 8).Merge().Value = "MEDICIÓN SEMANAL DE TEMPERATURA EN DEPÓSITO DE AFCH";
            ws.Cell(inicioFila, 1).Style.Font.Bold = true;
            ws.Cell(inicioFila, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            inicioFila++;

            string[] cabeceras = { "Semana", "Fecha", "Temperatura DEPÓSITO", "MEDIDAS CORRECTORAS", "", "Firma Responsable", "", "" };
            for (int i = 0; i < cabeceras.Length; i++)
                ws.Cell(inicioFila, i + 1).Value = cabeceras[i];
            var rangoCab = ws.Range(inicioFila, 1, inicioFila, 6);
            rangoCab.Style.Font.Bold = true;
            rangoCab.Style.Fill.BackgroundColor = XLColor.LightGray;
            rangoCab.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rangoCab.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            inicioFila++;

            foreach (var p in datos)
            {
                ws.Cell(inicioFila, 1).Value = p.Semana;
                ws.Cell(inicioFila, 2).Value = p.Fecha;
                ws.Cell(inicioFila, 3).Value = p.Temperatura;
                ws.Cell(inicioFila, 4).Value = p.Medidas;
                ws.Cell(inicioFila, 6).Value = p.Firma;
                AplicarEstiloFilaExcel(ws.Row(inicioFila));
                inicioFila++;
            }
            return inicioFila;
        }

        private int EscribirTablaAcumuladorRetornoExcel(IXLWorksheet ws, int inicioFila, List<PpclAcumuladorRetorno> datos)
        {
            ws.Range(inicioFila, 1, inicioFila, 8).Merge().Value = "REGISTRO DIARIO DE TEMPERATURA DEL ACUMULADOR FINAL >60º C Y RETORNO >50º C";
            ws.Cell(inicioFila, 1).Style.Font.Bold = true;
            ws.Cell(inicioFila, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            inicioFila++;

            string[] cabeceras = { "FECHA", "ACUMULADOR T[º C]", "RETORNO T[º C]", "MEDIDAS CORRECTORAS", "Firma Responsable", "", "", "" };
            for (int i = 0; i < cabeceras.Length; i++)
                ws.Cell(inicioFila, i + 1).Value = cabeceras[i];
            var rangoCab = ws.Range(inicioFila, 1, inicioFila, 5);
            rangoCab.Style.Font.Bold = true;
            rangoCab.Style.Fill.BackgroundColor = XLColor.LightGray;
            rangoCab.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rangoCab.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            inicioFila++;

            foreach (var p in datos)
            {
                ws.Cell(inicioFila, 1).Value = p.Fecha;
                ws.Cell(inicioFila, 2).Value = p.Acumulador;
                ws.Cell(inicioFila, 3).Value = p.Retorno;
                ws.Cell(inicioFila, 4).Value = p.Medidas;
                ws.Cell(inicioFila, 5).Value = p.Firma;
                AplicarEstiloFilaExcel(ws.Row(inicioFila));
                inicioFila++;
            }
            return inicioFila;
        }

        private int EscribirTablaIncendiosExcel(IXLWorksheet ws, int inicioFila, List<PpclIncendios> datos)
        {
            ws.Range(inicioFila, 1, inicioFila, 8).Merge().Value = "REVISIONES MENSUALES DE AGUA CONTRA INCENDIOS";
            ws.Cell(inicioFila, 1).Style.Font.Bold = true;
            ws.Cell(inicioFila, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            inicioFila++;
            inicioFila++; // línea en blanco

            string[] cabeceras = { "FECHA", "T (º C)", "Cloro (ppm)", "pH", "MEDIDAS CORRECTORAS", "Firma Responsable", "", "" };
            for (int i = 0; i < cabeceras.Length; i++)
                ws.Cell(inicioFila, i + 1).Value = cabeceras[i];
            var rangoCab = ws.Range(inicioFila, 1, inicioFila, 6);
            rangoCab.Style.Font.Bold = true;
            rangoCab.Style.Fill.BackgroundColor = XLColor.LightGray;
            rangoCab.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rangoCab.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            inicioFila++;

            foreach (var p in datos)
            {
                ws.Cell(inicioFila, 1).Value = p.Fecha;
                ws.Cell(inicioFila, 2).Value = p.Temperatura;
                ws.Cell(inicioFila, 3).Value = p.Cloro;
                ws.Cell(inicioFila, 4).Value = p.Ph;
                ws.Cell(inicioFila, 5).Value = p.Medidas;
                ws.Cell(inicioFila, 6).Value = p.Firma;
                AplicarEstiloFilaExcel(ws.Row(inicioFila));
                inicioFila++;
            }
            return inicioFila;
        }

        private void AplicarEstiloFilaExcel(IXLRow row)
        {
            foreach (var cell in row.CellsUsed())
            {
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            }
        }

        // ================================================================================
        // SECCIÓN 7: OBTENER PUNTOS DE MUESTREO (CREA POR DEFECTO SI NO EXISTEN)
        // ================================================================================
        private List<PuntoMuestreo> ObtenerPuntosMuestreo()
        {
            var puntos = _db.GetPuntosMuestreo();
            if (puntos.Any()) return puntos;

            var nombresPorDefecto = new[]
            {
                "Habitación 104 - LAVABO", "Habitación 104 - DUCHA", "Habitación 109 - LAVABO",
                "Habitación 109 - DUCHA", "Habitación 204 - LAVABO", "Habitación 204 - DUCHA",
                "Habitación 209 - LAVABO", "Habitación 209 - DUCHA", "Habitación 223 - LAVABO",
                "Habitación 223 - DUCHA", "Enfermería Lavabo", "Cocina - Fregadero"
            };
            foreach (var nombre in nombresPorDefecto)
                _db.AddPuntoMuestreo(new PuntoMuestreo { Nombre = nombre, Uuid = Guid.NewGuid().ToString(), IsDeleted = false, FechaModificacion = DateTime.Now });
            return _db.GetPuntosMuestreo();
        }

        // ================================================================================
        // SECCIÓN 8: MÉTODOS DE IMPRESIÓN Y VISTA PREVIA
        // ================================================================================
        public void ImprimirInforme(FlowDocument doc)
        {
            var printDialog = new PrintDialog();
            if (printDialog.ShowDialog() == true)
            {
                var paginator = ((IDocumentPaginatorSource)doc).DocumentPaginator;
                printDialog.PrintDocument(paginator, "Informe PPCL - Residencia");
            }
        }

        public void ExportarAPdf(FlowDocument doc, string rutaArchivo)
        {
            try
            {
                string tempXps = Path.GetTempFileName() + ".xps";
                using (var xpsDoc = new XpsDocument(tempXps, FileAccess.ReadWrite))
                {
                    var writer = XpsDocument.CreateXpsDocumentWriter(xpsDoc);
                    writer.Write(((IDocumentPaginatorSource)doc).DocumentPaginator);
                }
                if (File.Exists(tempXps))
                {
                    File.Copy(tempXps, rutaArchivo, true);
                    File.Delete(tempXps);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error exportando: {ex.Message}");
                MessageBox.Show($"Error al exportar: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void VistaPrevia(FlowDocument doc, Window owner)
        {
            var ventana = new Window
            {
                Title = "Vista Previa - Informe PPCL",
                Width = 850,
                Height = 700,
                Owner = owner,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new FlowDocumentScrollViewer { Document = doc }
            };
            ventana.ShowDialog();
        }
    }
}