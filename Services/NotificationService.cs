using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Media;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace ResidenciaMantenimiento.Services
{
    public class NotificationService
    {
        private readonly DatabaseService _dbService;
        private readonly DispatcherTimer _timer;
        private readonly HashSet<int> _notificadosIds;
        private readonly HashSet<int> _notificadosNotaIds;

        private readonly Queue<Notas> _colaNotas = new Queue<Notas>();
        private bool _mostrandoNota = false;
        private bool _procesandoSiguiente = false;

        private readonly Queue<Action> _colaVentanas = new Queue<Action>();
        private bool _mostrandoVentana = false;

        // 🆕 Referencia a la ventana de tareas pendientes (para que no se cierre)
        private TareasPendientesWindow? _tareasPendientesWindowAbierta = null;

        public NotificationService(DatabaseService dbService)
        {
            _dbService = dbService;
            _notificadosIds = new HashSet<int>();
            _notificadosNotaIds = new HashSet<int>();

            _timer = new DispatcherTimer();
            _timer.Interval = ConfiguracionAvisos.IntervaloComprobacion;
            _timer.Tick += Timer_Tick;
        }

        // ═══════════════════════════════════════════════════════════
        // START / STOP
        // ═══════════════════════════════════════════════════════════

        public void Start()
        {
            RotatingFileLogger.Instance.Info(
                $"[NOTIF-SERVICE] ⚡ Start() llamado. Intervalo: {_timer.Interval.TotalSeconds}s");

            _timer.Start();

            RotatingFileLogger.Instance.Info("[NOTIF-SERVICE] Timer arrancado");

            // 🆕 MEJORA: fire-and-forget con try/catch explícito
            _ = Task.Run(async () =>
            {
                try { await CheckForNotificationsPrimeraVez(); }
                catch (Exception ex)
                {
                    try { RotatingFileLogger.Instance.Error($"[NOTIF-SERVICE] Error en primera comprobación: {ex.Message}"); } catch { }
                }
            });
        }

        public void Stop()
        {
            _timer.Stop();
            _colaNotas.Clear();
            _mostrandoNota = false;
            _procesandoSiguiente = false;
        }

        /// <summary>
        /// Reinicia el timer con el intervalo actual de configuración.
        /// Llamar desde Configuración cuando el usuario cambie el intervalo.
        /// No requiere reiniciar la app.
        /// </summary>
        public void ReiniciarTimer()
        {
            try
            {
                bool estabaActivo = _timer.IsEnabled;
                _timer.Stop();
                _timer.Interval = ConfiguracionAvisos.IntervaloComprobacion;

                if (estabaActivo)
                    _timer.Start();

                RotatingFileLogger.Instance.Info(
                    $"[NOTIF-SERVICE] Timer reiniciado con intervalo {_timer.Interval.TotalSeconds}s");
            }
            catch (Exception ex)
            {
                try { RotatingFileLogger.Instance.Error($"[NOTIF-SERVICE] Error reiniciando timer: {ex.Message}"); } catch { }
            }
        }

        /// <summary>
        /// Devuelve los IDs de las notas ya notificadas en esta sesión.
        /// Usado por el menú del tray para no abrir notas ya vistas.
        /// </summary>
        public HashSet<int> GetNotificadosNotaIds()
        {
            return _notificadosNotaIds;
        }

        // ═══════════════════════════════════════════════════════════
        // PRIMERA COMPROBACIÓN (espaciada)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// 🆕 Primera comprobación al arrancar. Se ejecuta en segundo plano,
        /// con un pequeño margen inicial y separación entre los 3 tipos
        /// de notificación, para que no salgan todas de golpe.
        /// </summary>
        private async Task CheckForNotificationsPrimeraVez()
        {
            try
            {
                // 🆕 Margen inicial: 5 segundos (app ya visible)
                await Task.Delay(5000);

                // 1. Tareas pendientes
                ComprobarMantenimientos();
                await Task.Delay(8000);   // 🆕 8 s entre ventanas

                // 2. Notas pendientes
                ComprobarNotas();
                await Task.Delay(8000);   // 🆕 8 s entre ventanas

                // 3. Recordatorios pendientes
                ComprobarRecordatorios();
            }
            catch (Exception ex)
            {
                try { _dbService.RegistrarLog("Error", "Notif Background (inicial)", ex.Message); } catch { }
            }
        }

        // ═══════════════════════════════════════════════════════════
        // COMPROBACIÓN NORMAL (timer)
        // ═══════════════════════════════════════════════════════════

        private void Timer_Tick(object? sender, EventArgs e)
        {
            RotatingFileLogger.Instance.Info("[NOTIF-SERVICE] ⏰ Tick");
            CheckForNotifications();
        }

        private void CheckForNotifications()
        {
            try
            {
                // Encolar todas las ventanas pendientes
                ComprobarMantenimientos();
                ComprobarNotas();
                ComprobarRecordatorios();
            }
            catch (Exception ex)
            {
                try { _dbService.RegistrarLog("Error", "Notif Background", ex.Message); } catch { }
            }
        }

        // ═══════════════════════════════════════════════════════════
        // COLA DE VENTANAS (para que no se solapen)
        // ═══════════════════════════════════════════════════════════

        private void EncolarVentana(Action mostrarVentana)
        {
            _colaVentanas.Enqueue(mostrarVentana);
            MostrarSiguienteVentana();
        }

        private void MostrarSiguienteVentana()
        {
            if (_mostrandoVentana || _colaVentanas.Count == 0) return;

            _mostrandoVentana = true;
            var accion = _colaVentanas.Dequeue();

            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                try
                {
                    accion();
                }
                catch (Exception ex)
                {
                    RotatingFileLogger.Instance.Error($"[COLA] Error: {ex.Message}");
                    _mostrandoVentana = false;
                    MostrarSiguienteVentana();
                }
            });
        }

        private void VentanaCerrada()
        {
            _mostrandoVentana = false;
            MostrarSiguienteVentana();
        }

        // ═══════════════════════════════════════════════════════════
        // MANTENIMIENTOS
        // ═══════════════════════════════════════════════════════════

        private void ComprobarMantenimientos()
        {
            try
            {
                var mantenimientos = _dbService.GetMantenimientosPendientes();
                var ahora = DateTime.Now;

                var tareasQueTocan = mantenimientos
                    .Where(m => m.FechaProgramada.HasValue
                                && m.FechaProgramada.Value <= ahora
                                && !_notificadosIds.Contains(m.Id)
                                && !m.EstaPausada)
                    .ToList();

                if (tareasQueTocan.Count == 0) return;

                foreach (var m in tareasQueTocan)
                    _notificadosIds.Add(m.Id);

                // 🆕 BUG FIX: pasar por la cola como Notas y Recordatorios
                EncolarVentana(() =>
                {
                    try
                    {
                        SystemSounds.Exclamation.Play();
                        var ventana = new TareasPendientesWindow();
                        ventana.Closed += (s, e) => VentanaCerrada();
                        ventana.ShowDialog();
                    }
                    catch (Exception ex)
                    {
                        RotatingFileLogger.Instance.Error($"[NOTIF] Error ShowDialog tareas: {ex.Message}");
                        VentanaCerrada();
                    }
                });
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[NOTIF] Error en ComprobarMantenimientos: {ex.Message}");
            }
        }

        // ═══════════════════════════════════════════════════════════
        // NOTAS · comportamiento tipo ALARMA
        // ═══════════════════════════════════════════════════════════

        private void ComprobarNotas()
        {
            // 1. Pausa global (retrocompatible)
            if (!NotificacionEstado.PuedeNotificarNotas()) return;
            if (_mostrandoNota) return;

            var hoy = DateTime.Today.ToString("yyyy-MM-dd");

            var notasPendientes = (_dbService.GetNotas() ?? new List<Notas>())
                .Where(n => !n.Completada && !n.IsDeleted)
                .Where(n => !string.IsNullOrEmpty(n.Fecha) &&
                            string.Compare(n.Fecha, hoy) <= 0)
                .Where(n => !n.EstaPausado)   // 🆕 filtro individual
                .ToList();

            if (notasPendientes.Count == 0) return;

            var notaAMostrar = notasPendientes
                .FirstOrDefault(n => !_notificadosNotaIds.Contains(n.Id));

            if (notaAMostrar == null) return;

            _mostrandoNota = true;

            EncolarVentana(() =>
            {
                SystemSounds.Exclamation.Play();
                bool esHoy = notaAMostrar.Fecha == hoy;
                var notaWindow = new NotaWindow(notaAMostrar, esHoy);

                notaWindow.Closed += (s, e) =>
                {
                    string accion = notaWindow.AccionFinal;

                    RotatingFileLogger.Instance.Info(
                        $"[NOTA-WINDOW] Cerrada · {notaAMostrar.Titulo} · Acción: {accion}");

                    if (accion == "pausada")
                    {
                        _mostrandoNota = false;
                    }
                    else
                    {
                        // En Modo Pruebas: NO marcar → vuelve a salir en el siguiente tick
                        // En Producción: marcar → no molestar hasta reiniciar
                        if (!ConfiguracionAvisos.RepetirVistasEnPruebas)
                        {
                            _notificadosNotaIds.Add(notaAMostrar.Id);
                        }
                        else
                        {
                            RotatingFileLogger.Instance.Info(
                                $"[NOTIF] Nota {notaAMostrar.Id} cerrada con '{accion}' en Modo Pruebas → reaparecerá en el siguiente tick");
                        }
                        _mostrandoNota = false;
                    }

                    VentanaCerrada();
                };

                notaWindow.Show();
                notaWindow.Topmost = true;
                notaWindow.Activate();
                notaWindow.Focus();
            });
        }

        public void CancelarColaNotas()
        {
            try
            {
                _colaNotas.Clear();
                _procesandoSiguiente = false;

                RotatingFileLogger.Instance.Info(
                    "[NOTIF-NOTAS] Cola cancelada (las notas pausadas volverán)");
            }
            catch { }
        }

        // ═══════════════════════════════════════════════════════════
        // RECORDATORIOS
        // ═══════════════════════════════════════════════════════════

        private void ComprobarRecordatorios()
        {
            try
            {
                var hoy = DateTime.Today;
                var recs = _dbService.GetRecordatorios()
                    .Where(r => !r.IsDeleted && r.Activo && r.Fecha.Date <= hoy)
                    .Where(r => !r.EstaPausado)
                    .ToList();

                if (recs.Count == 0) return;

                EncolarVentana(() =>
                {
                    try
                    {
                        var ventana = new RecordatoriosPendientesWindow();
                        ventana.Closed += (s, e) => VentanaCerrada();
                        ventana.ShowDialog();
                    }
                    catch (Exception ex)
                    {
                        RotatingFileLogger.Instance.Error($"[REC] Error ShowDialog: {ex.Message}");
                        VentanaCerrada();
                    }
                });
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[REC] Error: {ex.Message}");
            }
        }
    }
}