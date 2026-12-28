using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ResidenciaMantenimiento.Services
{
    public class BackupResult
    {
        public bool Exito { get; set; }
        public string CarpetaDestino { get; set; } = string.Empty;
        public int BasesRespaldadas { get; set; }
        public long TamanoTotalBytes { get; set; }
        public List<string> Errores { get; set; } = new();
        public string Mensaje { get; set; } = string.Empty;
    }

    public class BackupService
    {
        /// <summary>
        /// Nº máximo de backups a conservar. Los más viejos se borran.
        /// </summary>
        public const int MaxBackups = 20;

        /// <summary>
        /// Carpeta donde se guardan los backups: C:\ProgramData\Residencia\Backups\
        /// </summary>
        public static string GetBackupFolder()
        {
            var carpeta = Path.Combine(DatabaseService.GetDataFolder(), "Backups");
            Directory.CreateDirectory(carpeta);
            return carpeta;
        }

        /// <summary>
        /// Hace backup consistente de TODAS las .db de la carpeta de datos.
        /// Usa el API de SQLite (no copia de archivos) para no corromper con WAL.
        /// </summary>
        public BackupResult HacerBackup()
        {
            var result = new BackupResult();

            try
            {
                var origenFolder = DatabaseService.GetDataFolder();
                var backupsFolder = GetBackupFolder();

                // Detectar todas las .db (excepto las que estén dentro de Backups)
                var bases = Directory.GetFiles(origenFolder, "*.db", SearchOption.TopDirectoryOnly);

                if (bases.Length == 0)
                {
                    result.Exito = false;
                    result.Mensaje = "No se encontraron bases de datos para respaldar.";
                    return result;
                }

                // Carpeta con timestamp: 2026-09-28_22-15-30
                var nombreCarpeta = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                var destinoFolder = Path.Combine(backupsFolder, nombreCarpeta);
                Directory.CreateDirectory(destinoFolder);

                result.CarpetaDestino = destinoFolder;

                long tamanoTotal = 0;

                foreach (var dbOrigen in bases)
                {
                    try
                    {
                        var nombre = Path.GetFileName(dbOrigen);
                        var dbDestino = Path.Combine(destinoFolder, nombre);

                        // Backup consistente vía SQLite API
                        using var source = new SqliteConnection($"Data Source={dbOrigen}");
                        using var destination = new SqliteConnection($"Data Source={dbDestino}");
                        source.Open();
                        destination.Open();
                        source.BackupDatabase(destination);

                        var fi = new FileInfo(dbDestino);
                        tamanoTotal += fi.Length;
                        result.BasesRespaldadas++;

                        RotatingFileLogger.Instance.Info(
                            $"[BACKUP] {nombre} → {dbDestino} ({fi.Length} bytes)");
                    }
                    catch (Exception ex)
                    {
                        result.Errores.Add($"{Path.GetFileName(dbOrigen)}: {ex.Message}");
                        RotatingFileLogger.Instance.Error($"[BACKUP] Error con {dbOrigen}: {ex.Message}");
                    }
                }

                result.TamanoTotalBytes = tamanoTotal;

                // Rotación: conservar solo los MaxBackups más recientes
                LimpiarBackupsAntiguos(MaxBackups);

                result.Exito = result.BasesRespaldadas > 0;
                result.Mensaje = result.Exito
                    ? $"Backup completado: {result.BasesRespaldadas} BD(s), {FormatearTamano(tamanoTotal)}"
                    : "No se pudo respaldar ninguna base de datos.";

                RotatingFileLogger.Instance.Info($"[BACKUP] {result.Mensaje}");
            }
            catch (Exception ex)
            {
                result.Exito = false;
                result.Mensaje = $"Error general en backup: {ex.Message}";
                RotatingFileLogger.Instance.Error($"[BACKUP] {ex.Message}");
            }

            return result;
        }

        /// <summary>
        /// Borra los backups más antiguos, dejando solo los <paramref name="max"/> más recientes.
        /// </summary>
        public void LimpiarBackupsAntiguos(int max = MaxBackups)
        {
            try
            {
                var carpeta = GetBackupFolder();
                var backups = Directory.GetDirectories(carpeta)
                    .Select(d => new DirectoryInfo(d))
                    .OrderByDescending(d => d.Name)
                    .ToList();

                if (backups.Count <= max) return;

                foreach (var viejo in backups.Skip(max))
                {
                    try
                    {
                        Directory.Delete(viejo.FullName, recursive: true);
                        RotatingFileLogger.Instance.Info($"[BACKUP] Backup antiguo eliminado: {viejo.Name}");
                    }
                    catch (Exception ex)
                    {
                        RotatingFileLogger.Instance.Error($"[BACKUP] No se pudo borrar {viejo.Name}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[BACKUP] Error limpiando antiguos: {ex.Message}");
            }
        }

        /// <summary>
        /// Devuelve la lista de backups disponibles, más recientes primero.
        /// </summary>
        public List<DirectoryInfo> ListarBackups()
        {
            var carpeta = GetBackupFolder();
            return Directory.GetDirectories(carpeta)
                .Select(d => new DirectoryInfo(d))
                .OrderByDescending(d => d.Name)
                .ToList();
        }

        public static string FormatearTamano(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        }
    }
}