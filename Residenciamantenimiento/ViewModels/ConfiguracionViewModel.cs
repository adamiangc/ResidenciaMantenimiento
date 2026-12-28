using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dapper;
using Microsoft.Win32;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using ResidenciaMantenimiento.Views;        // 🆕 para LimpiarTablasWindow
using System;
using System.Collections.ObjectModel;
using System.IO;                            // 🆕 para File, Directory, Path
using System.Threading.Tasks;               // 🆕 para Task.Run
using System.Windows;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class ConfiguracionViewModel : ObservableObject
    {
        private readonly DatabaseService _dbService;

        // Acción para avisar a la vista que limpie los PasswordBox
        public Action? OnLimpiarPasswordBoxes { get; set; }

        public bool EsAdmin => SessionService.UsuarioActual?.Rol == "Administrador";
        public int PestanaInicial => EsAdmin ? 1 : 0;

        // ══════════════════════════════════════════════════
        //  GESTIÓN DE PERSONAL
        // ══════════════════════════════════════════════════
        [ObservableProperty] private ObservableCollection<Usuario> _listaUsuarios = new();
        [ObservableProperty] private string _nuevoNombre = string.Empty;
        [ObservableProperty] private string _nuevaPasswordAdmin = string.Empty;
        [ObservableProperty] private string _confirmarNuevaPassword = string.Empty;
        [ObservableProperty] private string _nuevoRol = "Tecnico";
        [ObservableProperty] private string _mensajeFormulario = string.Empty;
        [ObservableProperty] private bool _esModoEdicion;
        [ObservableProperty] private bool _esModoReset;
        [ObservableProperty] private Usuario? _usuarioSeleccionado;

        public string TituloFormulario =>
            EsModoReset ? "🔑 RESETEAR CONTRASEÑA" :
            EsModoEdicion ? "✏️ EDITAR USUARIO" :
                            "👥 GESTIÓN DE PERSONAL";

        // ══════════════════════════════════════════════════
        //  MI PERFIL
        // ══════════════════════════════════════════════════
        [ObservableProperty] private string _passwordActual = string.Empty;
        [ObservableProperty] private string _passwordNueva = string.Empty;
        [ObservableProperty] private string _confirmarPassword = string.Empty;
        [ObservableProperty] private string _mensajeError = string.Empty;

        // ══════════════════════════════════════════════════
        //  AJUSTES DEL SISTEMA
        // ══════════════════════════════════════════════════
        [ObservableProperty] private int _diasPurga;
        [ObservableProperty] private string _rutaBackup = string.Empty;
        [ObservableProperty] private string _mensajeAjustes = string.Empty;

        // ══════════════════════════════════════════════════
        //  🔔 AVISOS
        // ══════════════════════════════════════════════════
        [ObservableProperty] private bool _avisosModoPruebas;
        [ObservableProperty] private int _avisosIntervalo;
        [ObservableProperty] private string _mensajeAvisos = string.Empty;

        // ══════════════════════════════════════════════════
        //  🗑️ LIMPIEZA
        // ══════════════════════════════════════════════════
        [ObservableProperty] private string _mensajeLimpieza = string.Empty;
        [ObservableProperty] private bool _limpiezaEnProgreso;

        public ConfiguracionViewModel()
        {
            _dbService = new DatabaseService();
            if (EsAdmin) CargarUsuarios();
            CargarAjustesSistema();
            CargarAvisos();
        }

        private void CargarUsuarios()
        {
            var usuarios = _dbService.GetUsuarios();
            ListaUsuarios = new ObservableCollection<Usuario>(usuarios);
        }

        private void CargarAjustesSistema()
        {
            DiasPurga = Properties.Settings.Default.DiasPurga;
            RutaBackup = Properties.Settings.Default.RutaBackup ?? string.Empty;
        }

        partial void OnEsModoEdicionChanged(bool value) => OnPropertyChanged(nameof(TituloFormulario));
        partial void OnEsModoResetChanged(bool value) => OnPropertyChanged(nameof(TituloFormulario));

        // ══════════════════════════════════════════════════
        //  COMANDOS: FORMULARIO DE USUARIOS
        // ══════════════════════════════════════════════════
        [RelayCommand]
        private void GuardarFormulario()
        {
            MensajeFormulario = string.Empty;

            if (EsModoReset)
            {
                if (UsuarioSeleccionado == null) return;
                if (string.IsNullOrWhiteSpace(NuevaPasswordAdmin))
                { MensajeFormulario = "⚠️ La contraseña no puede estar vacía"; return; }
                if (NuevaPasswordAdmin != ConfirmarNuevaPassword)
                { MensajeFormulario = "⚠️ Las contraseñas no coinciden"; return; }
                if (NuevaPasswordAdmin.Length < 4)
                { MensajeFormulario = "⚠️ Mínimo 4 caracteres"; return; }

                if (_dbService.UpdatePassword(UsuarioSeleccionado.Username, NuevaPasswordAdmin))
                {
                    MessageBox.Show($"Contraseña de '{UsuarioSeleccionado.Username}' actualizada.");
                    CancelarFormulario();
                }
                else MensajeFormulario = "❌ No se pudo actualizar la contraseña";
                return;
            }

            if (string.IsNullOrWhiteSpace(NuevoNombre))
            { MensajeFormulario = "⚠️ El nombre no puede estar vacío"; return; }

            if (EsModoEdicion && UsuarioSeleccionado != null)
            {
                var u = UsuarioSeleccionado;
                var rolAnterior = u.Rol;
                u.Username = NuevoNombre.Trim();
                u.Rol = NuevoRol;

                if (u.Id == SessionService.UsuarioActual?.Id
                    && rolAnterior == "Administrador"
                    && u.Rol != "Administrador"
                    && _dbService.ContarAdminsActivos() <= 1)
                {
                    MensajeFormulario = "❌ No puedes quitarte el rol de Administrador siendo el único";
                    u.Rol = rolAnterior;
                    return;
                }

                if (_dbService.ActualizarUsuario(u)) { CargarUsuarios(); CancelarFormulario(); }
                else MensajeFormulario = "❌ No se pudo actualizar (¿nombre duplicado?)";
                return;
            }

            if (string.IsNullOrWhiteSpace(NuevaPasswordAdmin))
            { MensajeFormulario = "⚠️ La contraseña no puede estar vacía"; return; }
            if (NuevaPasswordAdmin.Length < 4)
            { MensajeFormulario = "⚠️ Mínimo 4 caracteres"; return; }

            var nuevo = new Usuario { Username = NuevoNombre.Trim(), Rol = NuevoRol, Activo = true };
            if (_dbService.RegistrarUsuario(nuevo, NuevaPasswordAdmin))
            {
                CargarUsuarios(); CancelarFormulario();
                MessageBox.Show("Usuario registrado correctamente.");
            }
            else MensajeFormulario = "❌ No se pudo registrar (¿nombre duplicado?)";
        }

        [RelayCommand]
        private void EditarUsuario(Usuario? u)
        {
            if (u == null) return;
            EsModoReset = false; EsModoEdicion = true; UsuarioSeleccionado = u;
            NuevoNombre = u.Username; NuevoRol = u.Rol;
            NuevaPasswordAdmin = string.Empty; ConfirmarNuevaPassword = string.Empty;
            MensajeFormulario = string.Empty; OnLimpiarPasswordBoxes?.Invoke();
        }

        [RelayCommand]
        private void ResetearPassword(Usuario? u)
        {
            if (u == null) return;
            EsModoEdicion = false; EsModoReset = true; UsuarioSeleccionado = u;
            NuevoNombre = u.Username;
            NuevaPasswordAdmin = string.Empty; ConfirmarNuevaPassword = string.Empty;
            MensajeFormulario = string.Empty; OnLimpiarPasswordBoxes?.Invoke();
        }

        [RelayCommand]
        private void CancelarFormulario()
        {
            EsModoEdicion = false; EsModoReset = false; UsuarioSeleccionado = null;
            NuevoNombre = string.Empty; NuevoRol = "Tecnico";
            NuevaPasswordAdmin = string.Empty; ConfirmarNuevaPassword = string.Empty;
            MensajeFormulario = string.Empty; OnLimpiarPasswordBoxes?.Invoke();
        }

        [RelayCommand]
        private void ToggleActivoUsuario(Usuario? u)
        {
            if (u == null) return;
            if (u.Id == SessionService.UsuarioActual?.Id && u.Activo)
            { MessageBox.Show("No puedes desactivar tu propio usuario."); return; }
            if (u.Rol == "Administrador" && u.Activo && _dbService.ContarAdminsActivos() <= 1)
            { MessageBox.Show("No puedes desactivar el último administrador activo."); return; }
            u.Activo = !u.Activo;
            if (!_dbService.ActualizarUsuario(u))
            { u.Activo = !u.Activo; MessageBox.Show("No se pudo cambiar el estado."); return; }
            CargarUsuarios();
        }

        [RelayCommand]
        private void EliminarUsuario(Usuario? u)
        {
            if (u == null) return;
            if (u.Id == SessionService.UsuarioActual?.Id)
            { MessageBox.Show("No puedes eliminar tu propio usuario."); return; }
            if (u.Rol == "Administrador" && _dbService.ContarAdminsActivos() <= 1)
            { MessageBox.Show("No puedes eliminar el último administrador."); return; }

            var res = MessageBox.Show(
                $"¿Eliminar al usuario '{u.Username}'?\n\nPodrás reactivarlo más adelante si te arrepientes.",
                "Confirmar eliminación", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (res != MessageBoxResult.Yes) return;
            if (_dbService.EliminarUsuario(u.Id)) CargarUsuarios();
            else MessageBox.Show("No se pudo eliminar el usuario.");
        }

        // ══════════════════════════════════════════════════
        //  COMANDOS: MI PERFIL
        // ══════════════════════════════════════════════════
        [RelayCommand]
        private void ActualizarMiPassword()
        {
            if (string.IsNullOrWhiteSpace(PasswordNueva))
            { MensajeError = "La nueva contraseña no puede estar vacía."; return; }
            if (PasswordNueva != ConfirmarPassword)
            { MensajeError = "Las contraseñas nuevas no coinciden."; return; }
            if (PasswordNueva.Length < 4)
            { MensajeError = "La contraseña debe tener al menos 4 caracteres."; return; }
            if (SessionService.UsuarioActual == null)
            { MensajeError = "No hay usuario autenticado."; return; }

            bool passwordCorrecta = false;
            try { passwordCorrecta = BCrypt.Net.BCrypt.Verify(PasswordActual, SessionService.UsuarioActual.Password); }
            catch { passwordCorrecta = false; }

            if (!passwordCorrecta) { MensajeError = "La contraseña actual es incorrecta."; return; }

            if (_dbService.UpdatePassword(SessionService.UsuarioActual.Username, PasswordNueva))
            {
                SessionService.UsuarioActual =
                    _dbService.Login(SessionService.UsuarioActual.Username, PasswordNueva)
                    ?? SessionService.UsuarioActual;
                MessageBox.Show("¡Contraseña actualizada con éxito!");
                PasswordActual = PasswordNueva = ConfirmarPassword = string.Empty;
                MensajeError = string.Empty;
                OnLimpiarPasswordBoxes?.Invoke();
            }
            else MensajeError = "No se pudo actualizar la contraseña.";
        }

        // ══════════════════════════════════════════════════
        //  COMANDOS: AJUSTES DEL SISTEMA
        // ══════════════════════════════════════════════════
        [RelayCommand]
        private void GuardarAjustesSistema()
        {
            if (DiasPurga < 7 || DiasPurga > 365)
            { MensajeAjustes = "⚠️ Los días de purga deben estar entre 7 y 365."; return; }
            Properties.Settings.Default.DiasPurga = DiasPurga;
            Properties.Settings.Default.RutaBackup = RutaBackup;
            Properties.Settings.Default.Save();
            MensajeAjustes = "✅ Ajustes guardados correctamente.";
        }

        [RelayCommand]
        private void SeleccionarRutaBackup()
        {
            var dialog = new OpenFolderDialog
            { Title = "Seleccionar carpeta para Backups automáticos", Multiselect = false };
            if (dialog.ShowDialog() == true) RutaBackup = dialog.FolderName;
        }

        [RelayCommand]
        private void PurgarRegistrosAntiguos()
        {
            var dias = Properties.Settings.Default.DiasPurga;
            var resultado = MessageBox.Show(
                $"¿Deseas eliminar permanentemente de la base de datos todos los registros marcados como eliminados hace más de {dias} días?\n\n" +
                "Esto NO borra notas activas, usuarios ni configuración.\n\n" +
                "Esta acción no se puede deshacer.",
                "🧹 Purgar registros antiguos", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (resultado != MessageBoxResult.Yes) return;
            _dbService.LimpiarBorradosAntiguos(dias);
            MensajeAjustes = $"✅ Purga completada. Eliminados los registros borrados hace más de {dias} días.";
        }

        // ══════════════════════════════════════════════════
        //  🧹 ABRIR VENTANA DE LIMPIEZA SELECTIVA POR TABLAS
        // ══════════════════════════════════════════════════
        [RelayCommand]
        private void AbrirLimpiarTablas()
        {
            try
            {
                var ventana = new LimpiarTablasWindow
                {
                    Owner = Application.Current.MainWindow
                };
                ventana.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al abrir la ventana de limpieza:\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ══════════════════════════════════════════════════
        //  🗑️ LIMPIAR TODA LA BASE DE DATOS (ZONA PELIGROSA)
        // ══════════════════════════════════════════════════
        [RelayCommand]
        private async Task LimpiarBaseDatosAsync()
        {
            if (LimpiezaEnProgreso) return;

            try
            {
                // ── SEGURIDAD 1: Diálogo de confirmación ──
                var r1 = MessageBox.Show(
                    "⚠️⚠️⚠️  ATENCIÓN  ⚠️⚠️⚠️\n\n" +
                    "Esto va a BORRAR TODOS LOS DATOS de la aplicación:\n" +
                    "   • Todas las notas\n" +
                    "   • Todos los recordatorios\n" +
                    "   • Todos los usuarios\n" +
                    "   • Todo el historial\n" +
                    "   • Toda la configuración\n\n" +
                    "⚠️ Esta acción NO se puede deshacer desde la app.\n" +
                    "Se hará una copia de seguridad automática antes de borrar.\n\n" +
                    "¿Estás SEGURO de que quieres continuar?",
                    "🗑️ Limpiar TODA la base de datos",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);

                if (r1 != MessageBoxResult.Yes) { MensajeLimpieza = "❌ Operación cancelada"; return; }

                // ── SEGURIDAD 2: Confirmación escrita ──
                var texto = PedirConfirmacionEscrita();
                if (texto == null) return;
                if (texto.Trim().ToUpperInvariant() != "BORRAR TODO")
                {
                    MensajeLimpieza = "❌ Texto incorrecto. Operación cancelada.";
                    MessageBox.Show(
                        "El texto no coincide.\n\n" +
                        "Debes escribir exactamente:  BORRAR TODO\n\n" +
                        "Operación cancelada por seguridad.",
                        "Cancelado", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // ── SEGURIDAD 3: Backup encubierto ──
                LimpiezaEnProgreso = true;
                MensajeLimpieza = "🔄 Haciendo copia de seguridad encubierta...";

                var rutaBackup = HacerBackupEncubierto();
                if (string.IsNullOrEmpty(rutaBackup))
                {
                    MensajeLimpieza = "❌ No se pudo hacer el backup. Operación abortada.";
                    MessageBox.Show(
                        "No se pudo crear la copia de seguridad de emergencia.\n\n" +
                        "La operación se ha ABORTADO para no perder datos.\n\n" +
                        "Revisa el log para más detalles.",
                        "Error crítico", MessageBoxButton.OK, MessageBoxImage.Error);
                    LimpiezaEnProgreso = false;
                    return;
                }

                // ── BORRADO REAL ──
                MensajeLimpieza = "🗑️ Borrando datos...";

                // 1) residencia_pro.db — TODAS las tablas
                await Task.Run(() =>
                {
                    using var db = _dbService.GetConnection();

                    // Tablas hijas primero
                    db.Execute("DELETE FROM RepuestosUsados");
                    db.Execute("DELETE FROM NotasHistorial");

                    // Tablas principales
                    db.Execute("DELETE FROM Notas");
                    db.Execute("DELETE FROM Mantenimientos");
                    db.Execute("DELETE FROM Recordatorios");
                    db.Execute("DELETE FROM Repuestos");
                    db.Execute("DELETE FROM Productos");
                    db.Execute("DELETE FROM PuntosMuestreo");
                    db.Execute("DELETE FROM Contactos");
                    db.Execute("DELETE FROM Ubicaciones");
                    db.Execute("DELETE FROM Usuarios");
                    db.Execute("DELETE FROM Historial");
                    db.Execute("DELETE FROM Configuracion");
                    db.Execute("DELETE FROM Borrados");
                    db.Execute("DELETE FROM TiposUbicacion");

                    // Resetear autoincrementos
                    db.Execute("DELETE FROM sqlite_sequence");
                });

                // 2) residencia_ppcl.db — TODAS las tablas
                try
                {
                    using var ppclDb = App.PpclDatabase.GetConnection();
                    ppclDb.Execute("DELETE FROM PpclPuntosTerminales");
                    ppclDb.Execute("DELETE FROM PpclAperturaSemanal");
                    ppclDb.Execute("DELETE FROM PpclPurgaAcumulador");
                    ppclDb.Execute("DELETE FROM PpclTurbidez");
                    ppclDb.Execute("DELETE FROM PpclCloroPh");
                    ppclDb.Execute("DELETE FROM PpclPurgaMensual");
                    ppclDb.Execute("DELETE FROM PpclDepositosAfch");
                    ppclDb.Execute("DELETE FROM PpclAcumuladorRetorno");
                    ppclDb.Execute("DELETE FROM PpclIncendios");
                    ppclDb.Execute("DELETE FROM sqlite_sequence");
                }
                catch (Exception ex)
                {
                    RotatingFileLogger.Instance.Error($"[LIMPIEZA] Error limpiando PPCL: {ex.Message}");
                }

                // ── LOG ──
                try
                {
                    _dbService.RegistrarLog(
                        "BD_LIMPIADA", "Sistema",
                        $"Base de datos limpiada. Backup previo: {rutaBackup}");
                }
                catch { }

                MensajeLimpieza = "✅ Base de datos limpiada correctamente";

                MessageBox.Show(
                    "✅ Base de datos limpiada.\n\n" +
                    $"📦 Copia de seguridad guardada en:\n{rutaBackup}\n\n" +
                    "La aplicación se cerrará para que puedas iniciar\n" +
                    "de nuevo con una base de datos limpia.",
                    "Limpieza completada", MessageBoxButton.OK, MessageBoxImage.Information);

                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                MensajeLimpieza = $"❌ Error: {ex.Message}";
                MessageBox.Show(
                    $"Error al limpiar la base de datos:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                LimpiezaEnProgreso = false;
            }
        }

        // ══════════════════════════════════════════════════
        //  🔒 PEDIR CONFIRMACIÓN ESCRITA
        // ══════════════════════════════════════════════════
        private string? PedirConfirmacionEscrita()
        {
            var ventana = new Window
            {
                Title = "🔒 Confirmación final",
                Width = 480,
                Height = 300,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(30, 41, 59))
            };

            var panel = new StackPanel { Margin = new Thickness(25) };
            panel.Children.Add(new TextBlock
            {
                Text = "🔒 CONFIRMACIÓN FINAL",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.White,
                Margin = new Thickness(0, 0, 0, 10)
            });
            panel.Children.Add(new TextBlock
            {
                Text = "Para confirmar el borrado, escribe exactamente:",
                FontSize = 13,
                Foreground = System.Windows.Media.Brushes.LightGray,
                Margin = new Thickness(0, 0, 0, 8)
            });
            panel.Children.Add(new TextBlock
            {
                Text = "BORRAR TODO",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.OrangeRed,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 5, 0, 15)
            });

            var txt = new TextBox
            {
                FontSize = 16,
                Padding = new Thickness(8),
                Height = 40,
                Background = System.Windows.Media.Brushes.White
            };
            panel.Children.Add(txt);

            var panelBotones = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };

            var btnCancelar = new Button
            {
                Content = "Cancelar",
                Width = 110,
                Height = 35,
                Margin = new Thickness(0, 0, 10, 0),
                Background = System.Windows.Media.Brushes.Gray,
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0)
            };
            btnCancelar.Click += (s, e) => { ventana.DialogResult = false; ventana.Close(); };

            var btnConfirmar = new Button
            {
                Content = "🗑️ BORRAR",
                Width = 130,
                Height = 35,
                Background = System.Windows.Media.Brushes.DarkRed,
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.Bold
            };
            btnConfirmar.Click += (s, e) => { ventana.DialogResult = true; ventana.Close(); };

            panelBotones.Children.Add(btnCancelar);
            panelBotones.Children.Add(btnConfirmar);
            panel.Children.Add(panelBotones);

            ventana.Content = panel;
            txt.Focus();

            var resultado = ventana.ShowDialog();
            return resultado == true ? txt.Text : null;
        }

        // ══════════════════════════════════════════════════
        //  💾 BACKUP DE EMERGENCIA
        // ══════════════════════════════════════════════════
        private string? HacerBackupEncubierto()
        {
            try
            {
                string carpeta = Properties.Settings.Default.RutaBackup ?? "";
                if (string.IsNullOrWhiteSpace(carpeta) || !Directory.Exists(carpeta))
                {
                    var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    carpeta = Path.Combine(docs, "ResidenciaMantenimiento", "BackupsEmergencia");
                }
                if (!Directory.Exists(carpeta)) Directory.CreateDirectory(carpeta);

                var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var rutaFinal = Path.Combine(carpeta, $"EMERGENCIA_ANTES_BORRADO_{timestamp}.db");

                var rutaDb = _dbService.GetDatabasePath();
                if (!File.Exists(rutaDb)) return rutaFinal + " (sin BD previa)";

                File.Copy(rutaDb, rutaFinal, overwrite: false);

                var info = new FileInfo(rutaFinal);
                if (!info.Exists || info.Length == 0)
                    throw new Exception("El backup quedó vacío");

                RotatingFileLogger.Instance.Info(
                    $"[LIMPIEZA] Backup de emergencia: {rutaFinal} ({info.Length} bytes)");

                return rutaFinal;
            }
            catch (Exception ex)
            {
                try
                {
                    RotatingFileLogger.Instance.Error(
                        $"[LIMPIEZA] Error backup emergencia: {ex.Message}");
                }
                catch { }
                return null;
            }
        }

        // ══════════════════════════════════════════════════
        //  COMANDOS: BACKUP
        // ══════════════════════════════════════════════════
        [RelayCommand]
        private void HacerBackupAhora()
        {
            try
            {
                var service = new BackupService();
                var result = service.HacerBackup();
                if (result.Exito)
                {
                    var msg = $"✅ Backup completado\n\n" +
                              $"📁 {result.CarpetaDestino}\n" +
                              $"📊 {result.BasesRespaldadas} base(s) · {BackupService.FormatearTamano(result.TamanoTotalBytes)}";
                    if (result.Errores.Count > 0)
                        msg += $"\n\n⚠️ {result.Errores.Count} error(es):\n" + string.Join("\n", result.Errores);
                    MessageBox.Show(msg, "Backup", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else MessageBox.Show($"❌ {result.Mensaje}", "Backup", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Error al hacer backup:\n{ex.Message}", "Backup",
                                MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void AbrirCarpetaBackups()
        {
            try
            {
                var carpeta = BackupService.GetBackupFolder();
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                { FileName = carpeta, UseShellExecute = true });
            }
            catch (Exception ex)
            { MessageBox.Show($"No se pudo abrir la carpeta:\n{ex.Message}"); }
        }

        // ══════════════════════════════════════════════════
        //  🔔 AVISOS: MODO PRUEBAS + INTERVALO
        // ══════════════════════════════════════════════════
        private void CargarAvisos()
        {
            try
            {
                AvisosModoPruebas = ConfiguracionAvisos.ModoPruebas;
                AvisosIntervalo = ConfiguracionAvisos.IntervaloComprobacionSegundos;
            }
            catch (Exception ex)
            { System.Diagnostics.Debug.WriteLine($"Error cargando avisos: {ex.Message}"); }
        }

        partial void OnAvisosModoPruebasChanged(bool value)
        {
            try
            {
                ConfiguracionAvisos.ModoPruebas = value;
                var nuevoIntervalo = value ? 15 : 300;
                AvisosIntervalo = nuevoIntervalo;
                ConfiguracionAvisos.IntervaloComprobacionSegundos = nuevoIntervalo;
                App.NotificationSys?.ReiniciarTimer();
                MensajeAvisos = value
                    ? "🧪 Modo pruebas ACTIVADO · Pausas cortas (1m / 2m / 5m)"
                    : "✅ Modo pruebas DESACTIVADO · Pausas normales";
            }
            catch (Exception ex) { MensajeAvisos = $"❌ Error: {ex.Message}"; }
        }

        partial void OnAvisosIntervaloChanged(int value)
        {
            if (value <= 0) return;
            try
            {
                ConfiguracionAvisos.IntervaloComprobacionSegundos = value;
                App.NotificationSys?.ReiniciarTimer();
                MensajeAvisos = $"✅ Intervalo actualizado a {value} segundos";
            }
            catch (Exception ex) { MensajeAvisos = $"❌ Error: {ex.Message}"; }
        }

        [RelayCommand]
        private void GuardarAvisos()
        {
            try
            {
                ConfiguracionAvisos.ModoPruebas = AvisosModoPruebas;
                ConfiguracionAvisos.IntervaloComprobacionSegundos = AvisosIntervalo;
                App.NotificationSys?.ReiniciarTimer();
                MensajeAvisos = "✅ Ajustes de avisos guardados";
            }
            catch (Exception ex) { MensajeAvisos = $"❌ Error: {ex.Message}"; }
        }
    }
}