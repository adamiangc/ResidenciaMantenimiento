using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows;

namespace ResidenciaMantenimiento.Views
{
    public partial class NotaWindow : Window
    {
        // 🆕 Indica qué hizo el usuario al cerrar
        public string AccionFinal { get; set; } = "cerrada";

        private readonly Notas _nota;

        public NotaWindow(Notas nota, bool esHoy)
        {
            InitializeComponent();
            _nota = nota;

            TxtHeader.Text = esHoy ? "NOTA PARA HOY" : "NOTA ATRASADA";
            TxtTitulo.Text = nota.Titulo ?? "";
            TxtDescripcion.Text = nota.Descripcion ?? "";

            string fechaTxt = "📅 ";
            if (!string.IsNullOrEmpty(nota.Fecha))
            {
                try
                {
                    var f = DateTime.Parse(nota.Fecha);
                    fechaTxt += f.ToString("dd/MM/yyyy");
                }
                catch { fechaTxt += nota.Fecha; }
            }
            if (!string.IsNullOrEmpty(nota.Hora))
                fechaTxt += " " + nota.Hora;
            TxtFecha.Text = fechaTxt;

            if (!string.IsNullOrEmpty(nota.NombreUbicacion))
            {
                TxtUbicacion.Text = "📍 " + nota.NombreUbicacion;
                TxtUbicacion.Visibility = Visibility.Visible;
            }
            else
            {
                TxtUbicacion.Visibility = Visibility.Collapsed;
            }

            if (string.IsNullOrWhiteSpace(nota.Descripcion))
                TxtDescripcion.Visibility = Visibility.Collapsed;

            // 🔊 Sonido
            ReproducirSonido();
        }

        private void ReproducirSonido()
        {
            try
            {
                string archivo = "notificacion_digital.wav";
                var wavPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", archivo);

                RotatingFileLogger.Instance.Info($"[SONIDO] Buscando: {wavPath}");
                RotatingFileLogger.Instance.Info($"[SONIDO] Existe: {File.Exists(wavPath)}");

                if (File.Exists(wavPath))
                {
                    using var player = new SoundPlayer(wavPath);
                    player.Load();
                    player.PlaySync();
                    RotatingFileLogger.Instance.Info("[SONIDO] ✅ Reproducido");
                }
                else
                {
                    SystemSounds.Exclamation.Play();
                    RotatingFileLogger.Instance.Info("[SONIDO] Fallback Exclamation");
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[SONIDO] Error: {ex.Message}");
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            var desktopWorkingArea = SystemParameters.WorkArea;

            this.Left = Math.Max(0, Math.Min(
                desktopWorkingArea.Right - this.Width - 20,
                desktopWorkingArea.Right - this.Width));

            this.Top = Math.Max(0, Math.Min(
                desktopWorkingArea.Bottom - this.Height - 20,
                desktopWorkingArea.Bottom - this.Height));

            this.Topmost = true;
            this.Activate();
            this.Focus();

            RotatingFileLogger.Instance.Info("[NOTA-WINDOW] Window_Loaded · Topmost");
        }

        // ═══════════════════════════════════════════════════════════
        // BOTONES
        // ═══════════════════════════════════════════════════════════

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            AccionFinal = "cerrada";
            RegistrarAccion("cerrado");
            Close();
        }

        private void BtnOK_Click(object sender, RoutedEventArgs e)
        {
            AccionFinal = "vista";
            RegistrarAccion("visto");
            Close();
        }

        private void BtnPausa30_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AccionFinal = "pausada";
                PausarNotaIndividual(ConfiguracionAvisos.Pausa30m);   // 🆕
                RegistrarAccion("pausa_30m");
                Close();
            }
            catch (Exception ex) { LogError(ex); Close(); }
        }

        private void BtnPausa2h_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AccionFinal = "pausada";
                PausarNotaIndividual(ConfiguracionAvisos.Pausa2h);    // 🆕
                RegistrarAccion("pausa_2h");
                Close();
            }
            catch (Exception ex) { LogError(ex); Close(); }
        }

        private void BtnSilenciar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AccionFinal = "vista";
                PausarNotaIndividualHasta(ConfiguracionAvisos.SilencioMananaFecha);   // 🆕
                RegistrarAccion("silencio_manana");
                Close();
            }
            catch (Exception ex) { LogError(ex); Close(); }
        }

        private void BtnPausaCustom_Click(object sender, RoutedEventArgs e)
        {
            // ⚠️ SIN CAMBIOS: el usuario elige lo que quiera, no depende de ConfiguracionAvisos
            try
            {
                var dlg = new DialogoPausaNotas { Owner = this };
                if (dlg.ShowDialog() == true && dlg.DuracionSeleccionada.HasValue)
                {
                    AccionFinal = "pausada";
                    PausarNotaIndividual(dlg.DuracionSeleccionada.Value);
                    RegistrarAccion($"pausa_custom_{dlg.DuracionSeleccionada.Value.TotalMinutes}min");
                    Close();
                }
            }
            catch (Exception ex) { LogError(ex); }
        }

        // ═══════════════════════════════════════════════════════════
        // HELPERS
        // ═══════════════════════════════════════════════════════════

        private void CerrarTodasLasNotaWindow()
        {
            try
            {
                var abiertas = System.Windows.Application.Current.Windows
                    .OfType<NotaWindow>()
                    .ToList();

                foreach (var w in abiertas)
                {
                    try { w.Close(); } catch { }
                }
            }
            catch { }
        }

        private void RegistrarAccion(string accion)
        {
            try
            {
                var db = App.Database ?? new DatabaseService();
                db.RegistrarAccionNota(_nota.Id, _nota.Uuid, _nota.Titulo, accion);
            }
            catch (Exception ex) { LogError(ex); }
        }

        // ═══════════════════════════════════════════════════════════
        // 🆕 PAUSA INDIVIDUAL POR NOTA (réplica del móvil)
        // ═══════════════════════════════════════════════════════════

        private void PausarNotaIndividual(TimeSpan duracion)
        {
            try
            {
                if (_nota == null) return;

                var hasta = DateTime.Now.Add(duracion).ToString("O");
                _nota.PausadoHasta = hasta;
                _nota.FechaModificacion = DateTime.Now;

                var db = App.Database ?? new DatabaseService();
                db.UpdateNota(_nota);

                RotatingFileLogger.Instance.Info(
                    $"[NOTA] Pausada individualmente '{_nota.Titulo}' hasta {hasta}");
            }
            catch (Exception ex) { LogError(ex); }
        }

        private void PausarNotaIndividualHasta(DateTime hasta)
        {
            try
            {
                if (_nota == null) return;

                _nota.PausadoHasta = hasta.ToString("O");
                _nota.FechaModificacion = DateTime.Now;

                var db = App.Database ?? new DatabaseService();
                db.UpdateNota(_nota);

                RotatingFileLogger.Instance.Info(
                    $"[NOTA] Pausada individualmente '{_nota.Titulo}' hasta {hasta:dd/MM HH:mm}");
            }
            catch (Exception ex) { LogError(ex); }
        }

        private void LogError(Exception ex)
        {
            try { RotatingFileLogger.Instance.Error($"[NOTA-WINDOW] {ex.Message}"); } catch { }
        }
    }
}