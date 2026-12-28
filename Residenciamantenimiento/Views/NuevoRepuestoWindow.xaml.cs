using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ResidenciaMantenimiento.Models;

namespace ResidenciaMantenimiento.Views
{
    public partial class NuevoRepuestoWindow : Window
    {
        /// <summary>
        /// Repuesto creado o reutilizado. Null si el usuario canceló.
        /// </summary>
        public Repuesto? RepuestoCreado { get; private set; }

        /// <summary>
        /// Cantidad usada en la tarea.
        /// </summary>
        public int CantidadUsada { get; private set; }

        /// <summary>
        /// True si el producto ya existía en catálogo y solo se ha creado el repuesto.
        /// </summary>
        public bool ProductoReutilizado { get; private set; }

        public NuevoRepuestoWindow()
        {
            InitializeComponent();
            Loaded += (s, e) => TxtDescripcion.Focus();
        }

        // ── Eventos ────────────────────────────────────────────────

        private void TxtDescripcion_TextChanged(object sender, TextChangedEventArgs e)
        {
            string desc = TxtDescripcion.Text?.Trim() ?? "";

            // Si tiene menos de 3 letras, limpiar código y avisos
            if (desc.Length < 3)
            {
                TxtCodigo.Text = "";
                TxtAviso.Visibility = Visibility.Collapsed;
                return;
            }

            var db = App.Database;
            if (db == null) return;

            // 1. ¿Existe ya un producto con esa descripción?
            var productos = db.GetProductos();
            var existente = productos.FirstOrDefault(p =>
                !p.IsDeleted &&
                string.Equals(p.Descripcion?.Trim(), desc, StringComparison.OrdinalIgnoreCase));

            if (existente != null)
            {
                // Reutilizamos: mostramos su código
                TxtCodigo.Text = existente.Codigo ?? "";
                TxtAviso.Text = $"ℹ️ Ya existe un producto con esa descripción. Se reutilizará su código.";
                TxtAviso.Foreground = System.Windows.Media.Brushes.SteelBlue;
                TxtAviso.Visibility = Visibility.Visible;
                return;
            }

            // 2. No existe → generamos uno nuevo
            string nuevoCodigo = GenerarCodigoUnico(desc, productos);
            TxtCodigo.Text = nuevoCodigo;
            TxtAviso.Visibility = Visibility.Collapsed;
        }

        private void BtnCrear_Click(object sender, RoutedEventArgs e)
        {
            TxtMensaje.Visibility = Visibility.Collapsed;

            // ── Validaciones ──
            string desc = TxtDescripcion.Text?.Trim() ?? "";
            string codigo = TxtCodigo.Text?.Trim() ?? "";

            if (desc.Length < 3)
            {
                MostrarError("La descripción debe tener al menos 3 letras.");
                return;
            }
            if (string.IsNullOrWhiteSpace(codigo) || codigo == "DUPLICADO")
            {
                MostrarError("El código no es válido.");
                return;
            }
            if (!int.TryParse(TxtCantidadUsada.Text?.Trim(), out int cantidad) || cantidad <= 0)
            {
                MostrarError("La cantidad usada debe ser un número mayor que 0.");
                return;
            }
            if (!int.TryParse(TxtStock.Text?.Trim(), out int stock) || stock < 0)
            {
                MostrarError("El stock inicial debe ser un número mayor o igual que 0.");
                return;
            }
            if (!int.TryParse(TxtMinimo.Text?.Trim(), out int minimo) || minimo < 0)
            {
                MostrarError("El stock mínimo debe ser un número mayor o igual que 0.");
                return;
            }
            if (cantidad > stock)
            {
                MostrarError($"No puedes usar {cantidad} unidades si el stock inicial es {stock}.");
                return;
            }

            var db = App.Database;
            if (db == null)
            {
                MostrarError("No hay conexión con la base de datos.");
                return;
            }

            try
            {
                // ── 1. Producto ──
                var productos = db.GetProductos();
                var productoExistente = productos.FirstOrDefault(p =>
                    !p.IsDeleted &&
                    string.Equals(p.Descripcion?.Trim(), desc, StringComparison.OrdinalIgnoreCase));

                Producto productoFinal;

                if (productoExistente != null)
                {
                    productoFinal = productoExistente;
                    ProductoReutilizado = true;
                }
                else
                {
                    productoFinal = new Producto
                    {
                        Id = DateTime.UtcNow.Ticks,   // mismo criterio que ProductosViewModel
                        Codigo = codigo,
                        Descripcion = desc,
                        Uuid = Guid.NewGuid().ToString(),
                        IsDeleted = false,
                        FechaModificacion = DateTime.Now
                    };
                    db.InsertProducto(productoFinal);
                }

                // ── 2. Repuesto ──
                var repuestos = db.GetRepuestos();
                var repuestoExistente = repuestos.FirstOrDefault(r =>
                    !r.IsDeleted &&
                    string.Equals(r.Codigo?.Trim(), productoFinal.Codigo, StringComparison.OrdinalIgnoreCase));

                if (repuestoExistente != null)
                {
                    // Ya existe un repuesto con ese código: sumamos stock
                    repuestoExistente.Stock += stock;
                    if (minimo > 0) repuestoExistente.Minimo = minimo;
                    repuestoExistente.FechaModificacion = DateTime.Now;
                    db.UpdateRepuesto(repuestoExistente);

                    RepuestoCreado = repuestoExistente;
                }
                else
                {
                    var nuevoRepuesto = new Repuesto
                    {
                        Codigo = productoFinal.Codigo,
                        Nombre = productoFinal.Descripcion,
                        Stock = stock,
                        Minimo = minimo,
                        Uuid = Guid.NewGuid().ToString(),
                        IsDeleted = false,
                        FechaModificacion = DateTime.Now
                    };
                    db.AddRepuesto(nuevoRepuesto);

                    // Recuperar el Id generado
                    var todos = db.GetRepuestos();
                    var creado = todos.FirstOrDefault(r =>
                        string.Equals(r.Codigo?.Trim(), nuevoRepuesto.Codigo, StringComparison.OrdinalIgnoreCase));

                    if (creado == null)
                    {
                        MostrarError("El repuesto se creó, pero no se pudo recuperar. Revísalo en Inventario.");
                        return;
                    }
                    RepuestoCreado = creado;
                }

                CantidadUsada = cantidad;

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MostrarError($"Error al crear: {ex.Message}");
            }
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        // ── Helpers ────────────────────────────────────────────────

        private void MostrarError(string mensaje)
        {
            TxtMensaje.Text = mensaje;
            TxtMensaje.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Misma lógica que ProductosViewModel.GenerarCodigoUnico.
        /// </summary>
        private string GenerarCodigoUnico(string desc, System.Collections.Generic.List<Producto> productos)
        {
            string clean = desc.Replace(" ", "").ToUpper();
            string prefix = clean.Substring(0, Math.Min(3, clean.Length));
            if (prefix.Length < 3) return string.Empty;

            var numeros = productos
                .Where(p => !p.IsDeleted && p.Codigo != null && p.Codigo.ToUpper().StartsWith(prefix))
                .Select(p => p.Codigo.Substring(prefix.Length))
                .Select(s => int.TryParse(s, out int n) ? n : 0)
                .ToList();

            int maxNum = numeros.Count > 0 ? numeros.Max() : 0;
            return $"{prefix}{(maxNum + 1):D2}";
        }
    }
}