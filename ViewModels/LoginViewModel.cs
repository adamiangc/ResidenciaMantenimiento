using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System.Windows;
using System.Linq;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class LoginViewModel : ObservableObject
    {
        private readonly DatabaseService _dbService;

        [ObservableProperty] private string _nombreUsuario = string.Empty;
        [ObservableProperty] private string _password = string.Empty;
        [ObservableProperty] private string _confirmarPassword = string.Empty;
        [ObservableProperty] private string _mensajeError = string.Empty;

        /// <summary>
        /// True la primera vez que se abre la app (no hay usuarios en BD).
        /// Cambia la pantalla a modo "crear administrador".
        /// </summary>
        [ObservableProperty] private bool _esPrimerArranque;

        public LoginViewModel()
        {
            _dbService = new DatabaseService();
            EsPrimerArranque = !_dbService.ExisteAlgunUsuario();
        }

        [RelayCommand]
        private void Ingresar()
        {
            // Modo "primer arranque": crea el admin y entra directamente
            if (EsPrimerArranque)
            {
                CrearAdminInicial();
                return;
            }

            // Login normal
            if (string.IsNullOrEmpty(NombreUsuario) || string.IsNullOrEmpty(Password))
            {
                MensajeError = "Ingrese usuario y contraseña";
                return;
            }

            var usuario = _dbService.Login(NombreUsuario.Trim(), Password);

            if (usuario != null)
                AbrirMainWindow(usuario);
            else
                MensajeError = "Usuario o contraseña incorrectos";
        }

        private void CrearAdminInicial()
        {
            if (string.IsNullOrWhiteSpace(NombreUsuario) || string.IsNullOrWhiteSpace(Password))
            {
                MensajeError = "Rellena usuario, contraseña y confirmación";
                return;
            }

            if (Password != ConfirmarPassword)
            {
                MensajeError = "Las contraseñas no coinciden";
                return;
            }

            if (Password.Length < 4)
            {
                MensajeError = "La contraseña debe tener al menos 4 caracteres";
                return;
            }

            var admin = new Usuario
            {
                Username = NombreUsuario.Trim(),
                Rol = "Administrador",
                Activo = true
            };

            if (!_dbService.RegistrarUsuario(admin, Password))
            {
                MensajeError = "No se pudo crear el administrador. Revisa el log.";
                return;
            }

            // Autologueo tras crearlo
            var creado = _dbService.Login(admin.Username, Password);
            if (creado != null)
            {
                RotatingFileLogger.Instance.Info($"[LOGIN] Administrador inicial '{admin.Username}' creado.");
                AbrirMainWindow(creado);
            }
            else
            {
                MensajeError = "Admin creado, pero no se pudo iniciar sesión. Reinicia la app.";
            }
        }

        private void AbrirMainWindow(Usuario usuario)
        {
            SessionService.UsuarioActual = usuario;

            var nuevoVM = new MainViewModel();

            if (Application.Current is App miApp)
                miApp.MainVM = nuevoVM;

            var mainWindow = new MainWindow();
            mainWindow.DataContext = nuevoVM;

            // 🆕 Mostrar la ventana primero
            mainWindow.Show();

            // 🆕 Registrar la ventana en el servicio del tray
            App.TrayIcon?.RegistrarVentanaPrincipal(mainWindow);

            foreach (Window win in Application.Current.Windows.Cast<Window>().ToList())
            {
                if (win != mainWindow) win.Close();
            }

            Application.Current.MainWindow = mainWindow;

            // 🆕 Arrancar notificaciones DESPUÉS de mostrar la ventana
            // (se encarga el propio App.ArrancarNotificaciones de esperar al Loaded)
            App.ArrancarNotificaciones(mainWindow);
        }
        [RelayCommand]
        private void Salir()
        {
            Application.Current.Shutdown();
        }
    }
}