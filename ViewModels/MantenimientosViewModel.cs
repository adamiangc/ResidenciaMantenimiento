// MantenimientosViewModel.cs (Actualizado con filtros por ubicación y texto)
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Views;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class MantenimientosViewModel : ObservableObject
    {
        private readonly Services.DatabaseService _db;

        [ObservableProperty] private bool _isEditing = false;
        [ObservableProperty] private Mantenimiento? _mantenimientoEnEdicion;

        [ObservableProperty] private string _nuevaDescripcion = string.Empty;
        [ObservableProperty] private string _tipoSeleccionado = "General";
        [ObservableProperty] private Ubicacion? _ubicacionSeleccionada;
        [ObservableProperty] private bool _esUrgente;
        [ObservableProperty] private DateTime _fechaProgramada = DateTime.Today;

        // Propiedades para repuestos
        [ObservableProperty] private ObservableCollection<RepuestoUsado> _repuestosUtilizados = new();
        [ObservableProperty] private Repuesto? _repuestoSeleccionado;
        [ObservableProperty] private int _cantidadUsada = 1;
        [ObservableProperty] private string _tipoMantenimientoSeleccionado = "Preventivo";
        [ObservableProperty] private string _nuevoTecnico = string.Empty;

        // Filtros
        [ObservableProperty] private string _textoBusqueda = string.Empty;
        [ObservableProperty] private Ubicacion? _ubicacionFiltro;

        // Agrega la propiedad ContadorTareas como propiedad observable
        [ObservableProperty]
        private string _contadorTareas = "Mostrando 0 de 0 tareas";

        // 🆕 Para que el DataGrid marque la fila seleccionada
        [ObservableProperty]
        private Mantenimiento? _mantenimientoSeleccionado;

        public ObservableCollection<Repuesto> InventarioDisponible { get; set; } = new();
        public ObservableCollection<Mantenimiento> ListaMantenimientos { get; } = new();
        public ObservableCollection<Ubicacion> ListaUbicaciones { get; } = new();

        private List<Mantenimiento> _todasLasPendientes = new(); // Lista original sin filtrar

        public ICommand LimpiarFiltrosCommand { get; }

        public ObservableCollection<OpcionNaturaleza> ListaNaturalezas { get; } = new()
{
    new() { Value = "Preventivo", Display = "Revisión planificada" },
    new() { Value = "Correctivo", Display = "Avería / Reparación" }
};

        private readonly MainViewModel _mainVM;

        public MantenimientosViewModel(MainViewModel mainVM, int? idSeleccionado = null)
        {
            _mainVM = mainVM;
            _db = App.Database;
            LimpiarFiltrosCommand = new RelayCommand(LimpiarFiltros);
            CargarDatos();

            // 🆕 Si nos pasan un Id, seleccionar esa tarea
            if (idSeleccionado.HasValue)
            {
                var mant = ListaMantenimientos.FirstOrDefault(m => m.Id == idSeleccionado.Value);

                System.Diagnostics.Debug.WriteLine($"[MANT] id={idSeleccionado}, encontrado={mant != null}, lista={ListaMantenimientos.Count}");

                if (mant != null)
                {
                    MantenimientoSeleccionado = mant;
                }
            }
        }

        public void CargarDatos()
        {
            // Obtener todos los mantenimientos (incluyendo borrados para control interno)
            _todasLasPendientes = _db.GetMantenimientosCompletos() ?? new();

            // Cargar ubicaciones
            var ubi = _db.GetUbicacionesActivas();
            ListaUbicaciones.Clear();
            foreach (var u in ubi) ListaUbicaciones.Add(u);

            // Cargar inventario de repuestos
            var rep = _db.GetRepuestos();
            InventarioDisponible.Clear();
            foreach (var r in rep) InventarioDisponible.Add(r);

            // Aplicar filtros actuales (para que se muestre la lista según estado de los filtros)
            AplicarFiltros();
        }

        partial void OnTextoBusquedaChanged(string value) => AplicarFiltros();
        partial void OnUbicacionFiltroChanged(Ubicacion? value) => AplicarFiltros();

        private void LimpiarFiltros()
        {
            TextoBusqueda = string.Empty;
            UbicacionFiltro = null;
            AplicarFiltros();
        }

        private void AplicarFiltros()
        {
            var filtradas = _todasLasPendientes
                .Where(m => !m.IsDeleted)
               .Where(m =>
    m.Estado != "Finalizado"
    || (m.Estado == "Finalizado" && m.FinalizadoDesde == "Movil"))
                .Where(m =>
                    (string.IsNullOrEmpty(TextoBusqueda) ||
                     m.NombreUbicacion.ToLower().Contains(TextoBusqueda.ToLower()) ||
                     m.Descripcion.ToLower().Contains(TextoBusqueda.ToLower()) ||
                     m.Tecnico.ToLower().Contains(TextoBusqueda.ToLower()) ||
                     m.Tipo.ToLower().Contains(TextoBusqueda.ToLower()))
                )
                .Where(m => UbicacionFiltro == null || m.UbicacionId == UbicacionFiltro.Id)
                .ToList();

            // 🆕 Guardar la selección actual por Id antes de vaciar
            int? idSeleccionado = MantenimientoSeleccionado?.Id;

            ListaMantenimientos.Clear();
            foreach (var m in filtradas)
                ListaMantenimientos.Add(m);

            // 🆕 Restaurar la selección si la tarea sigue visible
            if (idSeleccionado.HasValue)
            {
                var mant = ListaMantenimientos.FirstOrDefault(m => m.Id == idSeleccionado.Value);
                MantenimientoSeleccionado = mant;   // null si ya no está
            }

            // Actualizar contador
            int totalVisibles = filtradas.Count;
            int totalTotales = _todasLasPendientes.Count(m => !m.IsDeleted && m.Estado != "Finalizado");
            ContadorTareas = $"Mostrando {totalVisibles} de {totalTotales} tareas";
        }

     

        [RelayCommand]
        private void AgregarRepuestoALista()
        {
            if (RepuestoSeleccionado == null || CantidadUsada <= 0) return;

            var existente = RepuestosUtilizados.FirstOrDefault(r => r.RepuestoId == RepuestoSeleccionado.Id);
            if (existente != null)
            {
                existente.Cantidad += CantidadUsada;
                var index = RepuestosUtilizados.IndexOf(existente);
                RepuestosUtilizados[index] = existente;
            }
            else
            {
                RepuestosUtilizados.Add(new RepuestoUsado
                {
                    RepuestoId = RepuestoSeleccionado.Id,
                    Cantidad = CantidadUsada
                });
            }

            CantidadUsada = 1;
        }

        [RelayCommand]
        private void QuitarRepuestoDeLista(RepuestoUsado r)
        {
            if (r != null) RepuestosUtilizados.Remove(r);
        }

        [RelayCommand]
        private void FinalizarTarea(Mantenimiento m)
        {
            if (m == null) return;

            try
            {
                // Abrimos el modal pasándole la tarea y el inventario actual
                var modal = new FinalizarMantenimientoWindow(m, InventarioDisponible);

                // Necesitamos que el modal tenga Owner para centrarlo bien
                if (Application.Current.MainWindow is Window main)
                    modal.Owner = main;

                if (modal.ShowDialog() != true)
                    return;   // Usuario canceló

                // Repuestos elegidos (puede estar vacío)
                var repuestos = modal.RepuestosParaDb;

                // Finalizamos la tarea con el stock aplicado
                _db.FinalizarMantenimiento(m, repuestos);

                // ── Lógica de auto-generación para recordatorios (igual que antes) ──
                if (m.RecordatorioId.HasValue && m.RecordatorioId.Value > 0)
                {
                    var rec = _db.GetRecordatorios().FirstOrDefault(r => r.Id == m.RecordatorioId.Value);
                    if (rec != null)
                    {
                        if (rec.Periodicidad == "Por horas") rec.Fecha = rec.Fecha.AddHours(1);
                        else if (rec.Periodicidad == "Diario") rec.Fecha = rec.Fecha.AddDays(1);
                        else if (rec.Periodicidad == "Mensual") rec.Fecha = rec.Fecha.AddMonths(1);
                        else if (rec.Periodicidad == "Trimestral") rec.Fecha = rec.Fecha.AddMonths(3);
                        else if (rec.Periodicidad == "Anual") rec.Fecha = rec.Fecha.AddYears(1);

                        if (rec.Periodicidad != "Único")
                        {
                            _db.UpdateRecordatorio(rec);

                            var nuevoMant = new Mantenimiento
                            {
                                Uuid = Guid.NewGuid().ToString(),
                                UbicacionId = rec.UbicacionId,
                                Descripcion = $"[PLANIFICACIÓN {rec.Periodicidad.ToUpper()}] {rec.Descripcion}",
                                Fecha = rec.Fecha,
                                FechaProgramada = rec.Fecha,
                                Estado = "Programado",
                                Tipo = "Preventivo",
                                Categoria = rec.Tipo,
                                RecordatorioId = rec.Id,
                                Tecnico = "No asignado",
                                Urgente = 0,
                                NombreUbicacion = rec.NombreUbicacion,
                                IsDeleted = false,
                                FechaModificacion = DateTime.Now
                            };
                            _db.AddMantenimiento(nuevoMant);
                        }
                        else
                        {
                            _db.DeleteRecordatorio(rec.Id);
                        }
                    }
                }

                string detalleParaLog = $"Finalizado: {m.Descripcion}";
                if (repuestos.Count > 0)
                    detalleParaLog += $" - Material: {repuestos.Count} art.";

                _db.RegistrarLog("Finalizado", "Mantenimiento", detalleParaLog);

                CargarDatos();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al finalizar: {ex.Message}");
            }
        }

        [RelayCommand]
        private void PrepararEdicion(Mantenimiento m)
        {
            IsEditing = true;
            MantenimientoEnEdicion = m;
            NuevaDescripcion = m.Descripcion;
            TipoSeleccionado = m.Tipo;
            EsUrgente = (m.Urgente == 1);
            FechaProgramada = m.FechaProgramada.HasValue ? m.FechaProgramada.Value : DateTime.Today;
            UbicacionSeleccionada = ListaUbicaciones.FirstOrDefault(u => u.Id == m.UbicacionId);
            RepuestosUtilizados.Clear();
            NuevoTecnico = m.Tecnico ?? "No asignado";
        }

        [RelayCommand]
        private void CancelarEdicion()
        {
            IsEditing = false;
            MantenimientoEnEdicion = null;
            NuevaDescripcion = string.Empty;
            TipoSeleccionado = "General";
            EsUrgente = false;
            FechaProgramada = DateTime.Today;
            UbicacionSeleccionada = null;
            RepuestosUtilizados.Clear();
            NuevoTecnico = string.Empty;
        }

        [RelayCommand]
        private void GuardarMantenimiento()
        {
            if (UbicacionSeleccionada == null || string.IsNullOrWhiteSpace(NuevaDescripcion))
            {
                MessageBox.Show("Por favor, seleccione una ubicación y añada una descripción.");
                return;
            }

            if (IsEditing && MantenimientoEnEdicion != null)
            {
                MantenimientoEnEdicion.Tecnico = NuevoTecnico;
                MantenimientoEnEdicion.UbicacionId = UbicacionSeleccionada.Id;
                MantenimientoEnEdicion.Descripcion = NuevaDescripcion;
                MantenimientoEnEdicion.Tipo = TipoMantenimientoSeleccionado;
                MantenimientoEnEdicion.Categoria = TipoSeleccionado;
                MantenimientoEnEdicion.Urgente = EsUrgente ? 1 : 0;
                MantenimientoEnEdicion.FechaProgramada = FechaProgramada;
                MantenimientoEnEdicion.FechaModificacion = DateTime.Now;

                _db.UpdateMantenimiento(MantenimientoEnEdicion);
            }
            else
            {
                var nuevo = new Mantenimiento
                {
                    Uuid = Guid.NewGuid().ToString(),
                    Fecha = DateTime.Now,
                    UbicacionId = UbicacionSeleccionada.Id,
                    Tipo = TipoMantenimientoSeleccionado,
                    Categoria = TipoSeleccionado,
                    Descripcion = NuevaDescripcion,
                    Urgente = EsUrgente ? 1 : 0,
                    FechaProgramada = FechaProgramada,
                    Estado = "Pendiente",
                    Tecnico = string.IsNullOrWhiteSpace(NuevoTecnico) ? "No asignado" : NuevoTecnico,
                    IsDeleted = false,
                    FechaModificacion = DateTime.Now,
                };
                _db.AddMantenimiento(nuevo);
                _db.RegistrarLog("Pendiente", "Mantenimiento", $"Pendiente: {NuevaDescripcion} ({UbicacionSeleccionada.Nombre})");
            }

            CancelarEdicion();
            CargarDatos(); // Recargar datos y mantener filtros
        }


        //private async Task EliminarMantenimiento(Mantenimiento m)
        //{
        //    if (m == null) return;
        //    if (await _mainVM.MostrarConfirmacion($"¿Eliminar mantenimiento '{m.Descripcion}'?"))
        //    {
        //        m.IsDeleted = true;
        //        m.FechaModificacion = DateTime.Now;
        //        _db.UpdateMantenimiento(m);
        //        if (!string.IsNullOrEmpty(m.Uuid))
        //            _db.RegistrarBorrado(m.Uuid, "Mantenimiento");
        //        CargarDatos();
        //    }
        //}
        [RelayCommand]
        private void EliminarMantenimiento(Mantenimiento m)
        {
            if (m == null) return;

            var result = MessageBox.Show($"¿Eliminar '{m.Descripcion}'?",
                "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            System.Diagnostics.Debug.WriteLine($"[DELETE] Resultado: {result}");
            if (result != MessageBoxResult.Yes) return;

            m.IsDeleted = true;
            m.FechaModificacion = DateTime.Now;
            System.Diagnostics.Debug.WriteLine($"[DELETE] Antes de update: Id={m.Id}, Uuid={m.Uuid}, IsDeleted={m.IsDeleted}");

            _db.UpdateMantenimiento(m);

            System.Diagnostics.Debug.WriteLine($"[DELETE] Update llamado");

            if (!string.IsNullOrEmpty(m.Uuid))
                _db.RegistrarBorrado(m.Uuid, "Mantenimiento");

            CargarDatos();
            System.Diagnostics.Debug.WriteLine($"[DELETE] Recargado. Total: {ListaMantenimientos.Count}");
        }

        [RelayCommand]
        private void MostrarDetalleMantenimiento(Mantenimiento m)
        {
            if (m == null) return;
            DetalleMantenimientoWindow.ShowDetalle(m);
        }
    }

    public class OpcionNaturaleza
    {
        public string Value { get; set; } = "";
        public string Display { get; set; } = "";
    }
}