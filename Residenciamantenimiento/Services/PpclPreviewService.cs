using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ResidenciaMantenimiento.Services
{
    public class PpclPreviewService
    {
        // ============================================================
        // Desde BD · lo que se va a EXPORTAR al móvil
        // ============================================================
        public PpclPreviewData ConstruirDesdeBD(string mes, string operario, string firma)
        {
            var mesSeguro = mes ?? "";
            var operarioSeguro = operario ?? "";
            var firmaSegura = firma ?? "";

            var ppclDb = new PpclDatabaseService();

            var data = new PpclPreviewData
            {
                Titulo = "📤 Exportar al móvil — Vista previa",
                Subtitulo = "Esto es lo que se enviará al móvil como TXT.",
                Mes = mesSeguro,
                Operario = operarioSeguro,
                Firma = firmaSegura,
                Origen = "PC",
                FechaTexto = DateTime.Now.ToString("dd/MM/yyyy HH:mm")
            };

            var nombresPuntos = CargarNombresPuntos();
            var nombresUbicaciones = CargarNombresUbicaciones();

            // Cargar datos de BD
            var t1 = ppclDb.GetPpclPuntosTerminales(mesSeguro);
            var t2 = ppclDb.GetAperturaSemanal(mesSeguro);
            var t3 = ppclDb.GetPurgaAcumulador(mesSeguro);
            var t4 = ppclDb.GetTurbidez(mesSeguro);
            var t5 = ppclDb.GetCloroPh(mesSeguro);
            var t6 = ppclDb.GetPurgaMensual(mesSeguro);
            var t7 = ppclDb.GetDepositosAfch(mesSeguro);
            var t8 = ppclDb.GetAcumuladorRetorno(mesSeguro);
            var t9 = ppclDb.GetIncendios(mesSeguro);

            // ── Tabla 1 ──
            data.Tablas.Add(new PpclPreviewTabla
            {
                Titulo = "🚿 1. Puntos Terminales",
                Columnas = new List<string> { "Punto", "Fecha", "TªFría", "TªCal", "Cloro", "Estado", "Obs.", "Firma" },
                Filas = t1.Select(p => new FilaPreview(new[]
                {
                    ResolverNombrePunto(p.PuntoMuestreoId, nombresPuntos),
                    p.Fecha ?? "", p.TFria ?? "", p.TCal ?? "", p.Cloro ?? "",
                    NormalizarEstado(p.Estado), p.Observaciones ?? "", p.Firma ?? ""
                })).ToList()
            });

            // ── Tabla 2 ──
            data.Tablas.Add(new PpclPreviewTabla
            {
                Titulo = "🚰 2. Apertura Semanal",
                Columnas = new List<string> { "Sem", "Fecha", "Observaciones", "Medidas", "Estado", "Puntos Abiertos", "Firma" },
                Filas = t2.Select(f => new FilaPreview(new[]
                {
                    f.Semana ?? "", f.Fecha ?? "", f.Observaciones ?? "", f.Medidas ?? "",
                    NormalizarEstado(f.Estado), f.PuntosAbiertos ?? "", f.Firma ?? ""
                })).ToList()
            });

            // ── Tabla 3 ──
            data.Tablas.Add(new PpclPreviewTabla
            {
                Titulo = "🔧 3. Purga Acumulador",
                Columnas = new List<string> { "Sem", "Fecha", "Observaciones", "Medidas", "Estado", "Firma" },
                Filas = t3.Select(f => new FilaPreview(new[]
                {
                    f.Semana ?? "", f.Fecha ?? "", f.Observaciones ?? "", f.Medidas ?? "",
                    NormalizarEstado(f.Estado), f.Firma ?? ""
                })).ToList()
            });

            // ── Tabla 4 ──
            data.Tablas.Add(new PpclPreviewTabla
            {
                Titulo = "🔬 4. Turbidez",
                Columnas = new List<string> { "Sem", "Fecha", "TurbFría", "TurbCal", "Punto", "Medidas", "Estado", "Firma" },
                Filas = t4.Select(f => new FilaPreview(new[]
                {
                    f.Semana ?? "", f.Fecha ?? "", f.TurbidezFria ?? "", f.TurbidezCal ?? "",
                    MarcarPuntoRevisado(f.PuntoRevisado, nombresUbicaciones), f.Medidas ?? "",
                    NormalizarEstado(f.Estado), f.Firma ?? ""
                })).ToList()
            });

            // ── Tabla 5 ──
            data.Tablas.Add(new PpclPreviewTabla
            {
                Titulo = "⚗️ 5. Cloro/pH",
                Columnas = new List<string> { "Fecha", "Cloro", "pH", "Punto", "Medidas", "Estado", "Firma" },
                Filas = t5.Select(f => new FilaPreview(new[]
                {
                    f.Fecha ?? "", f.Cloro ?? "", f.Ph ?? "",
                    MarcarPuntoRevisado(f.PuntoRevisado, nombresUbicaciones), f.Medidas ?? "",
                    NormalizarEstado(f.Estado), f.Firma ?? ""
                })).ToList()
            });

            // ── Tabla 6 ──
            data.Tablas.Add(new PpclPreviewTabla
            {
                Titulo = "🔩 6. Purga Mensual",
                Columnas = new List<string> { "Fecha", "Observaciones", "Medidas", "Estado", "Firma" },
                Filas = t6.Select(f => new FilaPreview(new[]
                {
                    f.Fecha ?? "", f.Observaciones ?? "", f.Medidas ?? "",
                    NormalizarEstado(f.Estado), f.Firma ?? ""
                })).ToList()
            });

            // ── Tabla 7 ──
            data.Tablas.Add(new PpclPreviewTabla
            {
                Titulo = "🏭 7. Depósitos AFCH",
                Columnas = new List<string> { "Sem", "Fecha", "Temperatura", "Depósito", "Medidas", "Estado", "Firma" },
                Filas = t7.Select(f => new FilaPreview(new[]
                {
                    f.Semana ?? "", f.Fecha ?? "", f.Temperatura ?? "", f.Deposito ?? "",
                    f.Medidas ?? "", NormalizarEstado(f.Estado), f.Firma ?? ""
                })).ToList()
            });

            // ── Tabla 8 ──
            data.Tablas.Add(new PpclPreviewTabla
            {
                Titulo = "🌡️ 8. Acumulador / Retorno",
                Columnas = new List<string> { "Fecha", "Acumulador", "Retorno", "Medidas", "Estado", "Firma" },
                Filas = t8.Select(f => new FilaPreview(new[]
                {
                    f.Fecha ?? "", f.Acumulador ?? "", f.Retorno ?? "", f.Medidas ?? "",
                    NormalizarEstado(f.Estado), f.Firma ?? ""
                })).ToList()
            });

            // ── Tabla 9 ──
            data.Tablas.Add(new PpclPreviewTabla
            {
                Titulo = "🔥 9. Incendios",
                Columnas = new List<string> { "Fecha", "Temperatura", "Cloro", "pH", "Medidas", "Estado", "Firma" },
                Filas = t9.Select(f => new FilaPreview(new[]
                {
                    f.Fecha ?? "", f.Temperatura ?? "", f.Cloro ?? "", f.Ph ?? "", f.Medidas ?? "",
                    NormalizarEstado(f.Estado), f.Firma ?? ""
                })).ToList()
            });

            // 🆕 Calcular avisos sanitarios
            data.Avisos = CalcularAvisosDesdeBD(t1, t2, t3, t4, t5, t7, t9, nombresPuntos);

            return data;
        }

        // ============================================================
        // Desde TXT · lo que se va a IMPORTAR del móvil
        // ============================================================
        public PpclPreviewData ConstruirDesdeTxt(string rutaTxt, string nombreArchivo)
        {
            var nombresPuntos = CargarNombresPuntos();
            var nombresUbicaciones = CargarNombresUbicaciones();

            var data = new PpclPreviewData
            {
                Titulo = "📥 Importar PPCL — Vista previa",
                Subtitulo = $"Archivo: {nombreArchivo}",
                Origen = "MÓVIL",
                FechaTexto = DateTime.Now.ToString("dd/MM/yyyy HH:mm")
            };

            try
            {
                var texto = File.ReadAllText(rutaTxt);
                var json = ExtraerJson(texto);
                if (json == null)
                {
                    data.AvisosCriticos.Add("No se ha podido extraer el bloque JSON del TXT");
                    return data;
                }

                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("meta", out var meta))
                {
                    data.Mes = meta.TryGetProperty("mes", out var m) ? m.GetString() ?? "" : "";
                    data.Operario = meta.TryGetProperty("operario", out var o) ? o.GetString() ?? "" : "";
                    data.Firma = meta.TryGetProperty("firmaResponsable", out var f) ? f.GetString() ?? "" : "";
                }

                if (!root.TryGetProperty("datos", out var datos))
                {
                    data.AvisosCriticos.Add("El JSON no contiene 'datos'");
                    return data;
                }

                if (string.IsNullOrWhiteSpace(data.Mes) && datos.TryGetProperty("mes", out var m2))
                    data.Mes = m2.GetString() ?? "";

                // ── Tabla 1 ──
                var filas1 = new List<FilaPreview>();
                if (datos.TryGetProperty("tabla1", out var t1) && t1.ValueKind == JsonValueKind.Array)
                {
                    foreach (var it in t1.EnumerateArray())
                    {
                        int pid = GetInt(it, "puntoId");
                        string puntoTxt = ResolverNombrePunto(pid, nombresPuntos);

                        if (pid == 0 &&
                            (GetStr(it, "tFria") != "" || GetStr(it, "tCal") != "" || GetStr(it, "cloro") != ""))
                        {
                            data.AvisosCriticos.Add(
                                $"Puntos Terminales: fila con datos SIN punto (obs: {GetStr(it, "observaciones")})");
                        }

                        filas1.Add(new FilaPreview(new[]
                        {
                            puntoTxt,
                            GetStr(it, "fecha"),
                            GetStr(it, "tFria"),
                            GetStr(it, "tCal"),
                            GetStr(it, "cloro"),
                            NormalizarEstado(GetStr(it, "estado")),
                            GetStr(it, "observaciones"),
                            GetStr(it, "firma")
                        }));
                    }
                }
                data.Tablas.Add(new PpclPreviewTabla
                {
                    Titulo = "🚿 1. Puntos Terminales",
                    Columnas = new List<string> { "Punto", "Fecha", "TªFría", "TªCal", "Cloro", "Estado", "Obs.", "Firma" },
                    Filas = filas1
                });

                // ── Tabla 2 ──
                data.Tablas.Add(ConstruirTablaFilas(datos, "tabla2", "🚰 2. Apertura Semanal",
                    new[] { "Sem", "Fecha", "Observaciones", "Medidas", "Estado", "Puntos", "Firma" },
                    new[] { "semana", "fecha", "observaciones", "medidas", "estado", "puntosAbiertos", "firma" }));

                // ── Tabla 3 ──
                data.Tablas.Add(ConstruirTablaFilas(datos, "tabla3", "🔧 3. Purga Acumulador",
                    new[] { "Sem", "Fecha", "Observaciones", "Medidas", "Estado", "Firma" },
                    new[] { "semana", "fecha", "observaciones", "medidas", "estado", "firma" }));

                // ── Tabla 4 ──
                data.Tablas.Add(ConstruirTablaFilas(datos, "tabla4", "🔬 4. Turbidez",
                    new[] { "Sem", "Fecha", "TurbFría", "TurbCal", "Punto", "Medidas", "Estado", "Firma" },
                    new[] { "semana", "fecha", "turbidezFria", "turbidezCal", "puntoRevisado", "medidas", "estado", "firma" },
                    nombresUbicaciones, 4));

                // ── Tabla 5 ──
                data.Tablas.Add(ConstruirTablaArray(datos, "tabla5", "⚗️ 5. Cloro/pH",
                    new[] { "Fecha", "Cloro", "pH", "Punto", "Medidas", "Estado", "Firma" },
                    new[] { "fecha", "cloro", "ph", "puntoRevisado", "medidas", "estado", "firma" },
                    nombresUbicaciones, 3));

                // ── Tabla 6 ──
                data.Tablas.Add(ConstruirTablaFilas(datos, "tabla6", "🔩 6. Purga Mensual",
                    new[] { "Fecha", "Observaciones", "Medidas", "Estado", "Firma" },
                    new[] { "fecha", "observaciones", "medidas", "estado", "firma" }));

                // ── Tabla 7 ──
                data.Tablas.Add(ConstruirTablaFilas(datos, "tabla7", "🏭 7. Depósitos AFCH",
                    new[] { "Sem", "Fecha", "Temperatura", "Depósito", "Medidas", "Estado", "Firma" },
                    new[] { "semana", "fecha", "temperatura", "deposito", "medidas", "estado", "firma" }));

                // ── Tabla 8 ──
                data.Tablas.Add(ConstruirTablaArray(datos, "tabla8", "🌡️ 8. Acumulador / Retorno",
                    new[] { "Fecha", "Acumulador", "Retorno", "Medidas", "Estado", "Firma" },
                    new[] { "fecha", "acumulador", "retorno", "medidas", "estado", "firma" }));

                // ── Tabla 9 ──
                data.Tablas.Add(ConstruirTablaFilas(datos, "tabla9", "🔥 9. Incendios",
                    new[] { "Fecha", "Temperatura", "Cloro", "pH", "Medidas", "Estado", "Firma" },
                    new[] { "fecha", "temperatura", "cloro", "ph", "medidas", "estado", "firma" }));

                // 🆕 Calcular avisos sanitarios desde el JSON
                data.Avisos = CalcularAvisosDesdeJson(datos, nombresPuntos);
            }
            catch (Exception ex)
            {
                data.AvisosCriticos.Add($"Error al parsear el TXT: {ex.Message}");
            }

            return data;
        }

        // ============================================================
        // Verificaciones sanitarias · desde modelos de BD
        // ============================================================
        private static List<string> CalcularAvisosDesdeBD(
            List<PpclPuntoTerminal> t1,
            List<PpclAperturaSemanal> t2,
            List<PpclPurgaAcumulador> t3,
            List<PpclTurbidez> t4,
            List<PpclCloroPh> t5,
            List<PpclDepositoAfch> t7,
            List<PpclIncendios> t9,
            Dictionary<int, string> nombresPuntos)
        {
            var avisos = new List<string>();

            // ── Tabla 1 · Puntos Terminales ──
            foreach (var p in t1)
            {
                string nombre = nombresPuntos.TryGetValue(p.PuntoMuestreoId, out var n) ? n : $"(punto {p.PuntoMuestreoId})";
                if (decimal.TryParse(p.TFria?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tf) && tf >= 20)
                    avisos.Add($"🌡️ \"{nombre}\": TªFría {tf}°C ≥ 20°C (legionela)");
                if (decimal.TryParse(p.TCal?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tc) && tc < 60)
                    avisos.Add($"🌡️ \"{nombre}\": TªCaliente {tc}°C < 60°C (legionela)");
                if (decimal.TryParse(p.Cloro?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var cl) && (cl < 0.4m || cl > 1.0m))
                    avisos.Add($"⚗️ \"{nombre}\": cloro {cl} fuera de rango (0.4-1.0 ppm)");
            }

            // ── Tabla 2 · Apertura Semanal ──
            var semanas2 = t2.Where(f => !string.IsNullOrWhiteSpace(f.Fecha)).Select(f => f.Semana).ToList();
            foreach (var s in new[] { "1", "2", "3", "4" })
                if (!semanas2.Contains(s))
                    avisos.Add($"🚰 Apertura Sem {s}: sin rellenar");
            foreach (var f in t2)
                if (f.Estado == "INC" && string.IsNullOrWhiteSpace(f.Observaciones))
                    avisos.Add($"🚰 Apertura Sem {f.Semana}: marcada INC sin observaciones");

            // ── Tabla 3 · Purga Acumulador ──
            var semanas3 = t3.Where(f => !string.IsNullOrWhiteSpace(f.Fecha)).Select(f => f.Semana).ToList();
            foreach (var s in new[] { "1", "2", "3", "4" })
                if (!semanas3.Contains(s))
                    avisos.Add($"🔧 Purga Acum. Sem {s}: sin rellenar");

            // ── Tabla 4 · Turbidez ──
            foreach (var f in t4)
            {
                if (decimal.TryParse(f.TurbidezFria?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tf) && tf >= 4)
                    avisos.Add($"🔬 Turbidez Sem {f.Semana} (fría): {tf} NTU ≥ 4");
                if (decimal.TryParse(f.TurbidezCal?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tc) && tc >= 4)
                    avisos.Add($"🔬 Turbidez Sem {f.Semana} (caliente): {tc} NTU ≥ 4");
            }

            // ── Tabla 5 · Cloro/pH ──
            foreach (var f in t5)
            {
                if (decimal.TryParse(f.Cloro?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var c) && (c < 0.4m || c > 1.0m))
                    avisos.Add($"⚗️ Cloro/pH {f.Fecha}: cloro {c} fuera (0.4-1.0)");
                if (decimal.TryParse(f.Ph?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var ph) && (ph < 6.5m || ph > 8.5m))
                    avisos.Add($"⚗️ Cloro/pH {f.Fecha}: pH {ph} fuera (6.5-8.5)");
            }

            // ── Tabla 7 · Depósitos AFCH ──
            foreach (var f in t7)
            {
                if (decimal.TryParse(f.Temperatura?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var t) && t < 60)
                    avisos.Add($"🏭 Depósitos AFCH Sem {f.Semana}: {t}°C < 60°C");
            }

            // ── Tabla 9 · Incendios ──
            foreach (var f in t9)
            {
                if (decimal.TryParse(f.Cloro?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var c) && (c < 0.5m || c > 1.0m))
                    avisos.Add($"🔥 Incendios: cloro {c} fuera (0.5-1.0)");
                if (decimal.TryParse(f.Ph?.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var ph) && (ph < 6.5m || ph > 9.0m))
                    avisos.Add($"🔥 Incendios: pH {ph} fuera (6.5-9.0)");
            }

            return avisos;
        }

        // ============================================================
        // Verificaciones sanitarias · desde JSON entrante
        // ============================================================
        private static List<string> CalcularAvisosDesdeJson(JsonElement datos, Dictionary<int, string> nombresPuntos)
        {
            var avisos = new List<string>();

            // ── Tabla 1 ──
            if (datos.TryGetProperty("tabla1", out var t1) && t1.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in t1.EnumerateArray())
                {
                    int pid = GetInt(it, "puntoId");
                    string nombre = nombresPuntos.TryGetValue(pid, out var n) ? n : $"(punto {pid})";
                    if (decimal.TryParse(GetStr(it, "tFria").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tf) && tf >= 20)
                        avisos.Add($"🌡️ \"{nombre}\": TªFría {tf}°C ≥ 20°C (legionela)");
                    if (decimal.TryParse(GetStr(it, "tCal").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tc) && tc < 60)
                        avisos.Add($"🌡️ \"{nombre}\": TªCaliente {tc}°C < 60°C (legionela)");
                    if (decimal.TryParse(GetStr(it, "cloro").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var cl) && (cl < 0.4m || cl > 1.0m))
                        avisos.Add($"⚗️ \"{nombre}\": cloro {cl} fuera de rango (0.4-1.0 ppm)");
                }
            }

            // ── Tabla 2 ──
            if (datos.TryGetProperty("tabla2", out var t2) &&
                t2.TryGetProperty("filas", out var f2) && f2.ValueKind == JsonValueKind.Array)
            {
                var semanas = new HashSet<string>();
                foreach (var it in f2.EnumerateArray())
                {
                    var semana = GetStr(it, "semana");
                    var fecha = GetStr(it, "fecha");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var obs = GetStr(it, "observaciones");
                    if (!string.IsNullOrWhiteSpace(fecha)) semanas.Add(semana);
                    if (estado == "INC" && string.IsNullOrWhiteSpace(obs))
                        avisos.Add($"🚰 Apertura Sem {semana}: marcada INC sin observaciones");
                }
                foreach (var s in new[] { "1", "2", "3", "4" })
                    if (!semanas.Contains(s))
                        avisos.Add($"🚰 Apertura Sem {s}: sin rellenar");
            }

            // ── Tabla 3 ──
            if (datos.TryGetProperty("tabla3", out var t3) &&
                t3.TryGetProperty("filas", out var f3) && f3.ValueKind == JsonValueKind.Array)
            {
                var semanas = new HashSet<string>();
                foreach (var it in f3.EnumerateArray())
                    if (!string.IsNullOrWhiteSpace(GetStr(it, "fecha")))
                        semanas.Add(GetStr(it, "semana"));
                foreach (var s in new[] { "1", "2", "3", "4" })
                    if (!semanas.Contains(s))
                        avisos.Add($"🔧 Purga Acum. Sem {s}: sin rellenar");
            }

            // ── Tabla 4 ──
            if (datos.TryGetProperty("tabla4", out var t4) &&
                t4.TryGetProperty("filas", out var f4) && f4.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in f4.EnumerateArray())
                {
                    if (decimal.TryParse(GetStr(it, "turbidezFria").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tf) && tf >= 4)
                        avisos.Add($"🔬 Turbidez Sem {GetStr(it, "semana")} (fría): {tf} NTU ≥ 4");
                    if (decimal.TryParse(GetStr(it, "turbidezCal").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tc) && tc >= 4)
                        avisos.Add($"🔬 Turbidez Sem {GetStr(it, "semana")} (caliente): {tc} NTU ≥ 4");
                }
            }

            // ── Tabla 5 ──
            if (datos.TryGetProperty("tabla5", out var t5) && t5.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in t5.EnumerateArray())
                {
                    var fecha = GetStr(it, "fecha");
                    if (decimal.TryParse(GetStr(it, "cloro").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var c) && (c < 0.4m || c > 1.0m))
                        avisos.Add($"⚗️ Cloro/pH {fecha}: cloro {c} fuera (0.4-1.0)");
                    if (decimal.TryParse(GetStr(it, "ph").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var ph) && (ph < 6.5m || ph > 8.5m))
                        avisos.Add($"⚗️ Cloro/pH {fecha}: pH {ph} fuera (6.5-8.5)");
                }
            }

            // ── Tabla 7 ──
            if (datos.TryGetProperty("tabla7", out var t7) &&
                t7.TryGetProperty("filas", out var f7) && f7.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in f7.EnumerateArray())
                {
                    if (decimal.TryParse(GetStr(it, "temperatura").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var t) && t < 60)
                        avisos.Add($"🏭 Depósitos AFCH Sem {GetStr(it, "semana")}: {t}°C < 60°C");
                }
            }

            // ── Tabla 9 ──
            if (datos.TryGetProperty("tabla9", out var t9) &&
                t9.TryGetProperty("filas", out var f9) && f9.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in f9.EnumerateArray())
                {
                    if (decimal.TryParse(GetStr(it, "cloro").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var c) && (c < 0.5m || c > 1.0m))
                        avisos.Add($"🔥 Incendios: cloro {c} fuera (0.5-1.0)");
                    if (decimal.TryParse(GetStr(it, "ph").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var ph) && (ph < 6.5m || ph > 9.0m))
                        avisos.Add($"🔥 Incendios: pH {ph} fuera (6.5-9.0)");
                }
            }

            return avisos;
        }

        // ============================================================
        // Helpers · Construcción de tablas
        // ============================================================
        private static PpclPreviewTabla ConstruirTablaFilas(JsonElement datos, string key, string titulo,
            string[] cols, string[] props,
            HashSet<string>? nombresUbicaciones = null, int indiceColumnaMarcar = -1)
        {
            var filas = new List<FilaPreview>();
            if (datos.TryGetProperty(key, out var tabla) &&
                tabla.ValueKind == JsonValueKind.Object &&
                tabla.TryGetProperty("filas", out var f) &&
                f.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in f.EnumerateArray())
                {
                    var row = new string[props.Length];
                    for (int i = 0; i < props.Length; i++)
                    {
                        string valor = GetStr(it, props[i]);
                        if (props[i] == "estado")
                            row[i] = NormalizarEstado(valor);
                        else if (i == indiceColumnaMarcar && nombresUbicaciones != null)
                            row[i] = MarcarPuntoRevisado(valor, nombresUbicaciones);
                        else
                            row[i] = valor;
                    }
                    filas.Add(new FilaPreview(row));
                }
            }
            return new PpclPreviewTabla
            {
                Titulo = titulo,
                Columnas = cols.ToList(),
                Filas = filas
            };
        }

        private static PpclPreviewTabla ConstruirTablaArray(JsonElement datos, string key, string titulo,
            string[] cols, string[] props,
            HashSet<string>? nombresUbicaciones = null, int indiceColumnaMarcar = -1)
        {
            var filas = new List<FilaPreview>();
            if (datos.TryGetProperty(key, out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in arr.EnumerateArray())
                {
                    var row = new string[props.Length];
                    for (int i = 0; i < props.Length; i++)
                    {
                        string valor = GetStr(it, props[i]);
                        if (props[i] == "estado")
                            row[i] = NormalizarEstado(valor);
                        else if (i == indiceColumnaMarcar && nombresUbicaciones != null)
                            row[i] = MarcarPuntoRevisado(valor, nombresUbicaciones);
                        else
                            row[i] = valor;
                    }
                    filas.Add(new FilaPreview(row));
                }
            }
            return new PpclPreviewTabla
            {
                Titulo = titulo,
                Columnas = cols.ToList(),
                Filas = filas
            };
        }

        // ============================================================
        // Helpers · JSON
        // ============================================================
        private static string? ExtraerJson(string texto)
        {
            const string start = "@@JSON_START@@";
            const string end = "@@JSON_END@@";
            int i = texto.IndexOf(start, StringComparison.Ordinal);
            if (i < 0) return null;
            i += start.Length;
            int j = texto.IndexOf(end, i, StringComparison.Ordinal);
            if (j < 0) return null;
            return texto.Substring(i, j - i).Trim();
        }

        private static string GetStr(JsonElement el, string prop, string def = "")
        {
            if (el.ValueKind != JsonValueKind.Object) return def;
            if (el.TryGetProperty(prop, out var v))
            {
                if (v.ValueKind == JsonValueKind.String) return v.GetString() ?? def;
                if (v.ValueKind == JsonValueKind.Number) return v.ToString();
            }
            var camel = char.ToLowerInvariant(prop[0]) + prop.Substring(1);
            if (camel != prop && el.TryGetProperty(camel, out var v2))
            {
                if (v2.ValueKind == JsonValueKind.String) return v2.GetString() ?? def;
                if (v2.ValueKind == JsonValueKind.Number) return v2.ToString();
            }
            return def;
        }

        private static int GetInt(JsonElement el, string prop, int def = 0)
        {
            if (el.ValueKind != JsonValueKind.Object) return def;
            if (el.TryGetProperty(prop, out var v))
            {
                if (v.ValueKind == JsonValueKind.Number) return v.GetInt32();
                if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), out var n)) return n;
            }
            var camel = char.ToLowerInvariant(prop[0]) + prop.Substring(1);
            if (camel != prop && el.TryGetProperty(camel, out var v2))
            {
                if (v2.ValueKind == JsonValueKind.Number) return v2.GetInt32();
                if (v2.ValueKind == JsonValueKind.String && int.TryParse(v2.GetString(), out var n2)) return n2;
            }
            return def;
        }

        // ============================================================
        // Helpers · Normalizar estado
        // ============================================================
        private static string NormalizarEstado(string? estado)
        {
            if (string.IsNullOrWhiteSpace(estado)) return "OK";
            var e = estado.Trim().ToUpperInvariant();
            return e == "INC" ? "INC" : "OK";
        }

        // ============================================================
        // Helpers · Puntos y ubicaciones
        // ============================================================
        private static Dictionary<int, string> CargarNombresPuntos()
        {
            var dict = new Dictionary<int, string>();
            try
            {
                var db = new DatabaseService();
                var puntos = db.GetPuntosMuestreo() ?? new();
                foreach (var p in puntos)
                    dict[p.Id] = p.Nombre ?? "";
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[PPCL-PREVIEW] No se pudieron cargar puntos: {ex.Message}");
            }
            return dict;
        }

        private static string ResolverNombrePunto(int puntoId, Dictionary<int, string> nombresPuntos)
        {
            if (puntoId <= 0) return "⚠️ SIN PUNTO";
            if (nombresPuntos != null && nombresPuntos.TryGetValue(puntoId, out var nombre) && !string.IsNullOrWhiteSpace(nombre))
                return nombre;
            return $"Id {puntoId} (no encontrado)";
        }

        private static HashSet<string> CargarNombresUbicaciones()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var db = new DatabaseService();
                var ubicaciones = db.GetUbicaciones() ?? new();
                foreach (var u in ubicaciones)
                    if (!string.IsNullOrWhiteSpace(u.Nombre))
                        set.Add(u.Nombre.Trim());
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[PPCL-PREVIEW] No se pudieron cargar ubicaciones: {ex.Message}");
            }
            return set;
        }

        private static string MarcarPuntoRevisado(string puntoRevisado, HashSet<string> nombresUbicaciones)
        {
            if (string.IsNullOrWhiteSpace(puntoRevisado)) return "";
            var pr = puntoRevisado.Trim();
            if (nombresUbicaciones == null || nombresUbicaciones.Count == 0) return pr;
            if (nombresUbicaciones.Contains(pr)) return pr;
            return $"⚠️ {pr} (no registrada)";
        }
    }
}