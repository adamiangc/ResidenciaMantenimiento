using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dapper;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class NotasViewModel : ObservableObject
    {
        private readonly DatabaseService _db;

        // ── Lista principal (filtrada) ──
        [ObservableProperty] private ObservableCollection<Notas> _notasFiltradas = new();
        [ObservableProperty] private ObservableCollection<Ubicacion> _ubicacionesDisponibles = new();

        // ── KPIs ──
        [ObservableProperty] private int _pendientesCount;
        [ObservableProperty] private int _hoyCount;
        [ObservableProperty] private int _atrasadasCount;
        [ObservableProperty] private int _completadasCount;

        // ── Filtros ──
        [ObservableProperty] private string _textoBusqueda = "";
        [ObservableProperty] private string _filtroEstado = "pendientes"; // "pendientes" | "completadas" | "todas"
        [ObservableProperty] private string _filtroPrioridad = "todas";   // "todas" | "alta" | "media" | "baja"

        // ── Estado edición ──
        [ObservableProperty] private Notas? _notaSeleccionada;
        [ObservableProperty] private Notas? _notaEnEdicion;
        [ObservableProperty] private bool _modoEdicion;
        [ObservableProperty] private string _tituloModo = "📝 Notas";

        // ── Cabecera ──
        [ObservableProperty] private string _ultimaActualizacion = "";

        // ── Lista completa en memoria (para filtros rápidos) ──
        private List<Notas> _todasLasNotas = new();

        public NotasViewModel(int? idSeleccionado = null)
        {
            _db = App.Database ?? new DatabaseService();
            CargarUbicaciones();
            CargarNotas();

            // 🆕 Si nos pasan un Id, seleccionar esa nota
            if (idSeleccionado.HasValue)
            {
                // 🆕 Limpiar filtros para asegurar que la nota sea visible
                FiltroEstado = "todas";
                FiltroPrioridad = "todas";
                TextoBusqueda = "";

                var nota = _todasLasNotas.FirstOrDefault(n => n.Id == idSeleccionado.Value);
                if (nota != null)
                {
                    NotaSeleccionada = nota;
                }
            }
        }

        // ═══════════════════════════════════════════════════════════
        // CARGA DE DATOS
        // ═══════════════════════════════════════════════════════════

        private void CargarUbicaciones()
        {
            try
            {
                var ubic = _db.GetUbicaciones() ?? new();
                UbicacionesDisponibles = new ObservableCollection<Ubicacion>(
                    ubic.Where(u => !u.IsDeleted).OrderBy(u => u.Nombre));
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"NotasVM · CargarUbicaciones: {ex.Message}");
            }
        }

        public void CargarNotas()
        {
            try
            {
                _todasLasNotas = _db.GetNotas() ?? new();
                AplicarFiltros();
                ActualizarKPIs();
                UltimaActualizacion = $"Actualizado: {DateTime.Now:HH:mm:ss}";
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"NotasVM · CargarNotas: {ex.Message}");
            }
        }

        private void ActualizarKPIs()
        {
            var hoy = DateTime.Today.ToString("yyyy-MM-dd");

            PendientesCount = _todasLasNotas.Count(x => !x.Completada);
            HoyCount = _todasLasNotas.Count(x => !x.Completada && x.Fecha == hoy);
            AtrasadasCount = _todasLasNotas.Count(x => !x.Completada &&
                                                         !string.IsNullOrEmpty(x.Fecha) &&
                                                         string.Compare(x.Fecha, hoy) < 0);
            CompletadasCount = _todasLasNotas.Count(x => x.Completada);
        }

        // ═══════════════════════════════════════════════════════════
        // FILTROS
        // ═══════════════════════════════════════════════════════════

        private void AplicarFiltros()
        {
            IEnumerable<Notas> q = _todasLasNotas;

            // ── Estado ──
            switch (FiltroEstado)
            {
                case "pendientes":
                    q = q.Where(n => !n.Completada);
                    break;
                case "completadas":
                    q = q.Where(n => n.Completada);
                    break;
                    // "todas" → sin filtro
            }

            // ── Prioridad ──
            if (FiltroPrioridad != "todas")
                q = q.Where(n => n.Prioridad == FiltroPrioridad);

            // ── Búsqueda texto ──
            if (!string.IsNullOrWhiteSpace(TextoBusqueda))
            {
                var t = TextoBusqueda.Trim().ToLowerInvariant();
                q = q.Where(n =>
                    (n.Titulo ?? "").ToLowerInvariant().Contains(t) ||
                    (n.Descripcion ?? "").ToLowerInvariant().Contains(t));
            }

            // ── Orden: no completadas primero, luego por fecha asc ──
            var lista = q
                .OrderBy(n => n.Completada ? 1 : 0)
                .ThenBy(n => string.IsNullOrEmpty(n.Fecha) ? "9999-99-99" : n.Fecha)
                .ThenBy(n => n.Hora ?? "")
                .ToList();

            NotasFiltradas = new ObservableCollection<Notas>(lista);
        }

        partial void OnTextoBusquedaChanged(string value) => AplicarFiltros();
        partial void OnFiltroEstadoChanged(string value) => AplicarFiltros();
        partial void OnFiltroPrioridadChanged(string value) => AplicarFiltros();

        // ═══════════════════════════════════════════════════════════
        // COMANDOS · Refresco
        // ═══════════════════════════════════════════════════════════

        [RelayCommand]
        private void Refrescar() => CargarNotas();

        // ═══════════════════════════════════════════════════════════
        // COMANDOS · CRUD
        // ═══════════════════════════════════════════════════════════

        [RelayCommand]
        private void NuevaNota()
        {
            NotaEnEdicion = new Notas
            {
                Fecha = DateTime.Today.ToString("yyyy-MM-dd"),
                Hora = DateTime.Now.ToString("HH:mm"),
                Prioridad = "media"
            };
            TituloModo = "➕ Nueva nota";
            ModoEdicion = true;
        }

        [RelayCommand]
        private void EditarNota(Notas nota)
        {
            if (nota == null) return;

            // Clonamos para no modificar el original hasta guardar
            NotaEnEdicion = new Notas
            {
                Id = nota.Id,
                Uuid = nota.Uuid,
                Titulo = nota.Titulo,
                Descripcion = nota.Descripcion,
                Fecha = nota.Fecha,
                Hora = nota.Hora,
                Prioridad = nota.Prioridad,
                UbicacionId = nota.UbicacionId,
                Completada = nota.Completada,
                IsDeleted = nota.IsDeleted,
                FechaCreacion = nota.FechaCreacion,
                FechaModificacion = nota.FechaModificacion
            };
            TituloModo = "✏️ Editar nota";
            ModoEdicion = true;
        }

        [RelayCommand]
        private void GuardarNota()
        {
            if (NotaEnEdicion == null) return;
            if (string.IsNullOrWhiteSpace(NotaEnEdicion.Titulo))
            {
                System.Windows.MessageBox.Show(
                    "El título es obligatorio.",
                    "Aviso", System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            try
            {
                NotaEnEdicion.FechaModificacion = DateTime.Now;
                if (string.IsNullOrEmpty(NotaEnEdicion.FechaCreacion))
                    NotaEnEdicion.FechaCreacion = DateTime.Now.ToString("O");

                _db.UpsertNota(NotaEnEdicion);

                RotatingFileLogger.Instance.Info(
                    $"[NOTAS] Guardada: '{NotaEnEdicion.Titulo}' (Uuid {NotaEnEdicion.Uuid})");

                ModoEdicion = false;
                NotaEnEdicion = null;
                CargarNotas();

                System.Windows.MessageBox.Show(
                    "Nota guardada correctamente.",
                    "OK", System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"NotasVM · GuardarNota: {ex.Message}");
                System.Windows.MessageBox.Show(
                    "Error al guardar la nota:\n" + ex.Message,
                    "Error", System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void CancelarEdicion()
        {
            ModoEdicion = false;
            NotaEnEdicion = null;
        }

        [RelayCommand]
        private void MarcarHecha(Notas nota)
        {
            if (nota == null) return;
            try
            {
                nota.Completada = true;
                nota.FechaModificacion = DateTime.Now;
                _db.UpdateNota(nota);
                CargarNotas();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"NotasVM · MarcarHecha: {ex.Message}");
            }
        }

        [RelayCommand]
        private void ReanudarNota(Notas nota)
        {
            if (nota == null) return;
            try
            {
                nota.PausadoHasta = null;
                nota.FechaModificacion = DateTime.Now;

                _db.UpsertNota(nota);

                RotatingFileLogger.Instance.Info(
                    $"[NOTAS] Reanudada: '{nota.Titulo}' (Uuid {nota.Uuid})");

                CargarNotas();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"NotasVM · ReanudarNota: {ex.Message}");
            }
        }

        [RelayCommand]
        private void EliminarNota(Notas nota)
        {
            if (nota == null) return;

            var r = System.Windows.MessageBox.Show(
                $"¿Eliminar la nota \"{nota.Titulo}\"?\n\n" +
                "Se marcará como eliminada y se sincronizará con el móvil.",
                "Confirmar borrado",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            if (r != System.Windows.MessageBoxResult.Yes) return;

            try
            {
                nota.IsDeleted = true;
                nota.FechaModificacion = DateTime.Now;
                _db.UpdateNota(nota);
                _db.RegistrarBorrado(nota.Uuid, "Nota");

                RotatingFileLogger.Instance.Info(
                    $"[NOTAS] Eliminada: '{nota.Titulo}' (Uuid {nota.Uuid})");

                CargarNotas();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"NotasVM · EliminarNota: {ex.Message}");
            }
        }
    }
}