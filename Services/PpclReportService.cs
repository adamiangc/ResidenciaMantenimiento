using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ResidenciaMantenimiento.Services
{
    /// <summary>
    /// Genera el PDF del PPCL con QuestPDF.
    /// Devuelve un PDF real que se abre con Acrobat, Chrome, Edge, etc.
    /// </summary>
    public class PpclReportService
    {
        private readonly PpclDatabaseService _ppclDb;
        private readonly DatabaseService _db;

        public PpclReportService()
        {
            _ppclDb = new PpclDatabaseService();
            _db = App.Database ?? new DatabaseService();
        }

        // ============================================================
        // API principal
        // ============================================================
        public void GenerarPdf(string rutaArchivo, string mes, string operario, string firmaResponsable)
        {
            QuestPDF.Settings.License = LicenseType.Community;

            // Cargar todos los datos
            var puntosMuestreo = _db.GetPuntosMuestreo() ?? new();
            var dictPuntos = puntosMuestreo.ToDictionary(p => p.Id, p => p.Nombre);

            var t1 = _ppclDb.GetPpclPuntosTerminales(mes);
            var t2 = _ppclDb.GetAperturaSemanal(mes);
            var t3 = _ppclDb.GetPurgaAcumulador(mes);
            var t4 = _ppclDb.GetTurbidez(mes);
            var t5 = _ppclDb.GetCloroPh(mes);
            var t6 = _ppclDb.GetPurgaMensual(mes);
            var t7 = _ppclDb.GetDepositosAfch(mes);
            var t8 = _ppclDb.GetAcumuladorRetorno(mes);
            var t9 = _ppclDb.GetIncendios(mes);

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());   // apaisado, entran mejor las tablas
                    page.Margin(1, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(8).FontFamily(Fonts.Arial));

                    // ── Cabecera ──
                    page.Header().Element(c => ComponerCabecera(c, mes, operario, firmaResponsable));

                    // ── Contenido ──
                    page.Content().PaddingVertical(8).Column(col =>
                    {
                        // Tabla 1
                        col.Item().Element(c => ComponerTabla(
                            c,
                            "1. PUNTOS TERMINALES",
                            new[] { "Punto", "Fecha", "TªFría", "TªCal", "Cloro", "Estado", "Observaciones", "Firma" },
                            t1.Select(p => new[]
                            {
                                dictPuntos.TryGetValue(p.PuntoMuestreoId, out var nom) ? nom : $"ID {p.PuntoMuestreoId}",
                                p.Fecha ?? "", p.TFria ?? "", p.TCal ?? "", p.Cloro ?? "",
                                string.IsNullOrWhiteSpace(p.Estado) ? "OK" : p.Estado,
                                p.Observaciones ?? "", p.Firma ?? ""
                            }).ToList()
                        ));

                        // Tabla 2
                        col.Item().Element(c => ComponerTabla(
                            c,
                            "2. APERTURA SEMANAL DE GRIFOS Y DUCHAS NO USADOS",
                            new[] { "Sem", "Fecha", "Observaciones", "Medidas", "Estado", "Puntos", "Firma" },
                            t2.Select(f => new[]
                            {
                                f.Semana ?? "", f.Fecha ?? "", f.Observaciones ?? "", f.Medidas ?? "",
                                string.IsNullOrWhiteSpace(f.Estado) ? "OK" : f.Estado,
                                f.PuntosAbiertos ?? "", f.Firma ?? ""
                            }).ToList()
                        ));

                        // Tabla 3
                        col.Item().Element(c => ComponerTabla(
                            c,
                            "3. PURGA SEMANAL DE ACUMULADOR FINAL",
                            new[] { "Sem", "Fecha", "Observaciones", "Medidas", "Estado", "Firma" },
                            t3.Select(f => new[]
                            {
                                f.Semana ?? "", f.Fecha ?? "", f.Observaciones ?? "", f.Medidas ?? "",
                                string.IsNullOrWhiteSpace(f.Estado) ? "OK" : f.Estado,
                                f.Firma ?? ""
                            }).ToList()
                        ));

                        // Tabla 4
                        col.Item().Element(c => ComponerTabla(
                            c,
                            "4. MEDICIÓN SEMANAL DE TURBIDEZ <4 NTU",
                            new[] { "Sem", "Fecha", "TurbFría", "TurbCal", "Punto Revisado", "Medidas", "Estado", "Firma" },
                            t4.Select(f => new[]
                            {
                                f.Semana ?? "", f.Fecha ?? "", f.TurbidezFria ?? "", f.TurbidezCal ?? "",
                                f.PuntoRevisado ?? "", f.Medidas ?? "",
                                string.IsNullOrWhiteSpace(f.Estado) ? "OK" : f.Estado,
                                f.Firma ?? ""
                            }).ToList()
                        ));

                        // Tabla 5
                        col.Item().Element(c => ComponerTabla(
                            c,
                            "5. REGISTRO DIARIO DE CLORO Y pH",
                            new[] { "Fecha", "Cloro", "pH", "Punto Revisado", "Medidas", "Estado", "Firma" },
                            t5.Select(f => new[]
                            {
                                f.Fecha ?? "", f.Cloro ?? "", f.Ph ?? "",
                                f.PuntoRevisado ?? "", f.Medidas ?? "",
                                string.IsNullOrWhiteSpace(f.Estado) ? "OK" : f.Estado,
                                f.Firma ?? ""
                            }).ToList()
                        ));

                        // Tabla 6
                        col.Item().Element(c => ComponerTabla(
                            c,
                            "6. PURGA MENSUAL DE TUBERÍAS EN EL PUNTO MÁS BAJO",
                            new[] { "Fecha", "Observaciones", "Medidas", "Estado", "Firma" },
                            t6.Select(f => new[]
                            {
                                f.Fecha ?? "", f.Observaciones ?? "", f.Medidas ?? "",
                                string.IsNullOrWhiteSpace(f.Estado) ? "OK" : f.Estado,
                                f.Firma ?? ""
                            }).ToList()
                        ));

                        // Tabla 7
                        col.Item().Element(c => ComponerTabla(
                            c,
                            "7. MEDICIÓN SEMANAL DE TEMPERATURA EN DEPÓSITOS AFCH",
                            new[] { "Sem", "Fecha", "Temperatura", "Depósito", "Medidas", "Estado", "Firma" },
                            t7.Select(f => new[]
                            {
                                f.Semana ?? "", f.Fecha ?? "", f.Temperatura ?? "", f.Deposito ?? "",
                                f.Medidas ?? "",
                                string.IsNullOrWhiteSpace(f.Estado) ? "OK" : f.Estado,
                                f.Firma ?? ""
                            }).ToList()
                        ));

                        // Tabla 8
                        col.Item().Element(c => ComponerTabla(
                            c,
                            "8. REGISTRO DIARIO DE TEMPERATURA DEL ACUMULADOR Y RETORNO",
                            new[] { "Fecha", "Acumulador", "Retorno", "Medidas", "Estado", "Firma" },
                            t8.Select(f => new[]
                            {
                                f.Fecha ?? "", f.Acumulador ?? "", f.Retorno ?? "", f.Medidas ?? "",
                                string.IsNullOrWhiteSpace(f.Estado) ? "OK" : f.Estado,
                                f.Firma ?? ""
                            }).ToList()
                        ));

                        // Tabla 9
                        col.Item().Element(c => ComponerTabla(
                            c,
                            "9. REVISIONES MENSUALES DE AGUA CONTRA INCENDIOS",
                            new[] { "Fecha", "Temperatura", "Cloro", "pH", "Medidas", "Estado", "Firma" },
                            t9.Select(f => new[]
                            {
                                f.Fecha ?? "", f.Temperatura ?? "", f.Cloro ?? "", f.Ph ?? "",
                                f.Medidas ?? "",
                                string.IsNullOrWhiteSpace(f.Estado) ? "OK" : f.Estado,
                                f.Firma ?? ""
                            }).ToList()
                        ));

                        // ── Pie de firma ──
                        col.Item().PaddingTop(20).Row(row =>
                        {
                            row.RelativeItem().Text("");
                            row.ConstantItem(250).Column(c =>
                            {
                                c.Item().PaddingTop(20).LineHorizontal(1).LineColor(Colors.Grey.Medium);
                                c.Item().Text($"Firma del Responsable PPCL: {firmaResponsable}")
                                    .FontSize(9).Italic();
                            });
                        });
                    });

                    // ── Pie de página ──
                    page.Footer().Row(row =>
                    {
                        row.RelativeItem().Text($"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}")
                            .FontSize(7).FontColor(Colors.Grey.Medium);
                        row.ConstantItem(100).AlignRight().Text(x =>
                        {
                            x.DefaultTextStyle(t => t.FontSize(7).FontColor(Colors.Grey.Medium));
                            x.Span("Página ");
                            x.CurrentPageNumber();
                            x.Span(" de ");
                            x.TotalPages();
                        });
                    });
                });
            }).GeneratePdf(rutaArchivo);
        }

        // ============================================================
        // Cabecera corporativa
        // ============================================================
        // ============================================================
        // Cabecera del informe (solo título + datos PPCL, sin datos empresa)
        // ============================================================
        private static void ComponerCabecera(IContainer container, string mes, string operario, string firma)
        {
            container.Column(col =>
            {
                col.Item().Column(c =>
                {
                    c.Item().Text("RESIDENCIA NUESTRA SEÑORA DE LAS NIEVES")
                        .FontSize(13).Bold();
                    c.Item().Text("REVISIONES MENSUALES, SEMANALES Y DIARIAS DE AGUA SANITARIA")
                        .FontSize(9).Bold().FontColor("#1E3A8A");
                    c.Item().PaddingTop(3).Text($"REGISTROS PPCL {DateTime.Now.Year}")
                             .FontSize(11).Bold();
                    c.Item().Text($"MES: {mes?.ToUpper() ?? "-"}")
                        .FontSize(12).Bold().FontColor(Colors.Red.Medium);
                    c.Item().Text($"OPERARIO: {operario}").FontSize(10);
                    c.Item().Text($"FIRMA RESPONSABLE PPCL: {firma}").FontSize(9).Italic();
                });

                col.Item().PaddingTop(6).LineHorizontal(1).LineColor("#1E3A8A");
            });
        }
        // ============================================================
        // Componer una tabla individual
        // ============================================================
        private static void ComponerTabla(IContainer container, string titulo, string[] cabeceras, List<string[]> filas)
        {
            container.PaddingTop(10).Column(col =>
            {
                // Título de sección
                col.Item().Text(titulo)
                    .FontSize(10).Bold().FontColor("#1E3A8A");

                col.Item().PaddingTop(3).Table(table =>
                {
                    // Todas las columnas del mismo ancho relativo
                    table.ColumnsDefinition(columns =>
                    {
                        for (int i = 0; i < cabeceras.Length; i++)
                            columns.RelativeColumn();
                    });

                    // Cabecera
                    table.Header(header =>
                    {
                        foreach (var cab in cabeceras)
                        {
                            header.Cell()
                                .Background("#1E3A8A")
                                .Padding(4)
                                .Text(cab)
                                .FontColor(Colors.White)
                                .Bold()
                                .FontSize(8);
                        }
                    });

                    // Si no hay filas → mensaje
                    if (filas.Count == 0)
                    {
                        table.Cell().ColumnSpan((uint)cabeceras.Length)
                            .Padding(6).Text("(sin registros)")
                            .Italic().FontColor(Colors.Grey.Medium).FontSize(8);
                    }
                    else
                    {
                        foreach (var fila in filas)
                        {
                            for (int i = 0; i < cabeceras.Length; i++)
                            {
                                var valor = i < fila.Length ? (fila[i] ?? "") : "";
                                var celda = table.Cell()
                                    .BorderBottom(1).BorderColor(Colors.Grey.Lighten2)
                                    .Padding(4);

                                // Colorear Estado
                                if (cabeceras[i] == "Estado" || cabeceras[i] == "Est.")
                                {
                                    if (valor == "INC")
                                        celda.Text(valor).FontColor(Colors.Red.Medium).Bold().FontSize(8);
                                    else
                                        celda.Text(valor).FontColor(Colors.Green.Darken1).FontSize(8);
                                }
                                else
                                {
                                    celda.Text(valor).FontSize(8);
                                }
                            }
                        }
                    }
                });
            });
        }
    }
}