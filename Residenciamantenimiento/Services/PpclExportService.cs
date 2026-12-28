using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ResidenciaMantenimiento.Services
{
    /// <summary>
    /// Genera un TXT con el PPCL del mes actual en el mismo formato que el móvil,
    /// y lo deja en C:\ProgramData\Residencia\ppcl_para_movil\.
    /// El móvil lo descargará y lo procesará con su procesarArchivoPPCL().
    /// </summary>
    public class PpclExportService
    {
        public class ResultadoExport
        {
            public bool Ok { get; set; }
            public string NombreArchivo { get; set; } = "";
            public string RutaCompleta { get; set; } = "";
            public string Mes { get; set; } = "";
            public int Bytes { get; set; }
            public int ArchivosBorrados { get; set; }
            public List<string> Detalles { get; set; } = new();
            public string? Error { get; set; }
        }

        private static string CarpetaParaMovil => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Residencia", "ppcl_para_movil");

        // ============================================================
        // API principal
        // ============================================================
        public ResultadoExport ExportarMes(string mes,
                                           string operario = "",
                                           string firmaResponsable = "")
        {
            var res = new ResultadoExport { Mes = mes };

            try
            {
                if (string.IsNullOrWhiteSpace(mes))
                {
                    res.Error = "Mes vacío";
                    return res;
                }

                Directory.CreateDirectory(CarpetaParaMovil);

                // 1. Leer de la BD (reutiliza PpclDatabaseService)
                var ppclDb = new PpclDatabaseService();

                var t1 = ppclDb.GetPpclPuntosTerminales(mes);
                var t2 = ppclDb.GetAperturaSemanal(mes);
                var t3 = ppclDb.GetPurgaAcumulador(mes);
                var t4 = ppclDb.GetTurbidez(mes);
                var t5 = ppclDb.GetCloroPh(mes);
                var t6 = ppclDb.GetPurgaMensual(mes);
                var t7 = ppclDb.GetDepositosAfch(mes);
                var t8 = ppclDb.GetAcumuladorRetorno(mes);
                var t9 = ppclDb.GetIncendios(mes);

                res.Detalles.Add($"T1:{t1.Count}");
                res.Detalles.Add($"T2:{t2.Count}");
                res.Detalles.Add($"T3:{t3.Count}");
                res.Detalles.Add($"T4:{t4.Count}");
                res.Detalles.Add($"T5:{t5.Count}");
                res.Detalles.Add($"T6:{t6.Count}");
                res.Detalles.Add($"T7:{t7.Count}");
                res.Detalles.Add($"T8:{t8.Count}");
                res.Detalles.Add($"T9:{t9.Count}");

                // 2. Construir el JSON con el shape que espera el móvil
                var jsonDatos = ConstruirJsonParaMovil(
                    mes, operario, firmaResponsable,
                    t1, t2, t3, t4, t5, t6, t7, t8, t9);

                // 3. Construir el TXT completo
                var texto = ConstruirTxtCompleto(mes, operario, firmaResponsable,
                                                 jsonDatos, res.Detalles);

                // 4. Escribir el archivo
                var nombreMes = SanearNombreArchivo(mes);
                var nombre = $"PPCL_{nombreMes}_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
                var ruta = Path.Combine(CarpetaParaMovil, nombre);

                File.WriteAllText(ruta, texto, new UTF8Encoding(false));

                res.Ok = true;
                res.NombreArchivo = nombre;
                res.RutaCompleta = ruta;
                res.Bytes = Encoding.UTF8.GetByteCount(texto);

                // 5. Borrar exportaciones anteriores del MISMO mes
                res.ArchivosBorrados = BorrarAnterioresDelMes(nombreMes, nombre);

                RotatingFileLogger.Instance.Info(
                    $"[PPCL-EXPORT] Mes '{mes}' → {nombre} ({res.Bytes} bytes, {string.Join(", ", res.Detalles)})");
            }
            catch (Exception ex)
            {
                res.Error = ex.Message;
                RotatingFileLogger.Instance.Error($"[PPCL-EXPORT] Error: {ex.Message}");
            }

            return res;
        }

        // ============================================================
        // JSON para el móvil
        // ============================================================
        private static string ConstruirJsonParaMovil(
            string mes, string operario, string firmaResponsable,
            List<PpclPuntoTerminal> t1,
            List<PpclAperturaSemanal> t2,
            List<PpclPurgaAcumulador> t3,
            List<PpclTurbidez> t4,
            List<PpclCloroPh> t5,
            List<PpclPurgaMensual> t6,
            List<PpclDepositoAfch> t7,
            List<PpclAcumuladorRetorno> t8,
            List<PpclIncendios> t9)
        {
            // ── datos.tabla1 … tabla9 en el shape del móvil ──
            var tabla1 = new JsonArray();
            foreach (var p in t1)
            {
                tabla1.Add(new JsonObject
                {
                    ["puntoId"] = p.PuntoMuestreoId,
                    ["fecha"] = NormalizarFechaISO(p.Fecha),
                    ["tFria"] = p.TFria ?? "",
                    ["tCal"] = p.TCal ?? "",
                    ["cloro"] = p.Cloro ?? "",
                    ["estado"] = SanearEstado(p.Estado),
                    ["observaciones"] = p.Observaciones ?? "",
                    ["firma"] = p.Firma ?? ""
                });
            }

            var tabla2 = new JsonObject
            {
                ["filas"] = new JsonArray(t2.Select(x => (JsonNode)new JsonObject
                {
                    ["semana"] = x.Semana ?? "",
                    ["fecha"] = NormalizarFechaISO(x.Fecha),
                    ["observaciones"] = x.Observaciones ?? "",
                    ["medidas"] = x.Medidas ?? "",
                    ["puntosAbiertos"] = x.PuntosAbiertos ?? "",
                    ["firma"] = x.Firma ?? ""
                }).ToArray())
            };

            var tabla3 = new JsonObject
            {
                ["filas"] = new JsonArray(t3.Select(x => (JsonNode)new JsonObject
                {
                    ["semana"] = x.Semana ?? "",
                    ["fecha"] = NormalizarFechaISO(x.Fecha),
                    ["observaciones"] = x.Observaciones ?? "",
                    ["medidas"] = x.Medidas ?? "",
                    ["firma"] = x.Firma ?? ""
                }).ToArray())
            };

            var tabla4 = new JsonObject
            {
                ["filas"] = new JsonArray(t4.Select(x => (JsonNode)new JsonObject
                {
                    ["semana"] = x.Semana ?? "",
                    ["fecha"] = NormalizarFechaISO(x.Fecha),
                    ["turbidezFria"] = x.TurbidezFria ?? "",
                    ["turbidezCal"] = x.TurbidezCal ?? "",
                    ["puntoRevisado"] = x.PuntoRevisado ?? "",
                    ["medidas"] = x.Medidas ?? "",
                    ["firma"] = x.Firma ?? ""
                }).ToArray())
            };

            var tabla5 = new JsonArray();
            foreach (var x in t5)
            {
                tabla5.Add(new JsonObject
                {
                    ["fecha"] = NormalizarFechaISO(x.Fecha),
                    ["cloro"] = x.Cloro ?? "",
                    ["ph"] = x.Ph ?? "",
                    ["puntoRevisado"] = x.PuntoRevisado ?? "",
                    ["medidas"] = x.Medidas ?? "",
                    ["firma"] = x.Firma ?? ""
                });
            }

            var tabla6 = new JsonObject
            {
                ["filas"] = new JsonArray(t6.Select(x => (JsonNode)new JsonObject
                {
                    ["fecha"] = NormalizarFechaISO(x.Fecha),
                    ["observaciones"] = x.Observaciones ?? "",
                    ["medidas"] = x.Medidas ?? "",
                    ["firma"] = x.Firma ?? ""
                }).ToArray())
            };

            var tabla7 = new JsonObject
            {
                ["filas"] = new JsonArray(t7.Select(x => (JsonNode)new JsonObject
                {
                    ["semana"] = x.Semana ?? "",
                    ["fecha"] = NormalizarFechaISO(x.Fecha),
                    ["temperatura"] = x.Temperatura ?? "",
                    ["deposito"] = x.Deposito ?? "",
                    ["medidas"] = x.Medidas ?? "",
                    ["firma"] = x.Firma ?? ""
                }).ToArray())
            };

            var tabla8 = new JsonArray();
            foreach (var x in t8)
            {
                tabla8.Add(new JsonObject
                {
                    ["fecha"] = NormalizarFechaISO(x.Fecha),
                    ["acumulador"] = x.Acumulador ?? "",
                    ["retorno"] = x.Retorno ?? "",
                    ["medidas"] = x.Medidas ?? "",
                    ["firma"] = x.Firma ?? ""
                });
            }

            var tabla9 = new JsonObject
            {
                ["filas"] = new JsonArray(t9.Select(x => (JsonNode)new JsonObject
                {
                    ["fecha"] = NormalizarFechaISO(x.Fecha),
                    ["temperatura"] = x.Temperatura ?? "",
                    ["cloro"] = x.Cloro ?? "",
                    ["ph"] = x.Ph ?? "",
                    ["medidas"] = x.Medidas ?? "",
                    ["firma"] = x.Firma ?? ""
                }).ToArray())
            };

            var datos = new JsonObject
            {
                ["mes"] = mes,
                ["operario"] = operario ?? "",
                ["firmaResponsable"] = firmaResponsable ?? "",
                ["tabla1"] = tabla1,
                ["tabla2"] = tabla2,
                ["tabla3"] = tabla3,
                ["tabla4"] = tabla4,
                ["tabla5"] = tabla5,
                ["tabla6"] = tabla6,
                ["tabla7"] = tabla7,
                ["tabla8"] = tabla8,
                ["tabla9"] = tabla9
            };

            var meta = new JsonObject
            {
                ["app"] = "PPCL",
                ["version"] = "1.0",
                ["origen"] = "PC",
                ["mes"] = mes,
                ["operario"] = operario ?? "",
                ["firmaResponsable"] = firmaResponsable ?? "",
                ["fecha"] = DateTime.Now.ToString("O")
            };

            var root = new JsonObject
            {
                ["meta"] = meta,
                ["datos"] = datos
            };

            var opts = new JsonSerializerOptions { WriteIndented = false };
            return root.ToJsonString(opts);
        }

        // ============================================================
        // TXT completo (cabecera + JSON embebido)
        // ============================================================
        private static string ConstruirTxtCompleto(
            string mes, string operario, string firmaResponsable,
            string jsonDatos, List<string> detalles)
        {
            const string L = "════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════";
            const string l = "────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────";

            var ahora = DateTime.Now;
            var fechaGen = $"{ahora:dd/MM/yyyy HH:mm}";

            var sb = new StringBuilder();
            sb.AppendLine(L);
            sb.AppendLine("              REGISTROS PPCL - EXPORTADO DESDE EL PC");
            sb.AppendLine("              Residencia \"Virgen de las Nieves\"");
            sb.AppendLine(L);
            sb.AppendLine();
            sb.AppendLine($"📅 MES:                {mes}");
            sb.AppendLine($"👷 OPERARIO:           {(string.IsNullOrWhiteSpace(operario) ? "-" : operario)}");
            sb.AppendLine($"✍️  FIRMA RESPONSABLE: {(string.IsNullOrWhiteSpace(firmaResponsable) ? "-" : firmaResponsable)}");
            sb.AppendLine($"📆 Generado:           {fechaGen}");
            sb.AppendLine();
            sb.AppendLine($"{l}");
            sb.AppendLine("📊 RESUMEN DE FILAS EXPORTADAS:");
            foreach (var d in detalles)
                sb.AppendLine($"   · {d}");
            sb.AppendLine();
            sb.AppendLine($"{l}");
            sb.AppendLine("Este archivo ha sido generado por el PC para enviar los datos");
            sb.AppendLine("del PPCL al móvil. NO MODIFICAR el bloque inferior.");
            sb.AppendLine($"{l}");
            sb.AppendLine();
            sb.AppendLine(L);
            sb.AppendLine("=== DATOS PARA IMPORTAR (no modificar) ===");
            sb.AppendLine("@@JSON_START@@");
            sb.AppendLine(jsonDatos);
            sb.AppendLine("@@JSON_END@@");
            sb.AppendLine(L);

            return sb.ToString();
        }

        // ============================================================
        // Helpers
        // ============================================================
        private static int BorrarAnterioresDelMes(string nombreMesSinExt, string archivoActual)
        {
            int borrados = 0;
            try
            {
                var patron = $"PPCL_{nombreMesSinExt}_*.txt";
                var anteriores = Directory.GetFiles(CarpetaParaMovil, patron)
                    .Where(f => !string.Equals(Path.GetFileName(f), archivoActual,
                                               StringComparison.OrdinalIgnoreCase))
                    .ToList();

                foreach (var f in anteriores)
                {
                    try { File.Delete(f); borrados++; } catch { }
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[PPCL-EXPORT] Error borrando anteriores: {ex.Message}");
            }
            return borrados;
        }

        private static string NormalizarFechaISO(string? fecha)
        {
            if (string.IsNullOrWhiteSpace(fecha)) return "";

            var s = fecha.Trim();

            // Ya viene en ISO (yyyy-MM-dd)
            if (s.Length >= 10 && s[4] == '-' && s[7] == '-') return s.Substring(0, 10);

            // Intentar parsear formatos comunes
            string[] formatos = {
                "dd/MM/yyyy", "d/M/yyyy",
                "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm:ss",
                "dd-MM-yyyy", "d-M-yyyy"
            };
            if (DateTime.TryParseExact(s, formatos,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var dt))
                return dt.ToString("yyyy-MM-dd");

            if (DateTime.TryParse(s,
                    System.Globalization.CultureInfo.GetCultureInfo("es-ES"),
                    System.Globalization.DateTimeStyles.None, out var dt2))
                return dt2.ToString("yyyy-MM-dd");

            // No se pudo parsear → devolver tal cual
            return s;
        }

        private static string SanearNombreArchivo(string s)
        {
            var invalidos = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (var c in s)
                sb.Append(invalidos.Contains(c) ? '_' : c);
            var limpio = sb.ToString().Replace(' ', '_').Trim('_');
            return string.IsNullOrWhiteSpace(limpio) ? "sin_mes" : limpio;
        }

        private static string SanearEstado(string? estado)
        {
            if (string.IsNullOrWhiteSpace(estado)) return "OK";

            var s = estado.Trim();

            // Detectar "System.Windows.Controls.ComboBoxItem: ✅ OK" y similares
            if (s.Contains("ComboBoxItem", StringComparison.OrdinalIgnoreCase))
            {
                var idx = s.LastIndexOf(':');
                if (idx >= 0 && idx + 1 < s.Length)
                    s = s.Substring(idx + 1).Trim();
            }

            // Quitar emojis
            s = s.Replace("✅", "").Replace("❌", "").Trim();

            if (s.Equals("OK", StringComparison.OrdinalIgnoreCase)) return "OK";
            if (s.Equals("INC", StringComparison.OrdinalIgnoreCase)) return "INC";

            return string.IsNullOrWhiteSpace(s) ? "OK" : s;
        }


    }
}