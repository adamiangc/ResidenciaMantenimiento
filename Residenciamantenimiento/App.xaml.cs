using ResidenciaMantenimiento.Services;
using ResidenciaMantenimiento.ViewModels;
using System;
using System.Windows;

namespace ResidenciaMantenimiento
{
    public partial class App : Application
    {
        public static DatabaseService Database { get; private set; } = null!;
        public static PpclDatabaseService PpclDatabase { get; private set; } = null!;  // 🆕 Añadido
        public static SyncServerService? SyncServer { get; private set; }
        public static NotificationService NotificationSys { get; private set; } = null!;
        public static TrayIconService TrayIcon { get; private set; } = null!;
        public MainViewModel? MainVM { get; set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 1. Inicializar base de datos principal
            Database = new DatabaseService();

            // 1.b 🆕 Inicializar base de datos PPCL (crea las 9 tablas + migraciones al arrancar)
            PpclDatabase = new PpclDatabaseService();

            // 2. Crear el servidor de sync y arrancarlo
            SyncServer = new SyncServerService(Database);
            SyncServer.Start();

            // 3. Crear el servicio de notificaciones (NO arrancar aún)
            NotificationSys = new NotificationService(Database);

            // 4. Crear el servicio del icono de bandeja (NO arrancar aún)
            TrayIcon = new TrayIconService();

            // 5. Crear el MainViewModel
            MainVM = new MainViewModel();
        }

        /// <summary>
        /// Arranca las notificaciones y el icono de bandeja tras el login,
        /// esperando a que la ventana principal esté completamente renderizada
        /// (ContentRendered) para que no salgan antes de que la app abra.
        /// </summary>
        public static void ArrancarNotificaciones(Window mainWindow)
        {
            try
            {
                if (mainWindow.IsLoaded && mainWindow.IsVisible)
                {
                    ArrancarNotificacionesInterno();
                    return;
                }

                mainWindow.ContentRendered += (s, e) =>
                {
                    var timer = new System.Windows.Threading.DispatcherTimer
                    {
                        Interval = TimeSpan.FromSeconds(3)
                    };
                    timer.Tick += (sender, args) =>
                    {
                        timer.Stop();
                        ArrancarNotificacionesInterno();
                    };
                    timer.Start();
                };
            }
            catch (Exception ex)
            {
                try
                {
                    RotatingFileLogger.Instance.Error(
                        $"[APP] Error en ArrancarNotificaciones: {ex.Message}");
                }
                catch { }
            }
        }

        private static void ArrancarNotificacionesInterno()
        {
            try
            {
                NotificationSys?.Start();
                TrayIcon?.Start();
                RotatingFileLogger.Instance.Info("[APP] Notificaciones + Tray arrancados tras login");
            }
            catch (Exception ex)
            {
                try
                {
                    RotatingFileLogger.Instance.Error(
                        $"[APP] Error arrancando notificaciones/tray: {ex.Message}");
                }
                catch { }
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                RotatingFileLogger.Instance.Info("[APP] Cerrando. Iniciando backup automático...");
                var service = new BackupService();
                var result = service.HacerBackup();
                RotatingFileLogger.Instance.Info($"[APP] Backup al cerrar: {result.Mensaje}");
            }
            catch (Exception ex)
            {
                try
                {
                    RotatingFileLogger.Instance.Error($"[APP] Error en backup al cerrar: {ex.Message}");
                }
                catch { }
            }

            TrayIcon?.Stop();
            SyncServer?.Stop();
            NotificationSys?.Stop();
            base.OnExit(e);
        }
    }
}