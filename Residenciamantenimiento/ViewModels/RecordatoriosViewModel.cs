using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class RecordatoriosViewModel : ObservableObject
    {
        private readonly DatabaseService _dbService;

        [ObservableProperty]
        private ObservableCollection<Recordatorio> _recordatorios = new();

        [ObservableProperty]
        private ObservableCollection<Ubicacion> _ubicaciones = new();

        // Propiedades para el formulario
        [ObservableProperty]
        private DateTime _fechaSeleccionada = DateTime.Today;

        [ObservableProperty]
        private DateTime? _horaSeleccionada = null;

        [ObservableProperty]
        private Ubicacion? _ubicacionSeleccionada;

        [ObservableProperty]
        private string _tipo = string.Empty;

        [ObservableProperty]
        private string _periodicidad = "Único";

        [ObservableProperty]
        private string _descripcion = string.Empty;

        [ObservableProperty]
        private bool _editando = false;

        [ObservableProperty]
        private int _recordatorioEditandoId = 0;

        [ObservableProperty]
        private string _tituloFormulario = "➕ NUEVO RECORDATORIO";

        // 🆕 Propiedad para el recordatorio seleccionado
        [ObservableProperty]
        private Recordatorio? _recordatorioSeleccionado;

        // 🆕 Constructor con Id opcional (UNIFICADO)
        public RecordatoriosViewModel(int? idSeleccionado = null)
        {
            _dbService = new DatabaseService();
            CargarDatos();

            // 🆕 Si nos pasan un Id, seleccionar ese recordatorio (después de cargar)
            if (idSeleccionado.HasValue)
            {
                SeleccionarRecordatorioPorId(idSeleccionado.Value);
            }
        }

        // 🆕 Método para seleccionar un recordatorio por Id (privado, usado en el constructor)
        private void SeleccionarRecordatorioPorId(int id)
        {
            try
            {
                var rec = Recordatorios?.FirstOrDefault(r => r.Id == id);
                System.Diagnostics.Debug.WriteLine(
                    $"[SEL] Buscando Id={id}. " +
                    $"Recordatorios.Count={Recordatorios?.Count ?? 0}. " +
                    $"Encontrado={(rec != null ? rec.Descripcion : "NULL")}. " +
                    $"Ids disponibles=[{string.Join(",", (Recordatorios ?? new()).Select(r => r.Id))}]");

                if (rec != null)
                {
                    RecordatorioSeleccionado = rec;
                    System.Diagnostics.Debug.WriteLine(
                        $"[SEL] Asignado RecordatorioSeleccionado = {rec.Descripcion}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error seleccionando recordatorio: {ex.Message}");
            }
        }

        // 🆕 Comando para seleccionar desde la vista (público)
        [RelayCommand]
        private void SeleccionarRecordatorio(Recordatorio rec)
        {
            if (rec == null) return;
            RecordatorioSeleccionado = rec;
        }

        private void CargarDatos()
        {
            CargarRecordatorios();
            CargarUbicaciones();
        }

        private void CargarRecordatorios()
        {
            var lista = _dbService.GetRecordatorios()
                .Where(r => !r.IsDeleted)
                .OrderBy(r => r.Fecha)
                .ToList();

            Recordatorios.Clear();
            foreach (var r in lista)
                Recordatorios.Add(r);
        }

        private void CargarUbicaciones()
        {
            var lista = _dbService.GetUbicacionesActivas();
            Ubicaciones.Clear();
            foreach (var u in lista)
                Ubicaciones.Add(u);
        }

        [RelayCommand]
        private void GuardarRecordatorio()
        {
            if (UbicacionSeleccionada == null)
            {
                MessageBox.Show("Seleccione una ubicación", "Campo requerido",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(Tipo))
            {
                MessageBox.Show("Ingrese el tipo de mantenimiento", "Campo requerido",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DateTime fechaFinal = FechaSeleccionada.Date;
            if (HoraSeleccionada.HasValue)
            {
                fechaFinal = fechaFinal.Add(HoraSeleccionada.Value.TimeOfDay);
            }

            var nuevoRecordatorio = new Recordatorio
            {
                Fecha = fechaFinal,
                UbicacionId = UbicacionSeleccionada.Id,
                Tipo = Tipo,
                Periodicidad = Periodicidad,
                Descripcion = Descripcion,
                Activo = true,
                NombreUbicacion = UbicacionSeleccionada.Nombre
            };

            if (Editando)
            {
                nuevoRecordatorio.Id = RecordatorioEditandoId;
                if (_dbService.UpdateRecordatorio(nuevoRecordatorio))
                {
                    _dbService.DeleteMantenimientoByRecordatorioId(nuevoRecordatorio.Id);
                    CrearMantenimientoProgramado(nuevoRecordatorio);

                    var recordatorioExistente = Recordatorios.FirstOrDefault(r => r.Id == RecordatorioEditandoId);
                    if (recordatorioExistente != null)
                    {
                        var index = Recordatorios.IndexOf(recordatorioExistente);
                        if (index >= 0)
                            Recordatorios[index] = nuevoRecordatorio;
                    }

                    MessageBox.Show("Recordatorio actualizado correctamente", "Éxito",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    LimpiarFormulario();
                }
            }
            else
            {
                var nuevoId = _dbService.AddRecordatorio(nuevoRecordatorio);
                nuevoRecordatorio.Id = nuevoId;
                Recordatorios.Add(nuevoRecordatorio);

                CrearMantenimientoProgramado(nuevoRecordatorio);

                MessageBox.Show("Recordatorio agregado correctamente", "Éxito",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                LimpiarFormulario();
            }
        }

        private void CrearMantenimientoProgramado(Recordatorio rec)
        {
            var mant = new Mantenimiento
            {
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
                NombreUbicacion = rec.NombreUbicacion
            };
            _dbService.AddMantenimiento(mant);
        }

        [RelayCommand]
        private void EditarRecordatorio(Recordatorio recordatorio)
        {
            if (recordatorio == null) return;

            Editando = true;
            RecordatorioEditandoId = recordatorio.Id;
            FechaSeleccionada = recordatorio.Fecha.Date;
            HoraSeleccionada = recordatorio.Fecha;
            UbicacionSeleccionada = Ubicaciones.FirstOrDefault(u => u.Id == recordatorio.UbicacionId);
            Tipo = recordatorio.Tipo;
            Periodicidad = recordatorio.Periodicidad;
            Descripcion = recordatorio.Descripcion;
            TituloFormulario = "✏️ EDITAR RECORDATORIO";
        }

        [RelayCommand]
        private void EliminarRecordatorio(Recordatorio recordatorio)
        {
            if (recordatorio == null) return;

            var result = MessageBox.Show($"¿Eliminar el recordatorio para {recordatorio.Fecha:dd/MM/yyyy}?",
                "Confirmar eliminación", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                if (_dbService.DeleteRecordatorio(recordatorio.Id))
                {
                    if (!string.IsNullOrEmpty(recordatorio.Uuid))
                        _dbService.RegistrarBorrado(recordatorio.Uuid, "Recordatorio");

                    _dbService.DeleteMantenimientoByRecordatorioId(recordatorio.Id);

                    Recordatorios.Remove(recordatorio);
                    MessageBox.Show("Recordatorio eliminado", "Éxito",
                        MessageBoxButton.OK, MessageBoxImage.Information);

                    if (Editando && RecordatorioEditandoId == recordatorio.Id)
                        LimpiarFormulario();
                }
            }
        }

        [RelayCommand]
        private void ReactivarRecordatorio(Recordatorio recordatorio)
        {
            if (recordatorio == null) return;

            try
            {
                recordatorio.Activo = true;
                recordatorio.FechaModificacion = DateTime.Now;
                recordatorio.PausadoHasta = null;   // 🆕 también quitar la pausa
                _dbService.UpdateRecordatorio(recordatorio);

                // Si no existe un mantenimiento asociado, crearlo
                CrearMantenimientoProgramado(recordatorio);

                MessageBox.Show("Recordatorio reactivado correctamente", "Éxito",
                    MessageBoxButton.OK, MessageBoxImage.Information);

                CargarDatos();   // Recargar la lista
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al reactivar: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void CancelarEdicion()
        {
            LimpiarFormulario();
        }

        [RelayCommand]
        private void NuevoRecordatorio()
        {
            LimpiarFormulario();
        }

        private void LimpiarFormulario()
        {
            Editando = false;
            RecordatorioEditandoId = 0;
            FechaSeleccionada = DateTime.Today;
            HoraSeleccionada = null;
            UbicacionSeleccionada = null;
            Tipo = string.Empty;
            Periodicidad = "Único";
            Descripcion = string.Empty;
            TituloFormulario = "➕ NUEVO RECORDATORIO";
        }
    }
}