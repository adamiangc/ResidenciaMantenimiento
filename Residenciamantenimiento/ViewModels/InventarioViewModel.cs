using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using ResidenciaMantenimiento.Views;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class InventarioViewModel : ObservableObject
    {
        private readonly Services.DatabaseService _db;

        public ObservableCollection<Repuesto> ListaRepuestos { get; } = new();
        public ObservableCollection<Producto> ProductosDisponibles { get; } = new();



        [ObservableProperty] private int? _nuevoStock = 0;
        [ObservableProperty] private int? _nuevoRestar = 0;          // 🆕
        [ObservableProperty] private int? _nuevoMinimo = 0;
        [ObservableProperty] private bool _esProductoDuplicado;
        [ObservableProperty] private string _repuestoExistenteInfo = "";
        [ObservableProperty] private string _etiquetaStock = "Cantidad a sumar";
        [ObservableProperty] private bool _mostrarMinimo = true;
        [ObservableProperty] private bool _editarMinimo;
        // 🆕 Ver borrados
        [ObservableProperty] private bool _mostrarBorrados = false;

        [ObservableProperty] private string _infoRepuestoSeleccionado = "";

        private Repuesto? _repuestoSeleccionado;
        public Repuesto? RepuestoSeleccionado
        {
            get => _repuestoSeleccionado;
            set
            {
                if (SetProperty(ref _repuestoSeleccionado, value))
                {
                    if (value != null)
                    {
                        NuevoMinimo = value.Minimo;
                        NuevoStock = 0;
                        NuevoRestar = 0;             // 🆕 resetear
                        EditarMinimo = false;
                        InfoRepuestoSeleccionado =
                            $"Stock actual: {value.Stock}   ·   Mínimo actual: {value.Minimo}";
                        OnPropertyChanged(nameof(TextoBotonGuardar));
                        OnPropertyChanged(nameof(PuedeEditarMinimo));
                        OnPropertyChanged(nameof(ModoEdicion));

                        var producto = ProductosDisponibles.FirstOrDefault(p => p.Codigo == value.Codigo);
                        if (producto != null) ProductoSeleccionado = producto;
                    }
                    else
                    {
                        // 🆕 Limpiar TODO el formulario al deseleccionar
                        LimpiarFormulario();
                    }
                }
            }
        }

        private Producto? _productoSeleccionado;
        public Producto? ProductoSeleccionado
        {
            get => _productoSeleccionado;
            set
            {
                if (SetProperty(ref _productoSeleccionado, value))
                {
                    OnPropertyChanged(nameof(CodigoSeleccionado));
                    OnPropertyChanged(nameof(NombreSeleccionado));

                    if (_repuestoSeleccionado != null &&
                        value != null &&
                        (value.Codigo ?? "").Trim().ToLower() != (_repuestoSeleccionado.Codigo ?? "").Trim().ToLower())
                    {
                        RepuestoSeleccionado = null;
                    }

                    if (_repuestoSeleccionado == null)
                        DetectarDuplicado(value);

                    OnPropertyChanged(nameof(PuedeEditarMinimo));
                }
            }
        }

        public string TextoBotonGuardar => RepuestoSeleccionado != null ? "GUARDAR CAMBIOS" : "AÑADIR AL ALMACÉN";

        // 🆕 Para que el XAML muestre los controles de "Restar" solo al editar
        public bool ModoEdicion => RepuestoSeleccionado != null;

        public bool PuedeEditarMinimo
        {
            get
            {
                if (RepuestoSeleccionado == null && !EsProductoDuplicado) return true;
                if (RepuestoSeleccionado != null) return EditarMinimo;
                return false;
            }
        }

        private void DetectarDuplicado(Producto? value)
        {
            if (value == null)
            {
                EsProductoDuplicado = false;
                RepuestoExistenteInfo = "";
                EtiquetaStock = "Cantidad a sumar";
                MostrarMinimo = true;
                OnPropertyChanged(nameof(PuedeEditarMinimo));
                return;
            }

            var existente = _db.GetRepuestos()
                .Where(r => !r.IsDeleted)
                .FirstOrDefault(r =>
                    (r.Codigo ?? "").Trim().ToLower() == (value.Codigo ?? "").Trim().ToLower());

            if (existente != null)
            {
                EsProductoDuplicado = true;
                RepuestoExistenteInfo =
                    $"Código: {existente.Codigo}  ·  Stock actual: {existente.Stock}  ·  Mínimo actual: {existente.Minimo}";
                EtiquetaStock = "Cantidad a sumar";
                MostrarMinimo = false;
            }
            else
            {
                EsProductoDuplicado = false;
                RepuestoExistenteInfo = "";
                EtiquetaStock = "Cantidad inicial";
                MostrarMinimo = true;
            }

            OnPropertyChanged(nameof(PuedeEditarMinimo));
        }

        public string CodigoSeleccionado
        {
            get => ProductoSeleccionado?.Codigo ?? string.Empty;
            set
            {
                if (ProductoSeleccionado?.Codigo != value)
                    ProductoSeleccionado = ProductosDisponibles.FirstOrDefault(p => p.Codigo == value);
            }
        }

        public string NombreSeleccionado
        {
            get => ProductoSeleccionado?.Descripcion ?? string.Empty;
            set
            {
                if (ProductoSeleccionado?.Descripcion != value)
                    ProductoSeleccionado = ProductosDisponibles.FirstOrDefault(p => p.Descripcion == value);
            }
        }

        public InventarioViewModel(int? idSeleccionado = null)
        {
            _db = App.Database;
            CargarInventario();
            CargarProductos();

            if (idSeleccionado.HasValue)
            {
                var rep = ListaRepuestos.FirstOrDefault(r => r.Id == idSeleccionado.Value);
                if (rep != null) RepuestoSeleccionado = rep;
            }
        }

        partial void OnEditarMinimoChanged(bool value) => OnPropertyChanged(nameof(PuedeEditarMinimo));

        private void CargarProductos()
        {
            var lista = _db.GetProductos().Where(p => !p.IsDeleted);
            ProductosDisponibles.Clear();
            foreach (var p in lista) ProductosDisponibles.Add(p);
        }

        private void CargarInventario()
        {
            // 🆕 Si MostrarBorrados = true, incluir tombstones
            var items = MostrarBorrados
                ? _db.GetRepuestosIncluyendoBorrados()
                : _db.GetRepuestos().Where(r => !r.IsDeleted);

            ListaRepuestos.Clear();
            foreach (var item in items) ListaRepuestos.Add(item);

            if (RepuestoSeleccionado == null && ProductoSeleccionado == null)
                LimpiarFormulario();
        }

        partial void OnMostrarBorradosChanged(bool value)
        {
            CargarInventario();
        }

        [RelayCommand]
        private void GuardarRepuesto()
        {
            // ═══════════════════════════════════════════════════════════
            // MODO EDICIÓN
            // ═══════════════════════════════════════════════════════════
            if (RepuestoSeleccionado != null)
            {
                int stockASumar = NuevoStock ?? 0;
                int stockARestar = NuevoRestar ?? 0;         // 🆕
                int nuevoMin = NuevoMinimo ?? 0;

                if (stockASumar < 0 || stockARestar < 0)
                {
                    MessageBox.Show("Las cantidades no pueden ser negativas.",
                        "Cantidad inválida", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (stockARestar > RepuestoSeleccionado.Stock)
                {
                    MessageBox.Show(
                        $"No puedes restar más de lo que hay en stock ({RepuestoSeleccionado.Stock}).",
                        "Cantidad inválida", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                int stockFinal = RepuestoSeleccionado.Stock + stockASumar - stockARestar;
                if (stockFinal < 0)
                {
                    MessageBox.Show(
                        $"El stock final no puede ser negativo (resultado: {stockFinal}).",
                        "Cantidad inválida", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                RepuestoSeleccionado.Stock = stockFinal;
                if (EditarMinimo) RepuestoSeleccionado.Minimo = nuevoMin;
                RepuestoSeleccionado.FechaModificacion = DateTime.Now;
                _db.UpdateRepuesto(RepuestoSeleccionado);

                MessageBox.Show(
                    $"Repuesto '{RepuestoSeleccionado.Codigo}' actualizado.\n\n" +
                    $"Stock: {(stockASumar > 0 ? $"+{stockASumar} " : "")}" +
                    $"{(stockARestar > 0 ? $"-{stockARestar} " : "")}" +
                    $"→ {RepuestoSeleccionado.Stock}\n" +
                    $"Mínimo: {(EditarMinimo ? $"{RepuestoSeleccionado.Minimo}" : "sin cambios")}",
                    "Repuesto actualizado",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                LimpiarFormulario();
                CargarInventario();
                return;
            }

            // ═══════════════════════════════════════════════════════════
            // MODO ALTA
            // ═══════════════════════════════════════════════════════════
            if (ProductoSeleccionado == null) return;

            int stockAlta = NuevoStock ?? 0;
            int minAlta = NuevoMinimo ?? 0;

            // Validar stock > 0 en alta
            if (stockAlta <= 0)
            {
                MessageBox.Show("La cantidad inicial debe ser mayor que 0.",
                    "Cantidad inválida", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (minAlta < 0)
            {
                MessageBox.Show("El stock mínimo no puede ser negativo.",
                    "Cantidad inválida", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var codigo = ProductoSeleccionado.Codigo;
            var nombre = ProductoSeleccionado.Descripcion;

            // ── Cargar TODOS (vivos + tombstones) de una vez ──
            var todos = _db.GetRepuestosIncluyendoBorrados();
            string codigoLower = (codigo ?? "").Trim().ToLower();

            // ── 1. ¿Ya existe uno VIVO con ese código? → sumar stock ──
            var existeVivo = todos.FirstOrDefault(x =>
                !x.IsDeleted &&
                (x.Codigo ?? "").Trim().ToLower() == codigoLower);

            if (existeVivo != null)
            {
                existeVivo.Stock += stockAlta;
                existeVivo.FechaModificacion = DateTime.Now;
                _db.UpdateRepuesto(existeVivo);

                MessageBox.Show(
                    $"Stock sumado a '{existeVivo.Codigo}'.\n\n" +
                    $"Stock anterior: {existeVivo.Stock - stockAlta}\n" +
                    $"Stock a sumar: {stockAlta}\n" +
                    $"Stock nuevo: {existeVivo.Stock}",
                    "Stock actualizado",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                LimpiarFormulario();
                CargarInventario();
                return;
            }

            // ── 2. ¿Existe un TOMBSTONE con ese código? → RESUCITAR ──
            var tombstone = todos.FirstOrDefault(x =>
                x.IsDeleted &&
                (x.Codigo ?? "").Trim().ToLower() == codigoLower);

            if (tombstone != null)
            {
                tombstone.Nombre = nombre;
                tombstone.Stock = stockAlta;
                tombstone.Minimo = minAlta;
                tombstone.IsDeleted = false;
                tombstone.FechaModificacion = DateTime.Now;

                if (string.IsNullOrWhiteSpace(tombstone.Uuid))
                    tombstone.Uuid = Guid.NewGuid().ToString();

                _db.UpdateRepuesto(tombstone);

                MessageBox.Show(
                    $"Repuesto '{tombstone.Codigo}' recuperado del historial.\n\n" +
                    $"Stock: {stockAlta}\nMínimo: {minAlta}",
                    "Repuesto recuperado",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                LimpiarFormulario();
                CargarInventario();
                return;
            }

            // ── 3. No existe nada → crear nuevo ──
            var repuesto = new Repuesto
            {
                Codigo = codigo,
                Nombre = nombre,
                Stock = stockAlta,
                Minimo = minAlta,
                Uuid = Guid.NewGuid().ToString(),
                IsDeleted = false,
                FechaModificacion = DateTime.Now
            };
            _db.AddRepuesto(repuesto);

            MessageBox.Show(
                $"Repuesto '{repuesto.Codigo}' creado.\n\nStock: {stockAlta}\nMínimo: {minAlta}",
                "Repuesto creado",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            LimpiarFormulario();
            CargarInventario();

          
        }

        [RelayCommand] private void CancelRepuesto() => LimpiarFormulario();

        [RelayCommand]
        private void Rimple_EliminarRepuesto(Repuesto? repuesto) => EliminarRepuesto(repuesto);

        [RelayCommand]
        private void EliminarRepuesto(Repuesto? repuesto)
        {
            if (repuesto == null) return;
            if (MessageBox.Show($"¿Eliminar '{repuesto.Nombre}' del almacén?", "Baja",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                repuesto.IsDeleted = true;
                repuesto.FechaModificacion = DateTime.Now;
                _db.UpdateRepuesto(repuesto);

                if (!string.IsNullOrWhiteSpace(repuesto.Uuid))
                    _db.RegistrarBorrado(repuesto.Uuid, "Repuesto");
                else
                    RotatingFileLogger.Instance.Error(
                        $"[INVENTARIO] No se pudo registrar borrado: repuesto Id={repuesto.Id} sin Uuid");

                LimpiarFormulario();
                CargarInventario();
            }
        }

        [RelayCommand]
        private void RecuperarRepuesto(Repuesto? repuesto)
        {
            if (repuesto == null || !repuesto.IsDeleted) return;

            // 🆕 Diálogo con 3 opciones
            var dlg = new RecuperarRepuestoWindow(
                repuesto.Codigo ?? "",
                repuesto.Stock,
                repuesto.Minimo);

            if (Application.Current.MainWindow is Window main)
                dlg.Owner = main;

            if (dlg.ShowDialog() != true) return;   // cancelado

            try
            {
                repuesto.IsDeleted = false;
                if (dlg.StockNuevo.HasValue)
                    repuesto.Stock = dlg.StockNuevo.Value;
                repuesto.FechaModificacion = DateTime.Now;
                _db.UpdateRepuesto(repuesto);

                RotatingFileLogger.Instance.Info(
                    $"[INVENTARIO] Repuesto '{repuesto.Codigo}' RECUPERADO con Stock = {repuesto.Stock}");

                LimpiarFormulario();
                CargarInventario();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error(
                    $"[INVENTARIO] Error al recuperar '{repuesto.Codigo}': {ex.Message}");
                MessageBox.Show($"Error al recuperar: {ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void LimpiarFormulario()
        {
            ProductoSeleccionado = null;
            _repuestoSeleccionado = null;
            NuevoStock = 0;
            NuevoRestar = 0;              // 🆕
            NuevoMinimo = 0;

            EsProductoDuplicado = false;
            RepuestoExistenteInfo = "";
            EtiquetaStock = "Cantidad a sumar";
            MostrarMinimo = true;
            EditarMinimo = false;
            InfoRepuestoSeleccionado = "";

            OnPropertyChanged(nameof(RepuestoSeleccionado));
            OnPropertyChanged(nameof(NuevoStock));
            OnPropertyChanged(nameof(NuevoRestar));
            OnPropertyChanged(nameof(NuevoMinimo));
            OnPropertyChanged(nameof(TextoBotonGuardar));
            OnPropertyChanged(nameof(EditarMinimo));
            OnPropertyChanged(nameof(ModoEdicion));
        }
    }
}