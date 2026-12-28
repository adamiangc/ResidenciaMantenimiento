using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;

namespace ResidenciaMantenimiento.Services
{
    public class RotatingFileLogger
    {
        private static readonly Lazy<RotatingFileLogger> _instance = new(() => new RotatingFileLogger());
        public static RotatingFileLogger Instance => _instance.Value;

        // Colección observable para la UI (mantenida en el hilo UI)
        public ObservableCollection<string> Mensajes { get; } = new ObservableCollection<string>();

        private readonly string _logDirectory;
        private readonly string _logFilePath;
        private readonly object _lock = new();
        private const long MAX_FILE_SIZE = 1024 * 1024; // 1 MB
        private const int MAX_BACKUP_FILES = 3;
        private const int MAX_MENSAJES_UI = 200;

        private RotatingFileLogger()
        {
            try
            {
                _logDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Residencia", "Logs");
                Directory.CreateDirectory(_logDirectory);
                _logFilePath = Path.Combine(_logDirectory, "residencia.log");
                RotateIfNeeded();
            }
            catch
            {
                // Si no se puede crear la carpeta del log, no rompemos la app.
                // Usamos un fallback en %TEMP% o simplemente desactivamos el log.
                try
                {
                    _logDirectory = Path.Combine(Path.GetTempPath(), "Residencia", "Logs");
                    Directory.CreateDirectory(_logDirectory);
                    _logFilePath = Path.Combine(_logDirectory, "residencia.log");
                }
                catch
                {
                    _logDirectory = string.Empty;
                    _logFilePath = string.Empty;
                }
            }
        }

        private void RotateIfNeeded()
        {
            // 🆕 Mejora 4: try/catch interno (si falla la rotación, seguimos escribiendo)
            try
            {
                if (string.IsNullOrEmpty(_logFilePath)) return;
                if (!File.Exists(_logFilePath)) return;

                var fileInfo = new FileInfo(_logFilePath);
                if (fileInfo.Length < MAX_FILE_SIZE) return;

                // Rotar archivos
                for (int i = MAX_BACKUP_FILES - 1; i >= 1; i--)
                {
                    string oldBackup = Path.Combine(_logDirectory, $"residencia.log.{i}");
                    string newBackup = Path.Combine(_logDirectory, $"residencia.log.{i + 1}");
                    if (File.Exists(oldBackup))
                    {
                        if (File.Exists(newBackup)) File.Delete(newBackup);
                        File.Move(oldBackup, newBackup);
                    }
                }
                string backup1 = Path.Combine(_logDirectory, "residencia.log.1");
                if (File.Exists(backup1)) File.Delete(backup1);
                File.Move(_logFilePath, backup1);
            }
            catch
            {
                // Si falla la rotación, no es crítico: seguimos escribiendo en el archivo actual.
            }
        }

        public void Log(string message, string level = "INFO")
        {
            string logLine = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";

            // 🆕 Mejora 3: try/catch para no romper la app si el disco está lleno
            try
            {
                if (string.IsNullOrEmpty(_logFilePath)) return;   // sin archivo → sin log
                lock (_lock)
                {
                    File.AppendAllText(_logFilePath, logLine + Environment.NewLine);
                    RotateIfNeeded();
                }
            }
            catch
            {
                // Si el archivo no se puede escribir, ignoramos el error.
                // No llamamos a Log() aquí para no entrar en bucle.
            }

            // 🆕 Mejora 1: BeginInvoke en lugar de Invoke (no bloquea el hilo llamante)
            try
            {
                var app = Application.Current;
                if (app?.Dispatcher != null)
                {
                    app.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            Mensajes.Insert(0, logLine);
                            // 🆕 Mejora 2: while en lugar de if (por seguridad)
                            while (Mensajes.Count > MAX_MENSAJES_UI)
                                Mensajes.RemoveAt(Mensajes.Count - 1);
                        }
                        catch { /* colección bloqueada, no pasa nada */ }
                    }));
                }
            }
            catch { /* sin UI, no pasa nada */ }
        }

        public void Info(string msg) => Log(msg, "INFO");
        public void Error(string msg) => Log(msg, "ERROR");
        public void Warn(string msg) => Log(msg, "WARN");
        public void Debug(string msg) => Log(msg, "DEBUG");
    }
}