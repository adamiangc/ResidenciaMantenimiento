using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System.Collections.Generic;

// 🆕 Alias para evitar conflictos WPF ↔ WinForms
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace ResidenciaMantenimiento.Services
{
    /// <summary>
    /// Servicio del icono de la bandeja del sistema (junto al reloj).
    /// Gestiona el menú contextual, el estado de pausa de notas y las acciones rápidas.
    /// </summary>
    public class TrayIconService
    {
        private WinForms.NotifyIcon? _trayIcon;
        private WinForms.ContextMenuStrip? _menu;
        private DispatcherTimer? _timerEstado;
        private bool _estaActivo;

        // Referencia a la MainWindow (para abrirla desde el menú)
        private Window? _mainWindow;

        // ═══════════════════════════════════════════════════════════
        // INICIAR / DETENER
        // ═══════════════════════════════════════════════════════════

        public void Start()
        {
            if (_estaActivo) return;

            try
            {
                _trayIcon = new WinForms.NotifyIcon
                {
                    Visible = true,
                    Text = "Residencia · GMAO"
                };

                CargarIcono();

                ConstruirMenu();
                _trayIcon.ContextMenuStrip = _menu;

                _trayIcon.DoubleClick += (s, e) => AbrirApp();

                _timerEstado = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(30)
                };
                _timerEstado.Tick += (s, e) => RefrescarEstado();
                _timerEstado.Start();

                RefrescarEstado();

                _estaActivo = true;

                RotatingFileLogger.Instance.Info("[TRAY] Icono de bandeja iniciado");
            }
            catch (Exception ex)
            {
                try
                {
                    RotatingFileLogger.Instance.Error($"[TRAY] Error al iniciar: {ex.Message}");
                }
                catch { }
            }
        }

        public void Stop()
        {
            try
            {
                if (_timerEstado != null)
                {
                    _timerEstado.Stop();
                    _timerEstado = null;
                }

                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }

                _estaActivo = false;

                RotatingFileLogger.Instance.Info("[TRAY] Icono de bandeja detenido");
            }
            catch { }
        }

        public void RegistrarVentanaPrincipal(Window mainWindow)
        {
            _mainWindow = mainWindow;
        }

        // ═══════════════════════════════════════════════════════════
        // ICONO
        // ═══════════════════════════════════════════════════════════

        private void CargarIcono()
        {
            if (_trayIcon == null) return;

            try
            {
                // 1. .ico del proyecto
                var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                                            "Assets", "app_logo.ico");
                if (File.Exists(iconPath))
                {
                    _trayIcon.Icon = new Drawing.Icon(iconPath);
                    return;
                }

                // 2. Convertir el .png
                var pngPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                                            "Assets", "app_logo.png");
                if (File.Exists(pngPath))
                {
                    try
                    {
                        using var bmp = new Drawing.Bitmap(pngPath);
                        var hicon = bmp.GetHicon();
                        _trayIcon.Icon = Drawing.Icon.FromHandle(hicon);
                        return;
                    }
                    catch { }
                }

                // 3. Fallback
                _trayIcon.Icon = Drawing.SystemIcons.Application;
            }
            catch
            {
                try { _trayIcon.Icon = Drawing.SystemIcons.Application; } catch { }
            }
        }

        private void ActualizarIconoSegunEstado(bool pausado)
        {
            if (_trayIcon == null) return;

            try
            {
                if (pausado)
                    _trayIcon.Icon = Drawing.SystemIcons.Information;
                else
                    CargarIcono();
            }
            catch { }
        }

        // ═══════════════════════════════════════════════════════════
        // MENÚ CONTEXTUAL
        // ═══════════════════════════════════════════════════════════

        private void ConstruirMenu()
        {
            _menu = new WinForms.ContextMenuStrip();

            // ── Abrir app ──
            var itemAbrir = new WinForms.ToolStripMenuItem("🏠 Abrir aplicación", null,
                (s, e) => AbrirApp());
            itemAbrir.Font = new Drawing.Font(itemAbrir.Font, Drawing.FontStyle.Bold);
            _menu.Items.Add(itemAbrir);

            // ── Ver notas ──
            _menu.Items.Add("📝 Ver notas", null, (s, e) => AbrirVistaNotas());

            // 🆕 Ver próxima nota pendiente (modal)
            _menu.Items.Add("🔔 Ver próxima nota pendiente", null,
                (s, e) => AbrirProximaNotaPendiente());

            _menu.Items.Add(new WinForms.ToolStripSeparator());

            // 🆕 Ver tareas pendientes (modal)
            _menu.Items.Add("📋 Ver tareas pendientes", null,
                (s, e) => AbrirTareasPendientes());

            // 🆕 Ver recordatorios pendientes (modal)
            _menu.Items.Add("🔔 Ver recordatorios pendientes", null,
                (s, e) => AbrirRecordatoriosPendientes());

            _menu.Items.Add(new WinForms.ToolStripSeparator());

            // ── Reanudar ──
            var itemReanudar = new WinForms.ToolStripMenuItem("▶️ Reanudar notificaciones", null,
                (s, e) => ReanudarNotificaciones());
            itemReanudar.ForeColor = Drawing.Color.FromArgb(22, 163, 74);
            itemReanudar.Font = new Drawing.Font(itemReanudar.Font, Drawing.FontStyle.Bold);
            itemReanudar.Name = "ItemReanudar";
            _menu.Items.Add(itemReanudar);

            _menu.Items.Add(new WinForms.ToolStripSeparator());

            // ── Pausas rápidas ──
            _menu.Items.Add("⏸️ Pausar 30 minutos", null,
                (s, e) => Pausar(TimeSpan.FromMinutes(30), "30 minutos"));

            _menu.Items.Add("⏸️ Pausar 1 hora", null,
                (s, e) => Pausar(TimeSpan.FromHours(1), "1 hora"));

            _menu.Items.Add("⏸️ Pausar 2 horas", null,
                (s, e) => Pausar(TimeSpan.FromHours(2), "2 horas"));

            _menu.Items.Add("⏸️ Pausar 4 horas", null,
                (s, e) => Pausar(TimeSpan.FromHours(4), "4 horas"));

            _menu.Items.Add("🔕 Silenciar hasta mañana", null,
                (s, e) => SilenciarHastaManana());

            _menu.Items.Add(new WinForms.ToolStripSeparator());

            // ── Pausa personalizada ──
            var itemPersonalizada = new WinForms.ToolStripMenuItem("⏱️ Pausa personalizada...",
                null, (s, e) => PausaPersonalizada());
            itemPersonalizada.ForeColor = Drawing.Color.FromArgb(99, 102, 241);
            _menu.Items.Add(itemPersonalizada);

            _menu.Items.Add(new WinForms.ToolStripSeparator());

            // ── Probar ──
            _menu.Items.Add("🧪 Probar notificación", null, (s, e) => ProbarNotificacion());

            _menu.Items.Add(new WinForms.ToolStripSeparator());

            // ── Salir ──
            var itemSalir = new WinForms.ToolStripMenuItem("❌ Salir", null, (s, e) => SalirApp());
            itemSalir.ForeColor = Drawing.Color.FromArgb(220, 38, 38);
            _menu.Items.Add(itemSalir);
        }

        // ═══════════════════════════════════════════════════════════
        // ACCIONES
        // ═══════════════════════════════════════════════════════════

        private void AbrirApp()
        {
            try
            {
                if (_mainWindow != null)
                {
                    if (!_mainWindow.IsVisible) _mainWindow.Show();
                    if (_mainWindow.WindowState == System.Windows.WindowState.Minimized)
                        _mainWindow.WindowState = System.Windows.WindowState.Normal;

                    _mainWindow.Activate();
                    _mainWindow.Topmost = true;
                    _mainWindow.Topmost = false;
                    _mainWindow.Focus();
                    return;
                }

                var mainWindow = Application.Current.Windows
                    .OfType<Window>()
                    .FirstOrDefault(w => w is MainWindow);

                if (mainWindow != null)
                {
                    if (!mainWindow.IsVisible) mainWindow.Show();
                    if (mainWindow.WindowState == System.Windows.WindowState.Minimized)
                        mainWindow.WindowState = System.Windows.WindowState.Normal;

                    mainWindow.Activate();
                }
            }
            catch (Exception ex)
            {
                LogError($"AbrirApp: {ex.Message}");
            }
        }

        private void AbrirVistaNotas()
        {
            try
            {
                AbrirApp();

                if (Application.Current.MainWindow is MainWindow mw &&
                    mw.DataContext is ViewModels.MainViewModel vm)
                {
                    vm.ShowNotasCommand.Execute(null);
                }
            }
            catch (Exception ex)
            {
                LogError($"AbrirVistaNotas: {ex.Message}");
            }
        }

        private void AbrirProximaNotaPendiente()
        {
            try
            {
                var db = App.Database ?? new DatabaseService();
                var hoy = DateTime.Today.ToString("yyyy-MM-dd");

                // 🆕 Obtener los IDs ya notificados en esta sesión
                var notificados = App.NotificationSys?.GetNotificadosNotaIds()
                                  ?? new HashSet<int>();

                var nota = (db.GetNotas() ?? new List<Models.Notas>())
                    .Where(n => !n.Completada && !n.IsDeleted)
                    .Where(n => !string.IsNullOrEmpty(n.Fecha) && string.Compare(n.Fecha, hoy) <= 0)
                    .Where(n => !n.EstaPausado)
                    .Where(n => !notificados.Contains(n.Id))   // 🆕 no vistas
                    .OrderBy(n => n.Fecha)
                    .ThenBy(n => n.Hora)
                    .FirstOrDefault();

                if (nota == null)
                {
                    System.Windows.MessageBox.Show(
                        "No hay notas pendientes sin ver.",
                        "Notas",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Information);
                    return;
                }

                var win = new Views.NotaWindow(nota, nota.Fecha == hoy);
                win.Show();
            }
            catch (Exception ex)
            {
                LogError($"AbrirProximaNotaPendiente: {ex.Message}");
            }
        }

        private void AbrirTareasPendientes()
        {
            try
            {
                var db = App.Database ?? new DatabaseService();
                var ahora = DateTime.Now;

                var tareas = (db.GetMantenimientosPendientes() ?? new List<Models.Mantenimiento>())
                    .Where(m => m.FechaProgramada.HasValue
                                && m.FechaProgramada.Value <= ahora
                                && !m.EstaPausada)
                    .ToList();

                if (tareas.Count == 0)
                {
                    System.Windows.MessageBox.Show(
                        "No hay tareas pendientes.",
                        "Tareas",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Information);
                    return;
                }

                var win = new Views.TareasPendientesWindow();
                win.ShowDialog();
            }
            catch (Exception ex)
            {
                LogError($"AbrirTareasPendientes: {ex.Message}");
            }
        }

        private void AbrirRecordatoriosPendientes()
        {
            try
            {
                var db = App.Database ?? new DatabaseService();
                var hoy = DateTime.Today;

                var recs = (db.GetRecordatorios() ?? new List<Models.Recordatorio>())
                    .Where(r => !r.IsDeleted && r.Activo && r.Fecha.Date <= hoy)
                    .Where(r => !r.EstaPausado)
                    .ToList();

                if (recs.Count == 0)
                {
                    System.Windows.MessageBox.Show(
                        "No hay recordatorios pendientes.",
                        "Recordatorios",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Information);
                    return;
                }

                var win = new Views.RecordatoriosPendientesWindow();
                win.ShowDialog();
            }
            catch (Exception ex)
            {
                LogError($"AbrirRecordatoriosPendientes: {ex.Message}");
            }
        }

        private void ReanudarNotificaciones()
        {
            try
            {
                NotificacionEstado.ReanudarNotas();
                RefrescarEstado();
                LogInfo("[TRAY] Notificaciones reanudadas");
            }
            catch (Exception ex)
            {
                LogError($"Reanudar: {ex.Message}");
            }
        }

        private void Pausar(TimeSpan duracion, string texto)
        {
            try
            {
                NotificacionEstado.PausarNotas(duracion);
                App.NotificationSys?.CancelarColaNotas();
                RefrescarEstado();
                LogInfo($"[TRAY] Notificaciones pausadas {texto}");
            }
            catch (Exception ex)
            {
                LogError($"Pausar: {ex.Message}");
            }
        }

        private void SilenciarHastaManana()
        {
            try
            {
                NotificacionEstado.SilenciarNotasHastaManana();
                App.NotificationSys?.CancelarColaNotas();
                RefrescarEstado();
                LogInfo("[TRAY] Notificaciones silenciadas hasta mañana");
            }
            catch (Exception ex)
            {
                LogError($"Silenciar: {ex.Message}");
            }
        }

        private void PausaPersonalizada()
        {
            try
            {
                var dlg = new Views.DialogoPausaNotas();
                if (dlg.ShowDialog() == true && dlg.DuracionSeleccionada.HasValue)
                {
                    NotificacionEstado.PausarNotas(dlg.DuracionSeleccionada.Value);
                    App.NotificationSys?.CancelarColaNotas();
                    RefrescarEstado();
                    LogInfo($"[TRAY] Pausa personalizada aplicada");
                }
            }
            catch (Exception ex)
            {
                LogError($"PausaPersonalizada: {ex.Message}");
            }
        }

        private void ProbarNotificacion()
        {
            try
            {
                var ventana = new Views.NotificationWindow(
                    "🧪 Test",
                    "Esto es una prueba del sistema de notificaciones.");
                ventana.Show();
            }
            catch (Exception ex)
            {
                LogError($"ProbarNotificacion: {ex.Message}");
            }
        }

        private void SalirApp()
        {
            try
            {
                var r = System.Windows.MessageBox.Show(
                    "¿Seguro que quieres cerrar la aplicación?",
                    "Confirmar salida",
                    System.Windows.MessageBoxButton.YesNo,
                    System.Windows.MessageBoxImage.Question);

                if (r != System.Windows.MessageBoxResult.Yes) return;

                Stop();
                Application.Current.Shutdown();
            }
            catch { }
        }

        // ═══════════════════════════════════════════════════════════
        // REFRESCAR ESTADO
        // ═══════════════════════════════════════════════════════════

        private void RefrescarEstado()
        {
            if (_trayIcon == null || _menu == null) return;

            try
            {
                bool puedeNotificar = NotificacionEstado.PuedeNotificarNotas();
                string estado = NotificacionEstado.EstadoNotasTexto();

                _trayIcon.Text = estado.Length > 60
                    ? estado.Substring(0, 60)
                    : estado;

                ActualizarIconoSegunEstado(!puedeNotificar);

                var itemReanudar = _menu.Items
                    .OfType<WinForms.ToolStripMenuItem>()
                    .FirstOrDefault(i => i.Name == "ItemReanudar");

                if (itemReanudar != null)
                {
                    itemReanudar.Enabled = !puedeNotificar;
                }
            }
            catch (Exception ex)
            {
                LogError($"RefrescarEstado: {ex.Message}");
            }
        }

        // ═══════════════════════════════════════════════════════════
        // HELPERS
        // ═══════════════════════════════════════════════════════════

        private void LogInfo(string msg)
        {
            try { RotatingFileLogger.Instance.Info(msg); } catch { }
        }

        private void LogError(string msg)
        {
            try { RotatingFileLogger.Instance.Error($"[TRAY] {msg}"); } catch { }
        }
    }
}