using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using ResidenciaMantenimiento.Views;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class PpclViewModel : ObservableObject, IViewModelConCambiosSinGuardar
    {
        private readonly DatabaseService _db;
        private readonly PpclDatabaseService _ppclDb;
        private string _mesAnterior = "";

        public List<string> MesesDisponibles { get; } = new()
        {
            "ENERO", "FEBRERO", "MARZO", "ABRIL", "MAYO", "JUNIO",
            "JULIO", "AGOSTO", "SEPTIEMBRE", "OCTUBRE", "NOVIEMBRE", "DICIEMBRE"
        };

        [ObservableProperty] private string _mesSeleccionado = "";
        [ObservableProperty] private string _operario = "";
        [ObservableProperty] private string _firmaResponsable = "";
        [ObservableProperty] private List<string> _listaUbicaciones = new();

        [ObservableProperty] private ObservableCollection<PpclPuntoTerminal> _puntosTerminales = new();
        [ObservableProperty] private ObservableCollection<PpclAperturaSemanal> _aperturaSemanal = new();
        [ObservableProperty] private ObservableCollection<PpclPurgaAcumulador> _purgaAcumulador = new();
        [ObservableProperty] private ObservableCollection<PpclTurbidez> _turbidez = new();
        [ObservableProperty] private ObservableCollection<PpclCloroPh> _cloroPh = new();
        [ObservableProperty] private ObservableCollection<PpclPurgaMensual> _purgaMensual = new();
        [ObservableProperty] private ObservableCollection<PpclDepositoAfch> _depositosAfch = new();
        [ObservableProperty] private ObservableCollection<PpclAcumuladorRetorno> _acumuladorRetorno = new();
        [ObservableProperty] private ObservableCollection<PpclIncendios> _incendios = new();
        [ObservableProperty] private PuntoMuestreo? _puntoMuestreoSeleccionado;

        // ═══════════════════════════════════════════════════════
        //  🆕 Aviso de cambios sin guardar
        // ═══════════════════════════════════════════════════════
        [ObservableProperty] private bool _hayCambiosSinGuardar;

        public bool GuardarCambiosPendientes()
        {
            try
            {
                GuardarTodo();
                HayCambiosSinGuardar = false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public ObservableCollection<PuntoMuestreo> PuntosMuestreo { get; set; }
       
        public ICommand AgregarPuntoATablaCommand { get; }
        public ICommand QuitarPuntoDeTablaCommand { get; }
        public ICommand GestionarPuntosCommand { get; }

        public PpclViewModel()
        {
           
            _db = App.Database;
            _ppclDb = new PpclDatabaseService();
            PuntosMuestreo = new ObservableCollection<PuntoMuestreo>(_db.GetPuntosMuestreo());
          
            AgregarPuntoATablaCommand = new RelayCommand(AgregarPuntoATabla);
            QuitarPuntoDeTablaCommand = new RelayCommand<PpclPuntoTerminal>(QuitarPuntoDeTabla);
            GestionarPuntosCommand = new RelayCommand(AbrirGestionPuntos);
            CargarUbicaciones();

            // 🆕 Asignar el mes AL FINAL para que solo dispare UNA carga,
            //    y no llamar a CargarDatosIniciales() explícitamente.
            //    El setter de MesSeleccionado ya lo hace a través de OnMesSeleccionadoChanged.
            // Forzar cultura española para que "MMMM" devuelva OCTUBRE y no OCTOBER
            var culturaEs = new System.Globalization.CultureInfo("es-ES");
            var mesActual = DateTime.Now.ToString("MMMM", culturaEs).ToUpper();

            // Fallback por si no coincide con la lista (raro, pero por seguridad)
            if (!MesesDisponibles.Contains(mesActual))
                mesActual = MesesDisponibles[0];

            MesSeleccionado = mesActual;
        }

      

        private void CargarUbicaciones()
        {
            var ubi = _db.GetUbicacionesActivas();
            ListaUbicaciones = ubi.Select(u => u.Nombre).ToList();
        }

        private void CargarDatosIniciales()
        {
            // 1. Asegurar puntos de muestreo por defecto (igual que ahora)
            var puntosMuestreo = _db.GetPuntosMuestreo();
            if (!puntosMuestreo.Any())
            {
                var nombresPorDefecto = new[]
                {
            "Habitación 104 - LAVABO", "Habitación 104 - DUCHA",
            "Habitación 109 - LAVABO", "Habitación 109 - DUCHA",
            "Habitación 204 - LAVABO", "Habitación 204 - DUCHA",
            "Habitación 209 - LAVABO", "Habitación 209 - DUCHA",
            "Habitación 223 - LAVABO", "Habitación 223 - DUCHA",
            "Enfermería Lavabo", "Cocina - Fregadero"
        };
                foreach (var nombre in nombresPorDefecto)
                {
                    _db.AddPuntoMuestreo(new PuntoMuestreo
                    {
                        Nombre = nombre,
                        Uuid = Guid.NewGuid().ToString(),
                        IsDeleted = false,
                        FechaModificacion = DateTime.Now
                    });
                }
                puntosMuestreo = _db.GetPuntosMuestreo();
            }

            var ppclDb = new PpclDatabaseService();   // 🆕

            // ── 2. Cargar las 9 tablas con sus datos reales ──

            // Tabla 1 — Puntos Terminales
            // Ya NO se vuelca todo el catálogo. Solo se cargan las filas que YA están
            // guardadas en BD para ese mes (las que el usuario añadió a mano con el combo).
            var datosTerminales = ppclDb.GetPpclPuntosTerminales(MesSeleccionado);

            // Rellenar el nombre visible de cada fila (para no mostrar solo el Id)
            var dictNombres = puntosMuestreo.ToDictionary(p => p.Id, p => p.Nombre);
            foreach (var d in datosTerminales)
            {
                d.NombrePunto = dictNombres.TryGetValue(d.PuntoMuestreoId, out var n)
                    ? n
                    : $"(punto {d.PuntoMuestreoId} no encontrado)";
            }

            PuntosTerminales = new ObservableCollection<PpclPuntoTerminal>(datosTerminales);

            // Tabla 2 — Apertura Semanal
            var datosApertura = ppclDb.GetAperturaSemanal(MesSeleccionado);
            AperturaSemanal = new ObservableCollection<PpclAperturaSemanal>(
                Enumerable.Range(1, 4).Select(i =>
                {
                    var semana = i.ToString();
                    return datosApertura.FirstOrDefault(d => d.Semana == semana)
                        ?? new PpclAperturaSemanal { Semana = semana, Mes = MesSeleccionado };
                }));

            // Tabla 3 — Purga Acumulador
            var datosPurga = ppclDb.GetPurgaAcumulador(MesSeleccionado);
            PurgaAcumulador = new ObservableCollection<PpclPurgaAcumulador>(
                Enumerable.Range(1, 4).Select(i =>
                {
                    var semana = i.ToString();
                    return datosPurga.FirstOrDefault(d => d.Semana == semana)
                        ?? new PpclPurgaAcumulador { Semana = semana, Mes = MesSeleccionado };
                }));

            // Tabla 4 — Turbidez
            var datosTurbidez = ppclDb.GetTurbidez(MesSeleccionado);
            Turbidez = new ObservableCollection<PpclTurbidez>(
                Enumerable.Range(1, 4).Select(i =>
                {
                    var semana = i.ToString();
                    return datosTurbidez.FirstOrDefault(d => d.Semana == semana)
                        ?? new PpclTurbidez { Semana = semana, Mes = MesSeleccionado };
                }));

           
            // Tabla 5 — Cloro / pH (variable, sin fila por defecto)
            var datosCloroPh = ppclDb.GetCloroPh(MesSeleccionado);
            CloroPh = new ObservableCollection<PpclCloroPh>(datosCloroPh);

            // Tabla 6 — Purga Mensual (sin fila por defecto)
            var datosPurgaMes = ppclDb.GetPurgaMensual(MesSeleccionado);
            PurgaMensual = new ObservableCollection<PpclPurgaMensual>(datosPurgaMes);

            // Tabla 7 — Depósitos AFCH
            var datosDepositos = ppclDb.GetDepositosAfch(MesSeleccionado);
            DepositosAfch = new ObservableCollection<PpclDepositoAfch>(
                Enumerable.Range(1, 4).Select(i =>
                {
                    var semana = i.ToString();
                    return datosDepositos.FirstOrDefault(d => d.Semana == semana)
                        ?? new PpclDepositoAfch { Semana = semana, Mes = MesSeleccionado };
                }));

           
            // Tabla 8 — Acumulador y Retorno (variable, sin fila por defecto)
            var datosAcum = ppclDb.GetAcumuladorRetorno(MesSeleccionado);
            AcumuladorRetorno = new ObservableCollection<PpclAcumuladorRetorno>(datosAcum);

            // Tabla 9 — Incendios (sin fila por defecto)
            var datosIncendios = ppclDb.GetIncendios(MesSeleccionado);
            Incendios = new ObservableCollection<PpclIncendios>(datosIncendios);

           
        }

        [RelayCommand]
        private void GuardarTodo()
        {
            try
            {
                var ppclDb = new PpclDatabaseService(); // Asegúrate de que esta clase exista
                ppclDb.GuardarPuntosTerminales(PuntosTerminales.ToList(), MesSeleccionado);
                ppclDb.GuardarAperturaSemanal(AperturaSemanal.ToList(), MesSeleccionado);
                ppclDb.GuardarPurgaAcumulador(PurgaAcumulador.ToList(), MesSeleccionado);
                ppclDb.GuardarTurbidez(Turbidez.ToList(), MesSeleccionado);
                ppclDb.GuardarCloroPh(CloroPh.ToList(), MesSeleccionado);
                ppclDb.GuardarPurgaMensual(PurgaMensual.ToList(), MesSeleccionado);
                ppclDb.GuardarDepositosAfch(DepositosAfch.ToList(), MesSeleccionado);
                ppclDb.GuardarAcumuladorRetorno(AcumuladorRetorno.ToList(), MesSeleccionado);
                ppclDb.GuardarIncendios(Incendios.ToList(), MesSeleccionado);

                MessageBox.Show($"Datos de {MesSeleccionado} guardados correctamente.", "PPCL", MessageBoxButton.OK, MessageBoxImage.Information);
                HayCambiosSinGuardar = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al guardar: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    
        [RelayCommand]
        private void RecargarDesdeBD()
        {
            if (MessageBox.Show(
                "¿Recargar los datos desde la base de datos?\n\nSe perderán los cambios NO guardados.",
                "PPCL", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            CargarDatosIniciales();
            HayCambiosSinGuardar = false;
            MessageBox.Show("Datos recargados desde la BD.",
                "PPCL", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // ============================================
        // BORRAR DATOS DE UNA FILA (una a una)
        // ============================================

        // ===== TABLA 1 · Puntos Terminales (fija) =====
        [RelayCommand]
        private void BorrarPuntoTerminal(PpclPuntoTerminal fila)
        {
            if (fila == null) return;
            if (MessageBox.Show("¿Borrar los datos de esta fila?", "PPCL",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            fila.Fecha = "";
            fila.TFria = "";
            fila.TCal = "";
            fila.Cloro = "";
            fila.Estado = "OK";
            fila.Observaciones = "";
            fila.Firma = "";

            if (fila.Id > 0) _ppclDb.VaciarPuntoTerminal(fila.Id);
        }

        // ===== TABLA 2 · Apertura Semanal (fija) =====
        [RelayCommand]
        private void BorrarAperturaSemanal(PpclAperturaSemanal fila)
        {
            if (fila == null) return;
            if (MessageBox.Show($"¿Borrar los datos de la Semana {fila.Semana}?", "PPCL",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            fila.Fecha = "";
            fila.Observaciones = "";
            fila.Medidas = "";
            fila.Estado = "OK";
            fila.PuntosAbiertos = "";
            fila.Firma = "";

            if (fila.Id > 0) _ppclDb.VaciarAperturaSemanal(fila.Id);
        }

        // ===== TABLA 3 · Purga Acumulador (fija) =====
        [RelayCommand]
        private void BorrarPurgaAcumulador(PpclPurgaAcumulador fila)
        {
            if (fila == null) return;
            if (MessageBox.Show($"¿Borrar los datos de la Semana {fila.Semana}?", "PPCL",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            fila.Fecha = "";
            fila.Observaciones = "";
            fila.Medidas = "";
            fila.Estado = "OK";
            fila.Firma = "";

            if (fila.Id > 0) _ppclDb.VaciarPurgaAcumulador(fila.Id);
        }

        // ===== TABLA 4 · Turbidez (fija) =====
        [RelayCommand]
        private void BorrarTurbidez(PpclTurbidez fila)
        {
            if (fila == null) return;
            if (MessageBox.Show($"¿Borrar los datos de la Semana {fila.Semana}?", "PPCL",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            fila.Fecha = "";
            fila.TurbidezFria = "";
            fila.TurbidezCal = "";
            fila.PuntoRevisado = "";
            fila.Medidas = "";
            fila.Estado = "OK";
            fila.Firma = "";

            if (fila.Id > 0) _ppclDb.VaciarTurbidez(fila.Id);
        }

        // ===== TABLA 5 · Cloro/pH (variable) =====
        [RelayCommand]
        private void BorrarCloroPh(PpclCloroPh fila)
        {
            if (fila == null) return;
            if (MessageBox.Show("¿Borrar esta fila entera?", "PPCL",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            if (fila.Id > 0) _ppclDb.BorrarCloroPh(fila.Id);
            CloroPh.Remove(fila);
        }

        [RelayCommand]
        private void AgregarCloroPh()
        {
            CloroPh.Add(new PpclCloroPh { Mes = MesSeleccionado, Estado = "OK" });
        }

        // ===== TABLA 6 · Purga Mensual (variable) =====
        [RelayCommand]
        private void BorrarPurgaMensual(PpclPurgaMensual fila)
        {
            if (fila == null) return;
            if (MessageBox.Show("¿Borrar esta fila entera?", "PPCL",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            if (fila.Id > 0) _ppclDb.BorrarPurgaMensual(fila.Id);
            PurgaMensual.Remove(fila);
        }

        [RelayCommand]
        private void AgregarPurgaMensual()
        {
            PurgaMensual.Add(new PpclPurgaMensual { Mes = MesSeleccionado, Estado = "OK" });
        }

        // ===== TABLA 7 · Depósitos AFCH (fija) =====
        [RelayCommand]
        private void BorrarDepositoAfch(PpclDepositoAfch fila)
        {
            if (fila == null) return;
            if (MessageBox.Show($"¿Borrar los datos de la Semana {fila.Semana}?", "PPCL",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            fila.Fecha = "";
            fila.Temperatura = "";
            fila.Deposito = "";
            fila.Medidas = "";
            fila.Estado = "OK";
            fila.Firma = "";

            if (fila.Id > 0) _ppclDb.VaciarDepositoAfch(fila.Id);
        }

        // ===== TABLA 8 · Acumulador/Retorno (variable) =====
        [RelayCommand]
        private void BorrarAcumuladorRetorno(PpclAcumuladorRetorno fila)
        {
            if (fila == null) return;
            if (MessageBox.Show("¿Borrar esta fila entera?", "PPCL",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            if (fila.Id > 0) _ppclDb.BorrarAcumuladorRetorno(fila.Id);
            AcumuladorRetorno.Remove(fila);
        }

        [RelayCommand]
        private void AgregarAcumuladorRetorno()
        {
            AcumuladorRetorno.Add(new PpclAcumuladorRetorno { Mes = MesSeleccionado, Estado = "OK" });
        }

        // ===== TABLA 9 · Incendios (variable) =====
        [RelayCommand]
        private void BorrarIncendio(PpclIncendios fila)
        {
            if (fila == null) return;
            if (MessageBox.Show("¿Borrar esta fila entera?", "PPCL",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            if (fila.Id > 0) _ppclDb.BorrarIncendio(fila.Id);
            Incendios.Remove(fila);
        }

        [RelayCommand]
        private void AgregarIncendio()
        {
            Incendios.Add(new PpclIncendios { Mes = MesSeleccionado, Estado = "OK" });
        }
        partial void OnMesSeleccionadoChanged(string value)
        {
            if (string.IsNullOrEmpty(value)) return;

            // 1. Si había un mes anterior y es distinto, guardar sus datos
            if (!string.IsNullOrEmpty(_mesAnterior) && _mesAnterior != value)
            {
                GuardarDatosDelMes(_mesAnterior);
            }

            // 2. Cargar los datos del nuevo mes
            CargarDatosIniciales();

            // 3. Recordar el mes actual como "anterior" para la próxima vez
            _mesAnterior = value;
            HayCambiosSinGuardar = false;
        }

        private void AgregarPuntoATabla()
        {
            if (PuntoMuestreoSeleccionado == null)
            {
                MessageBox.Show("Selecciona un punto de la lista.", "PPCL",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Evitar duplicados en el mismo mes
            if (PuntosTerminales.Any(p => p.PuntoMuestreoId == PuntoMuestreoSeleccionado.Id))
            {
                MessageBox.Show($"El punto \"{PuntoMuestreoSeleccionado.Nombre}\" ya está en la tabla.",
                    "PPCL", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            PuntosTerminales.Add(new PpclPuntoTerminal
            {
                PuntoMuestreoId = PuntoMuestreoSeleccionado.Id,
                NombrePunto = PuntoMuestreoSeleccionado.Nombre,
                Mes = MesSeleccionado,
                Estado = "OK",
                Fecha = "",
                TFria = "",
                TCal = "",
                Cloro = "",
                Observaciones = "",
                Firma = ""
            });

            PuntoMuestreoSeleccionado = null;
        }

        private void AbrirGestionPuntos()
        {
            var dlg = new GestionPuntosMuestreoWindow
            {
                Owner = Application.Current.MainWindow
            };
            dlg.ShowDialog();

            // Recargar catálogo tras la gestión (por si añadieron/modificaron/borraron)
            PuntosMuestreo.Clear();
            foreach (var p in _db.GetPuntosMuestreo())
                PuntosMuestreo.Add(p);
        }

        private void QuitarPuntoDeTabla(PpclPuntoTerminal? fila)
        {
            if (fila == null) return;

            if (MessageBox.Show($"¿Quitar \"{fila.NombrePunto}\" de la tabla de {MesSeleccionado}?",
                "PPCL", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            if (fila.Id > 0)
                _ppclDb.BorrarPuntoTerminal(fila.Id);

            PuntosTerminales.Remove(fila);
        }

        private void GuardarDatosDelMes(string mes)
        {
            try
            {
                _ppclDb.GuardarPuntosTerminales(PuntosTerminales.ToList(), mes);
                _ppclDb.GuardarAperturaSemanal(AperturaSemanal.ToList(), mes);
                _ppclDb.GuardarPurgaAcumulador(PurgaAcumulador.ToList(), mes);
                _ppclDb.GuardarTurbidez(Turbidez.ToList(), mes);
                _ppclDb.GuardarCloroPh(CloroPh.ToList(), mes);
                _ppclDb.GuardarPurgaMensual(PurgaMensual.ToList(), mes);
                _ppclDb.GuardarDepositosAfch(DepositosAfch.ToList(), mes);
                _ppclDb.GuardarAcumuladorRetorno(AcumuladorRetorno.ToList(), mes);
                _ppclDb.GuardarIncendios(Incendios.ToList(), mes);

                RotatingFileLogger.Instance.Info(
                    $"[PPCL-VM] Datos de {mes} guardados automáticamente al cambiar de mes.");
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error(
                    $"[PPCL-VM] Error guardando {mes} al cambiar de mes: {ex.Message}");
            }
        }


    }
}