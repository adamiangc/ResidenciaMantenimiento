using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;
using ResidenciaMantenimiento.Services;
using ResidenciaMantenimiento.Views;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        [ObservableProperty] private ObservableObject? _currentView;
        [ObservableProperty] private string _displayName = SessionService.UsuarioActual?.Username ?? "Invitado";
        [ObservableProperty] private string _userRol = SessionService.UsuarioActual?.Rol ?? "Invitado";
        [ObservableProperty] private string _currentTime = DateTime.Now.ToString("HH:mm:ss");
        [ObservableProperty] private string _fechaHoraTexto = DateTime.Now.ToString("ddd dd/MM/yyyy · HH:mm:ss", new System.Globalization.CultureInfo("es-ES"));

        [ObservableProperty] private double _menuWidth = 70;
        [ObservableProperty] private bool _isMenuCollapsed = true; // Estado real (fijo)

        // Esta propiedad controla si el texto se ve (ya sea por ratón o por botón)
        [ObservableProperty] private bool _isTextVisible = false;
        [ObservableProperty] private bool _hayDatosNuevos = false;
        public RotatingFileLogger Logger => RotatingFileLogger.Instance;

        public bool EsAdmin => string.Equals(SessionService.UsuarioActual?.Rol, "Administrador", StringComparison.OrdinalIgnoreCase);



        // Cada vez que navegues, esta propiedad dirá el nombre de la vista
        public string CurrentViewName => CurrentView?.GetType().Name ?? "";

        // --- DECLARACIÓN DE CAMPOS (Esto soluciona tus errores) ---
        private readonly DatabaseService _db;
        private readonly SyncServerService _syncService;

      

      
     

        public MainViewModel()
        {
            // 1. Configuración de datos e identidad
            _db = App.Database;
            var usuario = SessionService.UsuarioActual;
            UserRol = usuario?.Rol ?? "Invitado";
            DisplayName = usuario?.Username ?? "Invitado";

            // 2. Inicialización de UI
            ShowBienvenida();

            // 3. Reloj
            DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += (s, e) =>
            {
                var ahora = DateTime.Now;
                var culturaEs = new System.Globalization.CultureInfo("es-ES");
                CurrentTime = ahora.ToString("HH:mm:ss");
                FechaHoraTexto = ahora.ToString("dddd dd/MM/yyyy · HH:mm:ss", culturaEs);
            };
            timer.Start();

            // El servidor ahora se gestiona desde App.SyncServer y se inicia manualmente 
            // desde la vista de Sincronización para mayor estabilidad.
            _syncService = App.SyncServer!;

            // 🆕 Suscribirse al evento de datos actualizados del servidor
            if (_syncService != null)
            {
                _syncService.DatosActualizados += () =>
                {
                    try
                    {
                        Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
                        {
                            HayDatosNuevos = true;
                        }));
                    }
                    catch { /* app cerrando o dispatcher nulo */ }
                };
            }

            Logger.Log("MainViewModel cargado");

           
        }

        private void MostrarInfoSincronizacion()
        {
            // Obtenemos la IP local del PC para que el usuario sepa qué poner en la web
            string ipLocal = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName())
                .AddressList.FirstOrDefault(ip => ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?
                .ToString() ?? "127.0.0.1";

            MessageBox.Show($"Servidor activo.\n\nEn la Web, introduce esta IP:\n{ipLocal}\n\nPuerto: 9888",
                            "Sincronización Local",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
        }


        [RelayCommand]
        private void ToggleMenu()
        {
            IsMenuCollapsed = !IsMenuCollapsed;
            MenuWidth = IsMenuCollapsed ? 70 : 240;
            IsTextVisible = !IsMenuCollapsed; // Si no está colapsado, texto visible
        }

        [RelayCommand]
        private void MenuMouseEnter()
        {
            if (IsMenuCollapsed)
            {
                MenuWidth = 240;
                IsTextVisible = true; // Mostramos texto al entrar
            }
        }

        [RelayCommand]
        private void MenuMouseLeave()
        {
            if (IsMenuCollapsed)
            {
                MenuWidth = 70;
                IsTextVisible = false; // Ocultamos texto al salir
            }
        }

        private void Navegar(ObservableObject nuevaVista)
        {
            // 🆕 Si la vista actual tiene cambios sin guardar, preguntar antes de salir
            if (CurrentView is IViewModelConCambiosSinGuardar vmConCambios
                && vmConCambios.HayCambiosSinGuardar)
            {
                var result = MessageBox.Show(
                    "Hay cambios SIN GUARDAR en la vista actual.\n\n" +
                    "¿Qué quieres hacer?\n\n" +
                    "· Sí → Guardar y salir\n" +
                    "· No → Salir sin guardar (se perderán los cambios)\n" +
                    "· Cancelar → Seguir editando",
                    "Cambios sin guardar",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Cancel)
                    return; // No navegar

                if (result == MessageBoxResult.Yes)
                {
                    // Intentar guardar
                    if (!vmConCambios.GuardarCambiosPendientes())
                    {
                        // Si el guardado falla, no navegamos
                        MessageBox.Show(
                            "No se pudieron guardar los cambios. Se cancela la salida.",
                            "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }
                // Si es "No" → seguimos, se pierden los cambios
            }

            CurrentView = nuevaVista;
            OnPropertyChanged(nameof(CurrentViewName));

            HayDatosNuevos = false;

            // Opcional: Si quieres que se cierre solo al hacer clic
            if (IsMenuCollapsed)
            {
                MenuWidth = 70;
                IsTextVisible = false;
            }
        }

        // --- EL RESTO DEL CÓDIGO (Rutas, Logout, etc) SE MANTIENE IGUAL ---
        partial void OnCurrentViewChanged(ObservableObject? value)
        {
            if (value == null) return;
            if (value is BienvenidaViewModel bvm) bvm.RefreshData();
            else if (value is CalendarioViewModel cvm) cvm.GenerarCalendario();
            else if (value is HistorialViewModel hvm) hvm.CargarHistorial();
           // else if (value is MantenimientosViewModel mvm) mvm.CargarDatos();
        }

        [RelayCommand] public void ShowBienvenida() => Navegar(new BienvenidaViewModel());
        [RelayCommand] public void ShowUbicaciones() => Navegar(new UbicacionesViewModel());

        [RelayCommand]
        public void ShowMantenimientos()
        {
            var vm = new MantenimientosViewModel(this);
          
            Navegar(vm);
        }
        [RelayCommand] public void ShowInventario() => Navegar(new InventarioViewModel());
        [RelayCommand] public void ShowCalendario() => Navegar(new CalendarioViewModel());
        [RelayCommand] public void ShowHistorial() => Navegar(new HistorialViewModel());
        [RelayCommand] public void ShowConfiguracion() => Navegar(new ConfiguracionViewModel());
        [RelayCommand] public void ShowInformes() => Navegar(new InformesViewModel());
        [RelayCommand] public void ShowEstadisticas() => Navegar(new EstadisticasViewModel());
        [RelayCommand] public void ShowRecordatorios() => Navegar(new RecordatoriosViewModel());
        [RelayCommand] public void ShowRecordatoriosConId(int id)
        {
            Navegar(new RecordatoriosViewModel(id));
        }
        [RelayCommand] public void ShowSincronizacion() => Navegar(new SincronizacionViewModel());
        [RelayCommand] public void ShowContactos() => Navegar(new ContactosViewModel());
        [RelayCommand] public void ShowPpcl() => Navegar(new PpclViewModel());
        [RelayCommand] public void ShowControlSeguridad() => Navegar(new ControlSeguridadViewModel());
        [RelayCommand] public void ShowProductos() => Navegar(new ProductosViewModel());
        [RelayCommand] public void ShowNotas() => Navegar(new NotasViewModel());
        // 🆕 Ir a Notas y seleccionar la nota
        [RelayCommand]
        public void ShowNotasConId(int id)
        {
            Navegar(new NotasViewModel(id));
        }

        // 🆕 Ir a Inventario y seleccionar el repuesto
        [RelayCommand]
        public void ShowInventarioConId(int id)
        {
            Navegar(new InventarioViewModel(id));
        }

        // 🆕 Ir a Mantenimientos y seleccionar la tarea
        [RelayCommand]
        public void ShowMantenimientosConId(int id)
        {
            Navegar(new MantenimientosViewModel(this, id));
        }



        [RelayCommand]
        private void Logout()
        {
            var result = MessageBox.Show("¿Desea salir de la sesión actual?", "Salir de Sesión", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.No) return;
            SessionService.UsuarioActual = null;
            var loginView = new LoginView();
            loginView.Show();
            var principal = Application.Current.Windows.Cast<Window>().FirstOrDefault(w => w is MainWindow);
            if (principal != null) principal.Close();
            Application.Current.MainWindow = loginView;
        }

        [RelayCommand]
        private void SalirApp()
        {
            // Preguntamos por seguridad
            var resultado = MessageBox.Show("¿Está seguro de que desea salir de la aplicación?",
                                           "Confirmar Salida",
                                           MessageBoxButton.YesNo,
                                           MessageBoxImage.Question);

            if (resultado == MessageBoxResult.Yes)
            {
                // Esto cierra todos los procesos y ventanas de la aplicación
                Application.Current.Shutdown();
            }
        }



        // Método para mostrar confirmación (se puede usar desde cualquier ViewModel)
        public async Task<bool> MostrarConfirmacion(string mensaje)
        {
            var dialog = new ConfirmacionDialog { Mensaje = mensaje };
            var result = await DialogHost.Show(dialog, "RootDialog");
            return result is bool b && b;
        }

        [RelayCommand]
        private void RefrescarVistaActual()
        {
            // Construye una instancia nueva de la vista actual.
            // Navegar() se encarga del aviso de "cambios sin guardar",
            // de OnCurrentViewChanged y de resetear HayDatosNuevos.
            ObservableObject? nuevaVista = CurrentView switch
            {
                BienvenidaViewModel => new BienvenidaViewModel(),
                MantenimientosViewModel => new MantenimientosViewModel(this),
                InventarioViewModel => new InventarioViewModel(),
                UbicacionesViewModel => new UbicacionesViewModel(),
                RecordatoriosViewModel => new RecordatoriosViewModel(),
                CalendarioViewModel => new CalendarioViewModel(),
                EstadisticasViewModel => new EstadisticasViewModel(),
                ContactosViewModel => new ContactosViewModel(),
                ProductosViewModel => new ProductosViewModel(),
                PpclViewModel => new PpclViewModel(),
                NotasViewModel => new NotasViewModel(),
                HistorialViewModel => new HistorialViewModel(),
                InformesViewModel => new InformesViewModel(),
                SincronizacionViewModel => new SincronizacionViewModel(),
                ConfiguracionViewModel => new ConfiguracionViewModel(),
                ControlSeguridadViewModel => new ControlSeguridadViewModel(),
                _ => null
            };

            if (nuevaVista == null)
            {
                HayDatosNuevos = false;
                return;
            }

            Navegar(nuevaVista);
        }






        [RelayCommand]
        private void TerminarAplicacion() => Application.Current.Shutdown();
    }
}