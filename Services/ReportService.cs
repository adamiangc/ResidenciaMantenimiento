using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace ResidenciaMantenimiento.Services
{
    public class ReportService
    {
        // ═══════════════════════════════════════════════════════
        //  MÉTODO MAESTRO · Estilo unificado para informes tabla
        // ═══════════════════════════════════════════════════════
        /// <summary>
        /// Genera un PDF con el estilo unificado: cabecera de residencia,
        /// título, subtítulo opcional con filtros, tabla y pie con paginación.
        /// </summary>
        public static void GenerarPdfEstandar(
            string rutaArchivo,
            string titulo,
            string subtitulo,
            string[] cabeceras,
            List<string[]> filas)
        {
            QuestPDF.Settings.License = LicenseType.Community;

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(9).FontFamily(Fonts.Arial));

                    // ── Cabecera ──
                    page.Header().Column(col =>
                    {
                        col.Item().Text("RESIDENCIA VIRGEN DE LAS NIEVES")
                            .FontSize(11).Bold();

                        col.Item().PaddingTop(2).Text(titulo)
                            .FontSize(14).Bold().FontColor("#1E3A8A");

                        if (!string.IsNullOrWhiteSpace(subtitulo))
                        {
                            col.Item().PaddingTop(2).Text(subtitulo)
                                .FontSize(9).FontColor(Colors.Grey.Darken2);
                        }

                        col.Item().PaddingTop(4).Text(
                            $"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}  ·  {filas.Count} registro(s)")
                            .FontSize(8).FontColor(Colors.Grey.Medium);

                        col.Item().PaddingTop(6).LineHorizontal(1).LineColor("#1E3A8A");
                    });

                    // ── Contenido ──
                    page.Content().PaddingVertical(10).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            for (int i = 0; i < cabeceras.Length; i++)
                                cols.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            foreach (var c in cabeceras)
                            {
                                header.Cell()
                                    .Background("#1E3A8A")
                                    .Padding(5)
                                    .Text(c)
                                    .FontColor(Colors.White)
                                    .Bold()
                                    .FontSize(9);
                            }
                        });

                        if (filas.Count == 0)
                        {
                            table.Cell().ColumnSpan((uint)cabeceras.Length)
                                .Padding(10)
                                .Text("(sin registros)")
                                .Italic().FontColor(Colors.Grey.Medium).FontSize(9);
                        }
                        else
                        {
                            foreach (var fila in filas)
                            {
                                for (int i = 0; i < cabeceras.Length; i++)
                                {
                                    var valor = i < fila.Length ? (fila[i] ?? "") : "";
                                    table.Cell()
                                        .BorderBottom(1).BorderColor(Colors.Grey.Lighten2)
                                        .Padding(4)
                                        .Text(valor).FontSize(9);
                                }
                            }
                        }
                    });

                    // ── Pie ──
                    page.Footer().AlignRight().Text(x =>
                    {
                        x.DefaultTextStyle(t => t.FontSize(8).FontColor(Colors.Grey.Medium));
                        x.Span("Página ");
                        x.CurrentPageNumber();
                        x.Span(" de ");
                        x.TotalPages();
                    });
                });
            }).GeneratePdf(rutaArchivo);
        }

        // ═══════════════════════════════════════════════════════
        //  MÉTODO MAESTRO · Variante "chuleta" (cuerpo en bloques)
        // ═══════════════════════════════════════════════════════
        /// <summary>
        /// Genera la chuleta diaria: misma cabecera y pie que el maestro,
        /// pero el cuerpo es un listado de bloques (una tarea por bloque).
        /// </summary>
        public static void GenerarPdfEstandarChuleta(
            string rutaArchivo,
            string titulo,
            string subtitulo,
            List<Mantenimiento> tareas)
        {
            QuestPDF.Settings.License = LicenseType.Community;

            var ordenadas = tareas
                .OrderByDescending(t => t.Urgente == 1)
                .ThenBy(t => t.FechaProgramada)
                .ToList();

            int totalUrgentes = ordenadas.Count(t => t.Urgente == 1);
            int totalNormales = ordenadas.Count - totalUrgentes;

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10).FontFamily(Fonts.Arial));

                    // ── Cabecera unificada ──
                    page.Header().Column(col =>
                    {
                        col.Item().Text("RESIDENCIA VIRGEN DE LAS NIEVES")
                            .FontSize(11).Bold();

                        col.Item().PaddingTop(2).Text(titulo)
                            .FontSize(14).Bold().FontColor("#1E3A8A");

                        if (!string.IsNullOrWhiteSpace(subtitulo))
                        {
                            col.Item().PaddingTop(2).Text(subtitulo)
                                .FontSize(9).FontColor(Colors.Grey.Darken2);
                        }

                        col.Item().PaddingTop(4).Text(
                            $"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}")
                            .FontSize(8).FontColor(Colors.Grey.Medium);

                        col.Item().PaddingTop(6).LineHorizontal(1).LineColor("#1E3A8A");
                    });

                    // ── Contenido: bloques ──
                    page.Content().PaddingVertical(10).Column(col =>
                    {
                        if (ordenadas.Count == 0)
                        {
                            col.Item().Padding(20).AlignCenter()
                                .Text("No hay tareas para este día.")
                                .Italic().FontColor(Colors.Grey.Medium);
                        }
                        else
                        {
                            for (int i = 0; i < ordenadas.Count; i++)
                            {
                                var t = ordenadas[i];
                                bool urgente = t.Urgente == 1;

                                string hora = "—";
                                if (t.FechaProgramada.HasValue &&
                                    t.FechaProgramada.Value.TimeOfDay != TimeSpan.Zero)
                                {
                                    hora = t.FechaProgramada.Value.ToString("HH:mm");
                                }

                                col.Item()
     .PaddingBottom(i < ordenadas.Count - 1 ? 20 : 0)
     .Row(row =>
     {
         // ── Barrita lateral de color ──
         row.ConstantItem(4)
            .Background(urgente ? "#DC2626" : "#3B82F6");

         // ── Tarjeta de la tarea ──
         row.RelativeItem()
            .Border(1)
            .BorderColor(urgente ? "#DC2626" : "#CBD5E1")
            .Background(urgente ? "#FEF2F2" : "#F8FAFC")
            .Padding(12)
            .Column(bloque =>
            {
                bloque.Item().Row(row2 =>
                {
                    row2.RelativeItem().Text(urgente ? "⚠️  URGENTE" : "🛠️  NORMAL")
                        .FontSize(12).Bold()
                        .FontColor(urgente ? "#991B1B" : "#1E40AF");

                    row2.ConstantItem(80).AlignRight()
                        .Text($"🕐  {hora}")
                        .FontSize(11).Bold()
                        .FontColor(Colors.Grey.Darken2);
                });

                bloque.Item().PaddingTop(4).LineHorizontal(0.5f)
                    .LineColor(urgente ? "#FCA5A5" : "#CBD5E1");

                bloque.Item().PaddingTop(6).Column(datos =>
                {
                    DatosTarea(datos, "📍 Ubicación:", t.NombreUbicacion ?? "—");
                    DatosTarea(datos, "📝 Descripción:", t.Descripcion ?? "—");
                    DatosTarea(datos, "👷 Técnico:", string.IsNullOrWhiteSpace(t.Tecnico) ? "No asignado" : t.Tecnico);
                    DatosTarea(datos, "🏷️ Categoría:", string.IsNullOrWhiteSpace(t.Categoria) ? t.Tipo ?? "—" : t.Categoria);
                    DatosTarea(datos, "🔧 Tipo:", t.Tipo ?? "—");
                    DatosTarea(datos, "📊 Estado:", t.Estado ?? "—");
                });
            });
     });
                            }
                        }
                    });

                    // ── Pie unificado con resumen ──
                    page.Footer().Column(col =>
                    {
                        col.Item().PaddingTop(6).LineHorizontal(0.5f).LineColor("#CBD5E1");
                        col.Item().PaddingTop(4).Row(row =>
                        {
                            row.RelativeItem()
                                .Text($"Resumen: {ordenadas.Count} tarea(s) · {totalUrgentes} urgente(s) · {totalNormales} normal(es)")
                                .FontSize(9).FontColor(Colors.Grey.Darken2);

                            row.ConstantItem(120).AlignRight().Text(x =>
                            {
                                x.DefaultTextStyle(t => t.FontSize(9).FontColor(Colors.Grey.Medium));
                                x.Span("Página ");
                                x.CurrentPageNumber();
                                x.Span(" de ");
                                x.TotalPages();
                            });
                        });
                    });
                });
            }).GeneratePdf(rutaArchivo);
        }

        // ═══════════════════════════════════════════════════════
        //  Wrapper · GenerarCualquierInforme (DataTable → maestro)
        // ═══════════════════════════════════════════════════════
        /// <summary>
        /// Compatibilidad con el flujo actual: recibe un DataTable y llama al maestro.
        /// Se usa desde InformesViewModel para los informes del combo.
        /// </summary>
        public static void GenerarCualquierInforme(
            string ruta,
            string titulo,
            DataTable datos)
        {
            GenerarCualquierInforme(ruta, titulo, "", datos);
        }

        /// <summary>
        /// Variante con subtítulo (filtros aplicados).
        /// </summary>
        public static void GenerarCualquierInforme(
            string ruta,
            string titulo,
            string subtitulo,
            DataTable datos)
        {
            // Extraer cabeceras
            var cabeceras = datos.Columns
                .Cast<DataColumn>()
                .Select(c => c.ColumnName)
                .ToArray();

            // Extraer filas
            var filas = new List<string[]>();
            foreach (DataRow row in datos.Rows)
            {
                var fila = new string[cabeceras.Length];
                for (int i = 0; i < cabeceras.Length; i++)
                {
                    var v = row[i];
                    fila[i] = v is DateTime dt
                        ? dt.ToString("dd/MM/yyyy")
                        : (v?.ToString() ?? "");
                }
                filas.Add(fila);
            }

            GenerarPdfEstandar(ruta, titulo, subtitulo, cabeceras, filas);
        }

        // ═══════════════════════════════════════════════════════
        //  Wrapper · GenerarChuletaDia (ahora usa el maestro-chuleta)
        // ═══════════════════════════════════════════════════════
        public static void GenerarChuletaDia(string rutaArchivo, DateTime fecha, List<Mantenimiento> tareas)
        {
            string fechaLarga = fecha.ToString("dddd, dd 'de' MMMM 'de' yyyy",
                new System.Globalization.CultureInfo("es-ES"));
            if (!string.IsNullOrEmpty(fechaLarga))
                fechaLarga = char.ToUpper(fechaLarga[0]) + fechaLarga.Substring(1);

            GenerarPdfEstandarChuleta(
                rutaArchivo,
                "TAREAS DEL DÍA",
                fechaLarga,
                tareas);
        }

        // ═══════════════════════════════════════════════════════
        //  Helper para la chuleta
        // ═══════════════════════════════════════════════════════
        private static void DatosTarea(ColumnDescriptor col, string etiqueta, string valor)
        {
            col.Item().PaddingBottom(2).Row(row =>
            {
                row.ConstantItem(100).Text(etiqueta)
                    .FontSize(10).SemiBold().FontColor(Colors.Grey.Darken2);
                row.RelativeItem().Text(valor)
                    .FontSize(10).FontColor(Colors.Grey.Darken4);
            });
        }
    }
}