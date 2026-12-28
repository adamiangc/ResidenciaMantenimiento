using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ResidenciaMantenimiento.Services
{
    /// <summary>
    /// Lee los TXT de C:\ProgramData\Residencia\ppcl_pendientes\,
    /// extrae el JSON entre @@JSON_START@@ y @@JSON_END@@,
    /// e impacta los datos en residencia_ppcl.db.
    /// Después mueve el archivo a ppcl_importados\.
    /// </summary>
    public class PpclImportService
    {
        public class ResultadoImport
        {
            public int TotalArchivos { get; set; }
            public int Importados { get; set; }
            public int Omitidos { get; set; }
            public List<string> Errores { get; set; } = new();
            public List<string> Detalles { get; set; } = new();

            public string Resumen =>
                $"📥 {Importados} importados · ⏭️ {Omitidos} omitidos · 📁 {TotalArchivos} encontrados";
        }

        private static string CarpetaPendientes => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Residencia", "ppcl_pendientes");

        private static string CarpetaImportados => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Residencia", "ppcl_importados");

        // ============================================================
        // API principal
        // ============================================================
        public ResultadoImport ImportarTodos()
        {
            var res = new ResultadoImport();

            try
            {
                Directory.CreateDirectory(CarpetaPendientes);
                Directory.CreateDirectory(CarpetaImportados);

                var archivos = Directory.GetFiles(CarpetaPendientes, "*.txt")
                    .OrderBy(f => File.GetLastWriteTime(f))
                    .ToList();

                res.TotalArchivos = archivos.Count;

                if (archivos.Count == 0)
                {
                    res.Detalles.Add("No hay archivos pendientes en ppcl_pendientes\\");
                    return res;
                }

                foreach (var ruta in archivos)
                {
                    var nombreArchivo = Path.GetFileName(ruta);
                    try
                    {
                        var texto = File.ReadAllText(ruta, Encoding.UTF8);
                        var jsonDoc = ExtraerJson(texto);

                        if (jsonDoc == null)
                        {
                            res.Omitidos++;
                            res.Errores.Add($"{nombreArchivo}: sin @@JSON_START@@/@@JSON_END@@");
                            continue;
                        }

                        using (jsonDoc)
                        {
                            bool ok = ImportarJson(jsonDoc, nombreArchivo, res);
                            if (ok)
                            {
                                res.Importados++;
                                MoverAImportados(ruta);
                            }
                            else
                            {
                                res.Omitidos++;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        res.Omitidos++;
                        res.Errores.Add($"{nombreArchivo}: {ex.Message}");
                        RotatingFileLogger.Instance.Error($"[PPCL-IMPORT] Error {nombreArchivo}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                res.Errores.Add($"Error general: {ex.Message}");
                RotatingFileLogger.Instance.Error($"[PPCL-IMPORT] Error general: {ex.Message}");
            }

            return res;
        }

        // ============================================================
        // Extraer el JSON del TXT
        // ============================================================
        private static JsonDocument? ExtraerJson(string texto)
        {
            const string start = "@@JSON_START@@";
            const string end = "@@JSON_END@@";

            int i = texto.IndexOf(start, StringComparison.Ordinal);
            if (i < 0) return null;
            i += start.Length;

            int j = texto.IndexOf(end, i, StringComparison.Ordinal);
            if (j < 0) return null;

            var json = texto.Substring(i, j - i).Trim();
            if (string.IsNullOrWhiteSpace(json)) return null;

            try { return JsonDocument.Parse(json); }
            catch { return null; }
        }

        // ============================================================
        // Importar el JSON en la BD PPCL
        // ============================================================
        private bool ImportarJson(JsonDocument doc, string nombreArchivo, ResultadoImport res)
        {
            var root = doc.RootElement;

            if (!root.TryGetProperty("datos", out var datos) || datos.ValueKind != JsonValueKind.Object)
            {
                res.Errores.Add($"{nombreArchivo}: falta 'datos'");
                return false;
            }

            // ── Mes (prioridad: meta.mes → datos.mes) ──
            string mes = "";
            if (root.TryGetProperty("meta", out var meta) &&
                meta.TryGetProperty("mes", out var m1))
                mes = m1.GetString()?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(mes) &&
                datos.TryGetProperty("mes", out var m2))
                mes = m2.GetString()?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(mes))
            {
                res.Errores.Add($"{nombreArchivo}: sin mes en meta.mes ni datos.mes");
                return false;
            }

            var ppclDb = new PpclDatabaseService();
            var det = new List<string>();

            // ── TABLA 1 · Puntos Terminales ──
            if (datos.TryGetProperty("tabla1", out var t1) && t1.ValueKind == JsonValueKind.Array)
            {
                var lista = new List<PpclPuntoTerminal>();
                foreach (var it in t1.EnumerateArray())
                {
                    var puntoId = GetInt(it, "puntoId");
                    var fecha = GetStr(it, "fecha");
                    var tFria = GetStr(it, "tFria");
                    var tCal = GetStr(it, "tCal");
                    var cloro = GetStr(it, "cloro");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var observaciones = GetStr(it, "observaciones");
                    var firma = GetStr(it, "firma");

                    // Ignorar filas completamente vacías (salvo si tienen INC)
                    bool tieneDatos = puntoId > 0
                                   || !string.IsNullOrWhiteSpace(fecha)
                                   || !string.IsNullOrWhiteSpace(tFria)
                                   || !string.IsNullOrWhiteSpace(tCal)
                                   || !string.IsNullOrWhiteSpace(cloro)
                                   || !string.IsNullOrWhiteSpace(observaciones)
                                   || !string.IsNullOrWhiteSpace(firma);

                    if (!tieneDatos && estado != "INC") continue;

                    lista.Add(new PpclPuntoTerminal
                    {
                        PuntoMuestreoId = puntoId,
                        Fecha = fecha,
                        TFria = tFria,
                        TCal = tCal,
                        Cloro = cloro,
                        Estado = estado,
                        Observaciones = observaciones,
                        Firma = firma
                    });
                }
                ppclDb.GuardarPuntosTerminales(lista, mes);
                det.Add($"T1:{lista.Count}");
            }

            // ── TABLA 2 · Apertura Semanal ──
            if (datos.TryGetProperty("tabla2", out var t2) &&
                t2.ValueKind == JsonValueKind.Object &&
                t2.TryGetProperty("filas", out var f2) && f2.ValueKind == JsonValueKind.Array)
            {
                var lista = new List<PpclAperturaSemanal>();
                foreach (var it in f2.EnumerateArray())
                {
                    var semana = GetStr(it, "semana");
                    var fecha = GetStr(it, "fecha");
                    var observaciones = GetStr(it, "observaciones");
                    var medidas = GetStr(it, "medidas");
                    var puntosAbiertos = GetStr(it, "puntosAbiertos");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var firma = GetStr(it, "firma");

                    bool tieneDatos = !string.IsNullOrWhiteSpace(fecha)
                                   || !string.IsNullOrWhiteSpace(observaciones)
                                   || !string.IsNullOrWhiteSpace(medidas)
                                   || !string.IsNullOrWhiteSpace(puntosAbiertos)
                                   || !string.IsNullOrWhiteSpace(firma);

                    if (!tieneDatos && estado != "INC") continue;

                    lista.Add(new PpclAperturaSemanal
                    {
                        Semana = semana,
                        Fecha = fecha,
                        Observaciones = observaciones,
                        Medidas = medidas,
                        PuntosAbiertos = puntosAbiertos,
                        Estado = estado,
                        Firma = firma
                    });
                }
                ppclDb.GuardarAperturaSemanal(lista, mes);
                det.Add($"T2:{lista.Count}");
            }

            // ── TABLA 3 · Purga Acumulador ──
            if (datos.TryGetProperty("tabla3", out var t3) &&
                t3.ValueKind == JsonValueKind.Object &&
                t3.TryGetProperty("filas", out var f3) && f3.ValueKind == JsonValueKind.Array)
            {
                var lista = new List<PpclPurgaAcumulador>();
                foreach (var it in f3.EnumerateArray())
                {
                    var semana = GetStr(it, "semana");
                    var fecha = GetStr(it, "fecha");
                    var observaciones = GetStr(it, "observaciones");
                    var medidas = GetStr(it, "medidas");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var firma = GetStr(it, "firma");

                    bool tieneDatos = !string.IsNullOrWhiteSpace(fecha)
                                   || !string.IsNullOrWhiteSpace(observaciones)
                                   || !string.IsNullOrWhiteSpace(medidas)
                                   || !string.IsNullOrWhiteSpace(firma);

                    if (!tieneDatos && estado != "INC") continue;

                    lista.Add(new PpclPurgaAcumulador
                    {
                        Semana = semana,
                        Fecha = fecha,
                        Observaciones = observaciones,
                        Medidas = medidas,
                        Estado = estado,
                        Firma = firma
                    });
                }
                ppclDb.GuardarPurgaAcumulador(lista, mes);
                det.Add($"T3:{lista.Count}");
            }

            // ── TABLA 4 · Turbidez ──
            if (datos.TryGetProperty("tabla4", out var t4) &&
                t4.ValueKind == JsonValueKind.Object &&
                t4.TryGetProperty("filas", out var f4) && f4.ValueKind == JsonValueKind.Array)
            {
                var lista = new List<PpclTurbidez>();
                foreach (var it in f4.EnumerateArray())
                {
                    var semana = GetStr(it, "semana");
                    var fecha = GetStr(it, "fecha");
                    var turbidezFria = GetStr(it, "turbidezFria");
                    var turbidezCal = GetStr(it, "turbidezCal");
                    var puntoRevisado = GetStr(it, "puntoRevisado");
                    var medidas = GetStr(it, "medidas");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var firma = GetStr(it, "firma");

                    bool tieneDatos = !string.IsNullOrWhiteSpace(fecha)
                                   || !string.IsNullOrWhiteSpace(turbidezFria)
                                   || !string.IsNullOrWhiteSpace(turbidezCal)
                                   || !string.IsNullOrWhiteSpace(puntoRevisado)
                                   || !string.IsNullOrWhiteSpace(medidas)
                                   || !string.IsNullOrWhiteSpace(firma);

                    if (!tieneDatos && estado != "INC") continue;

                    lista.Add(new PpclTurbidez
                    {
                        Semana = semana,
                        Fecha = fecha,
                        TurbidezFria = turbidezFria,
                        TurbidezCal = turbidezCal,
                        PuntoRevisado = puntoRevisado,
                        Medidas = medidas,
                        Estado = estado,
                        Firma = firma
                    });
                }
                ppclDb.GuardarTurbidez(lista, mes);
                det.Add($"T4:{lista.Count}");
            }

            // ── TABLA 5 · Cloro/pH ──
            if (datos.TryGetProperty("tabla5", out var t5) && t5.ValueKind == JsonValueKind.Array)
            {
                var lista = new List<PpclCloroPh>();
                foreach (var it in t5.EnumerateArray())
                {
                    var fecha = GetStr(it, "fecha");
                    var cloro = GetStr(it, "cloro");
                    var ph = GetStr(it, "ph");
                    var puntoRevisado = GetStr(it, "puntoRevisado");
                    var medidas = GetStr(it, "medidas");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var firma = GetStr(it, "firma");

                    bool tieneDatos = !string.IsNullOrWhiteSpace(fecha)
                                   || !string.IsNullOrWhiteSpace(cloro)
                                   || !string.IsNullOrWhiteSpace(ph)
                                   || !string.IsNullOrWhiteSpace(puntoRevisado)
                                   || !string.IsNullOrWhiteSpace(medidas)
                                   || !string.IsNullOrWhiteSpace(firma);

                    if (!tieneDatos && estado != "INC") continue;

                    lista.Add(new PpclCloroPh
                    {
                        Fecha = fecha,
                        Cloro = cloro,
                        Ph = ph,
                        PuntoRevisado = puntoRevisado,
                        Medidas = medidas,
                        Estado = estado,
                        Firma = firma
                    });
                }
                ppclDb.GuardarCloroPh(lista, mes);
                det.Add($"T5:{lista.Count}");
            }

            // ── TABLA 6 · Purga Mensual ──
            if (datos.TryGetProperty("tabla6", out var t6) &&
                t6.ValueKind == JsonValueKind.Object &&
                t6.TryGetProperty("filas", out var f6) && f6.ValueKind == JsonValueKind.Array)
            {
                var lista = new List<PpclPurgaMensual>();
                foreach (var it in f6.EnumerateArray())
                {
                    var fecha = GetStr(it, "fecha");
                    var observaciones = GetStr(it, "observaciones");
                    var medidas = GetStr(it, "medidas");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var firma = GetStr(it, "firma");

                    bool tieneDatos = !string.IsNullOrWhiteSpace(fecha)
                                   || !string.IsNullOrWhiteSpace(observaciones)
                                   || !string.IsNullOrWhiteSpace(medidas)
                                   || !string.IsNullOrWhiteSpace(firma);

                    if (!tieneDatos && estado != "INC") continue;

                    lista.Add(new PpclPurgaMensual
                    {
                        Fecha = fecha,
                        Observaciones = observaciones,
                        Medidas = medidas,
                        Estado = estado,
                        Firma = firma
                    });
                }
                ppclDb.GuardarPurgaMensual(lista, mes);
                det.Add($"T6:{lista.Count}");
            }

            // ── TABLA 7 · Depósitos AFCH ──
            if (datos.TryGetProperty("tabla7", out var t7) &&
                t7.ValueKind == JsonValueKind.Object &&
                t7.TryGetProperty("filas", out var f7) && f7.ValueKind == JsonValueKind.Array)
            {
                var lista = new List<PpclDepositoAfch>();
                foreach (var it in f7.EnumerateArray())
                {
                    var semana = GetStr(it, "semana");
                    var fecha = GetStr(it, "fecha");
                    var temperatura = GetStr(it, "temperatura");
                    var deposito = GetStr(it, "deposito");
                    var medidas = GetStr(it, "medidas");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var firma = GetStr(it, "firma");

                    bool tieneDatos = !string.IsNullOrWhiteSpace(fecha)
                                   || !string.IsNullOrWhiteSpace(temperatura)
                                   || !string.IsNullOrWhiteSpace(deposito)
                                   || !string.IsNullOrWhiteSpace(medidas)
                                   || !string.IsNullOrWhiteSpace(firma);

                    if (!tieneDatos && estado != "INC") continue;

                    lista.Add(new PpclDepositoAfch
                    {
                        Semana = semana,
                        Fecha = fecha,
                        Temperatura = temperatura,
                        Deposito = deposito,
                        Medidas = medidas,
                        Estado = estado,
                        Firma = firma
                    });
                }
                ppclDb.GuardarDepositosAfch(lista, mes);
                det.Add($"T7:{lista.Count}");
            }

            // ── TABLA 8 · Acumulador / Retorno ──
            if (datos.TryGetProperty("tabla8", out var t8) && t8.ValueKind == JsonValueKind.Array)
            {
                var lista = new List<PpclAcumuladorRetorno>();
                foreach (var it in t8.EnumerateArray())
                {
                    var fecha = GetStr(it, "fecha");
                    var acumulador = GetStr(it, "acumulador");
                    var retorno = GetStr(it, "retorno");
                    var medidas = GetStr(it, "medidas");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var firma = GetStr(it, "firma");

                    bool tieneDatos = !string.IsNullOrWhiteSpace(fecha)
                                   || !string.IsNullOrWhiteSpace(acumulador)
                                   || !string.IsNullOrWhiteSpace(retorno)
                                   || !string.IsNullOrWhiteSpace(medidas)
                                   || !string.IsNullOrWhiteSpace(firma);

                    if (!tieneDatos && estado != "INC") continue;

                    lista.Add(new PpclAcumuladorRetorno
                    {
                        Fecha = fecha,
                        Acumulador = acumulador,
                        Retorno = retorno,
                        Medidas = medidas,
                        Estado = estado,
                        Firma = firma
                    });
                }
                ppclDb.GuardarAcumuladorRetorno(lista, mes);
                det.Add($"T8:{lista.Count}");
            }

            // ── TABLA 9 · Incendios ──
            if (datos.TryGetProperty("tabla9", out var t9) &&
                t9.ValueKind == JsonValueKind.Object &&
                t9.TryGetProperty("filas", out var f9) && f9.ValueKind == JsonValueKind.Array)
            {
                var lista = new List<PpclIncendios>();
                foreach (var it in f9.EnumerateArray())
                {
                    var fecha = GetStr(it, "fecha");
                    var temperatura = GetStr(it, "temperatura");
                    var cloro = GetStr(it, "cloro");
                    var ph = GetStr(it, "ph");
                    var medidas = GetStr(it, "medidas");
                    var estado = NormalizarEstado(GetStr(it, "estado"));
                    var firma = GetStr(it, "firma");

                    bool tieneDatos = !string.IsNullOrWhiteSpace(fecha)
                                   || !string.IsNullOrWhiteSpace(temperatura)
                                   || !string.IsNullOrWhiteSpace(cloro)
                                   || !string.IsNullOrWhiteSpace(ph)
                                   || !string.IsNullOrWhiteSpace(medidas)
                                   || !string.IsNullOrWhiteSpace(firma);

                    if (!tieneDatos && estado != "INC") continue;

                    lista.Add(new PpclIncendios
                    {
                        Fecha = fecha,
                        Temperatura = temperatura,
                        Cloro = cloro,
                        Ph = ph,
                        Medidas = medidas,
                        Estado = estado,
                        Firma = firma
                    });
                }
                ppclDb.GuardarIncendios(lista, mes);
                det.Add($"T9:{lista.Count}");
            }

            RotatingFileLogger.Instance.Info(
                $"[PPCL-IMPORT] {nombreArchivo} → mes '{mes}': {string.Join(", ", det)}");
            res.Detalles.Add($"{nombreArchivo}: {string.Join(", ", det)}");

            return true;
        }

        // ============================================================
        // Mover archivo importado a ppcl_importados\
        // ============================================================
        private static void MoverAImportados(string rutaOrigen)
        {
            try
            {
                var nombre = Path.GetFileName(rutaOrigen);
                var destino = Path.Combine(CarpetaImportados, nombre);

                if (File.Exists(destino))
                {
                    var sinExt = Path.GetFileNameWithoutExtension(nombre);
                    var ext = Path.GetExtension(nombre);
                    destino = Path.Combine(CarpetaImportados,
                        $"{sinExt}_{DateTime.Now:HHmmssfff}{ext}");
                }

                File.Move(rutaOrigen, destino);
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error(
                    $"[PPCL-IMPORT] No se pudo mover {rutaOrigen}: {ex.Message}");
            }
        }

        // ============================================================
        // Helpers
        // ============================================================
        private static string NormalizarEstado(string? estado)
        {
            if (string.IsNullOrWhiteSpace(estado)) return "OK";
            var e = estado.Trim().ToUpperInvariant();
            return e == "INC" ? "INC" : "OK";
        }

        private static string GetStr(JsonElement el, string name, string def = "")
        {
            if (el.ValueKind != JsonValueKind.Object) return def;
            if (el.TryGetProperty(name, out var v))
            {
                if (v.ValueKind == JsonValueKind.String) return v.GetString() ?? def;
                if (v.ValueKind == JsonValueKind.Number) return v.ToString();
                if (v.ValueKind == JsonValueKind.True) return "true";
                if (v.ValueKind == JsonValueKind.False) return "false";
            }
            var camel = char.ToLowerInvariant(name[0]) + name.Substring(1);
            if (camel != name && el.TryGetProperty(camel, out var v2))
            {
                if (v2.ValueKind == JsonValueKind.String) return v2.GetString() ?? def;
                if (v2.ValueKind == JsonValueKind.Number) return v2.ToString();
            }
            return def;
        }

        private static int GetInt(JsonElement el, string name, int def = 0)
        {
            if (el.ValueKind != JsonValueKind.Object) return def;
            if (el.TryGetProperty(name, out var v))
            {
                if (v.ValueKind == JsonValueKind.Number) return v.GetInt32();
                if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), out var n)) return n;
            }
            var camel = char.ToLowerInvariant(name[0]) + name.Substring(1);
            if (camel != name && el.TryGetProperty(camel, out var v2))
            {
                if (v2.ValueKind == JsonValueKind.Number) return v2.GetInt32();
                if (v2.ValueKind == JsonValueKind.String && int.TryParse(v2.GetString(), out var n2)) return n2;
            }
            return def;
        }
    }
}