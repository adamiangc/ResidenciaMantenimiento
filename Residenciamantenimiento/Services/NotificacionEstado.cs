using System;
using System.IO;
using System.Text.Json;

namespace ResidenciaMantenimiento.Services
{
    public static class NotificacionEstado
    {
        private static readonly string _rutaArchivo =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "notif_notas_estado.json");

        private class EstadoData
        {
            public DateTime? PausadaHasta { get; set; }
            public DateTime? SilenciadaHasta { get; set; }
        }

        private static EstadoData _data = Cargar();

        private static EstadoData Cargar()
        {
            try
            {
                RotatingFileLogger.Instance.Info($"[NOTIF-ESTADO] Ruta JSON: {_rutaArchivo}");

                if (File.Exists(_rutaArchivo))
                {
                    var json = File.ReadAllText(_rutaArchivo);
                    var data = JsonSerializer.Deserialize<EstadoData>(json) ?? new EstadoData();
                    RotatingFileLogger.Instance.Info(
                        $"[NOTIF-ESTADO] Cargado · Pausada: {data.PausadaHasta} · Silenciada: {data.SilenciadaHasta}");
                    return data;
                }
                else
                {
                    RotatingFileLogger.Instance.Info("[NOTIF-ESTADO] Archivo NO existe todavía");
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[NOTIF-ESTADO] Error cargando: {ex.Message}");
            }
            return new EstadoData();
        }

        private static void Guardar()
        {
            try
            {
                var json = JsonSerializer.Serialize(_data,
                    new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_rutaArchivo, json);
                RotatingFileLogger.Instance.Info(
                    $"[NOTIF-ESTADO] ✅ Guardado en {_rutaArchivo}");
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error(
                    $"[NOTIF-ESTADO] ❌ Error guardando: {ex.Message}");
            }
        }

        public static bool PuedeNotificarNotas()
        {
            var ahora = DateTime.Now;

            if (_data.PausadaHasta.HasValue && ahora < _data.PausadaHasta.Value)
                return false;

            if (_data.SilenciadaHasta.HasValue && ahora < _data.SilenciadaHasta.Value)
                return false;

            return true;
        }

        public static string EstadoNotasTexto()
        {
            var ahora = DateTime.Now;

            if (_data.PausadaHasta.HasValue && ahora < _data.PausadaHasta.Value)
            {
                var r = _data.PausadaHasta.Value - ahora;
                if (r.TotalHours >= 1)
                    return $"⏸️ Notas pausadas ({(int)r.TotalHours}h {r.Minutes}m)";
                return $"⏸️ Notas pausadas ({(int)r.TotalMinutes}m)";
            }

            if (_data.SilenciadaHasta.HasValue && ahora < _data.SilenciadaHasta.Value)
            {
                var r = _data.SilenciadaHasta.Value - ahora;
                if (r.TotalHours >= 1)
                    return $"🔕 Notas silenciadas ({(int)r.TotalHours}h {r.Minutes}m)";
                return $"🔕 Notas silenciadas ({(int)r.TotalMinutes}m)";
            }

            return "🔔 Notificaciones de notas activas";
        }

        public static void PausarNotas(TimeSpan duracion)
        {
            if (duracion <= TimeSpan.Zero) return;
            if (duracion > TimeSpan.FromDays(30)) duracion = TimeSpan.FromDays(30);

            _data.PausadaHasta = DateTime.Now.Add(duracion);
            _data.SilenciadaHasta = null;
            Guardar();

            RotatingFileLogger.Instance.Info(
                $"[NOTIF-NOTAS] Pausadas {FormatearDuracion(duracion)} " +
                $"hasta {_data.PausadaHasta:dd/MM/yyyy HH:mm:ss}");
        }

        public static void SilenciarNotasHastaManana()
        {
            _data.SilenciadaHasta = DateTime.Today.AddDays(1).AddHours(7);
            _data.PausadaHasta = null;
            Guardar();

            RotatingFileLogger.Instance.Info(
                $"[NOTIF-NOTAS] Silenciadas hasta {_data.SilenciadaHasta:dd/MM/yyyy HH:mm}");
        }

        public static void ReanudarNotas()
        {
            _data.PausadaHasta = null;
            _data.SilenciadaHasta = null;
            Guardar();

            RotatingFileLogger.Instance.Info("[NOTIF-NOTAS] Reanudadas");
        }

        private static string FormatearDuracion(TimeSpan d)
        {
            if (d.TotalMinutes < 60)
                return $"{(int)d.TotalMinutes} min";
            if (d.TotalHours < 24)
                return $"{(int)d.TotalHours}h {d.Minutes}m";
            return $"{(int)d.TotalDays}d {d.Hours}h";
        }
    }
}