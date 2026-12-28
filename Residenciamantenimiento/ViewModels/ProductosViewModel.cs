using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Data;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class ProductosViewModel : ObservableObject
    {
        private readonly DatabaseService _db;
        private bool _suppressReactividad = false;

        public ObservableCollection<Producto> Productos { get; } = new();
        public ICollectionView ProductosView { get; }

        [ObservableProperty] private string _fastProdDesc = "";
        [ObservableProperty] private string _fastProdCode = "";
        [ObservableProperty] private long? _editingProdId;
        [ObservableProperty] private bool _dupAlertVisible;
        [ObservableProperty] private bool _canSaveProd = true;
        [ObservableProperty] private string _filtroTexto = "";

        public string SaveButtonText => EditingProdId.HasValue ? "Actualizar" : "Registrar";

        public ProductosViewModel()
        {
            _db = App.Database;
            ProductosView = CollectionViewSource.GetDefaultView(Productos);

            ProductosView.Filter = item =>
            {
                if (item is not Producto p) return false;
                if (p.IsDeleted) return false;
                if (string.IsNullOrWhiteSpace(FiltroTexto)) return true;

                var token = FiltroTexto.ToLower().Trim();
                return (p.Codigo?.ToLower().Contains(token) ?? false) ||
                       (p.Descripcion?.ToLower().Contains(token) ?? false);
            };

            CargarProductos();
        }

        partial void OnFastProdDescChanged(string value)
        {
            if (!_suppressReactividad) ActualizarFormularioEnVivo();
        }

        partial void OnFiltroTextoChanged(string value) => ProductosView.Refresh();
        partial void OnEditingProdIdChanged(long? value) => OnPropertyChanged(nameof(SaveButtonText));

        private void ActualizarFormularioEnVivo()
        {
            string descripcion = FastProdDesc.Trim();
            long? excluirId = EditingProdId;

            if (descripcion.Length < 3)
            {
                FastProdCode = string.Empty;
                DupAlertVisible = false;
                CanSaveProd = true;
                return;
            }

            bool esDuplicado = Productos.Any(p =>
                !p.IsDeleted &&
                (p.Descripcion?.Trim().Equals(descripcion, StringComparison.OrdinalIgnoreCase) ?? false) &&
                p.Id != excluirId);

            if (esDuplicado)
            {
                FastProdCode = "DUPLICADO";
                DupAlertVisible = true;
                CanSaveProd = false;
                return;
            }

            DupAlertVisible = false;
            CanSaveProd = true;
            FastProdCode = GenerarCodigoUnico(descripcion, excluirId);
        }

        private string GenerarCodigoUnico(string desc, long? excluirId)
        {
            string clean = desc.Replace(" ", "").ToUpper();
            string prefix = clean.Substring(0, Math.Min(3, clean.Length));
            if (prefix.Length < 3) return string.Empty;

            var numeros = Productos
                .Where(p => !p.IsDeleted && p.Id != excluirId && p.Codigo != null && p.Codigo.ToUpper().StartsWith(prefix))
                .Select(p => p.Codigo.Substring(prefix.Length))
                .Select(s => int.TryParse(s, out int n) ? n : 0)
                .ToList();

            int maxNum = numeros.Count > 0 ? numeros.Max() : 0;
            return $"{prefix}{(maxNum + 1):D2}";
        }

        [RelayCommand]
        private void SaveProd()
        {
            if (FastProdDesc.Trim().Length < 3 || string.IsNullOrWhiteSpace(FastProdCode) || FastProdCode == "DUPLICADO")
            {
                MessageBox.Show("El producto o el código generado no son válidos.", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (EditingProdId.HasValue)
            {
                var existente = Productos.FirstOrDefault(p => p.Id == EditingProdId.Value);
                if (existente != null)
                {
                    existente.Descripcion = FastProdDesc.Trim();
                    existente.FechaModificacion = DateTime.Now;
                    _db.UpdateProducto(existente);
                }
            }
            else
            {
                var nuevo = new Producto
                {
                    Uuid = Guid.NewGuid().ToString(),
                    Codigo = FastProdCode,
                    Descripcion = FastProdDesc.Trim(),
                    IsDeleted = false,
                    FechaModificacion = DateTime.Now
                };
                _db.InsertProducto(nuevo);
            }

            LimpiarFormulario();
            CargarProductos();
        }

        [RelayCommand] private void CancelProd() => LimpiarFormulario();

        [RelayCommand]
        private void CargarProducto(Producto? p)
        {
            if (p == null) return;
            _suppressReactividad = true;
            try
            {
                EditingProdId = p.Id;
                FastProdDesc = p.Descripcion ?? string.Empty;
                FastProdCode = p.Codigo ?? string.Empty;
                DupAlertVisible = false;
                CanSaveProd = true;
            }
            finally
            {
                _suppressReactividad = false;
            }
        }

        [RelayCommand]
        private void EliminarProducto(Producto? p)
        {
            if (p == null) return;

            var result = MessageBox.Show($"¿Eliminar el producto {p.Codigo}?", "Confirmar",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            p.Codigo = $"{p.Codigo}_DEL_{Guid.NewGuid().ToString("N").Substring(0, 8)}";
            p.IsDeleted = true;
            p.FechaModificacion = DateTime.Now;
            _db.UpdateProducto(p);

            if (!string.IsNullOrWhiteSpace(p.Uuid))
            {
                _db.RegistrarBorrado(p.Uuid, "Producto");
            }
            else
            {
                RotatingFileLogger.Instance.Error(
                    $"[PRODUCTOS] No se pudo registrar borrado: producto Id={p.Id} no tiene Uuid");
            }

            if (EditingProdId == p.Id) LimpiarFormulario();
            CargarProductos();
        }

        private void LimpiarFormulario()
        {
            FastProdDesc = "";
            FastProdCode = "";
            EditingProdId = null;
            DupAlertVisible = false;
            CanSaveProd = false;

            OnPropertyChanged(nameof(FastProdDesc));
            OnPropertyChanged(nameof(FastProdCode));
            OnPropertyChanged(nameof(EditingProdId));
            OnPropertyChanged(nameof(DupAlertVisible));
            OnPropertyChanged(nameof(CanSaveProd));
            OnPropertyChanged(nameof(SaveButtonText));
        }

        private void CargarProductos()
        {
            var lista = _db.GetProductos();
            Productos.Clear();
            foreach (var p in lista) Productos.Add(p);
            ProductosView.Refresh();
        }

        public void RefrescarDesdeDb() => CargarProductos();
    }
}