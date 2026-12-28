using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Data;
using System.IO;
namespace ResidenciaMantenimiento.ViewModels
{
    public partial class UbicacionesViewModel : ObservableObject
    {
        private readonly DatabaseService _dbService;

        [ObservableProperty]
        private ObservableCollection<Ubicacion> _listaUbicaciones = new();

        [ObservableProperty]
        private string _nombreNuevaUbicacion = string.Empty;

        [ObservableProperty]
        private Ubicacion? _ubicacionSeleccionada;

        [ObservableProperty]
        private ObservableCollection<string> _tiposUbicacion = new() { "Habitación", "Pasillo", "Exterior", "Almacén" };

        [ObservableProperty]
        private string _tipoSeleccionado = "Habitación";

        [ObservableProperty]
        private bool _isEditing = false;

        [ObservableProperty]
        private Ubicacion? _ubicacionEnEdicion;

        [ObservableProperty]
        private string _plantaNuevaUbicacion = string.Empty;

        public UbicacionesViewModel()
        {
            _dbService = new DatabaseService();
            TiposUbicacion = new ObservableCollection<string>(_dbService.GetTiposUbicacion());
            TipoSeleccionado = TiposUbicacion.FirstOrDefault() ?? "";
            CargarUbicaciones();
        }

        private void CargarUbicaciones()
        {
            var datos = _dbService.GetUbicacionesActivas();
            ListaUbicaciones = new ObservableCollection<Ubicacion>(datos);
        }

        [RelayCommand]
        private void AgregarUbicacion()
        {
            if (string.IsNullOrWhiteSpace(NombreNuevaUbicacion)) return;

            var nueva = new Ubicacion { Nombre = NombreNuevaUbicacion };
            _dbService.InsertUbicacion(nueva);

            NombreNuevaUbicacion = string.Empty;
            CargarUbicaciones();
        }

        [RelayCommand]
        private void EditarUbicacion(Ubicacion ubicacion)
        {
            if (ubicacion == null) return;

            _dbService.UpdateUbicacion(ubicacion);
            MessageBox.Show("Cambios guardados con éxito.", "Actualizar", MessageBoxButton.OK, MessageBoxImage.Information);
            CargarUbicaciones();
        }

        [RelayCommand]
        private void EliminarUbicacion(Ubicacion ubicacion)
        {
            if (ubicacion == null) return;

            var result = MessageBox.Show(
                $"¿Marcar '{ubicacion.Nombre}' como eliminada? Se sincronizará con el móvil.",
                "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            try
            {
                ubicacion.IsDeleted = true;
                ubicacion.FechaModificacion = DateTime.Now;
                _dbService.UpdateUbicacion(ubicacion);

                if (!string.IsNullOrWhiteSpace(ubicacion.Uuid))
                    _dbService.RegistrarBorrado(ubicacion.Uuid, "Ubicacion");
                else
                    _dbService.RegistrarBorrado(ubicacion.Id.ToString(), "Ubicacion");

                CargarUbicaciones();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al eliminar: {ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void AgregarNuevoTipo()
        {
            var dialog = new Window
            {
                Title = "Añadir Nuevo Tipo",
                Width = 360,
                Height = 220,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.ToolWindow,
                Background = System.Windows.Media.Brushes.White
            };

            var panel = new StackPanel { Margin = new Thickness(20) };

            panel.Children.Add(new TextBlock
            {
                Text = "Nombre del nuevo tipo",
                FontWeight = System.Windows.FontWeights.SemiBold,
                FontSize = 14,
                Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(51, 65, 85)),
                Margin = new Thickness(0, 0, 0, 8)
            });

            var txtInput = new TextBox
            {
                Height = 36,
                FontSize = 14,
                Padding = new Thickness(8, 0, 8, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 16)
            };
            panel.Children.Add(txtInput);

            var btnPanel = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var btnCancelar = new Button
            {
                Content = "Cancelar",
                Width = 90,
                Height = 34,
                Margin = new Thickness(0, 0, 8, 0),
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(226, 232, 240)),
                Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(51, 65, 85)),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            var btnConfirmar = new Button
            {
                Content = "Añadir",
                Width = 90,
                Height = 34,
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(59, 130, 246)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = System.Windows.FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand
            };

            btnCancelar.Click += (s, e) => dialog.DialogResult = false;
            btnConfirmar.Click += (s, e) => dialog.DialogResult = true;

            btnPanel.Children.Add(btnCancelar);
            btnPanel.Children.Add(btnConfirmar);
            panel.Children.Add(btnPanel);

            dialog.Content = panel;
            dialog.Loaded += (s, e) => txtInput.Focus();

            if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(txtInput.Text))
            {
                string nuevo = txtInput.Text.Trim();
                nuevo = char.ToUpper(nuevo[0]) + nuevo.Substring(1).ToLower();

                if (!TiposUbicacion.Contains(nuevo))
                {
                    _dbService.InsertTipoUbicacion(nuevo);
                    TiposUbicacion.Add(nuevo);
                    TipoSeleccionado = nuevo;
                    MessageBox.Show($"Tipo '{nuevo}' añadido correctamente.", "Éxito",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show($"El tipo '{nuevo}' ya existe.", "Aviso",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        [RelayCommand]
        private void PrepararEdicion(Ubicacion u)
        {
            IsEditing = true;
            UbicacionEnEdicion = u;
            NombreNuevaUbicacion = u.Nombre;
            PlantaNuevaUbicacion = u.Planta;
            TipoSeleccionado = u.Tipo;
        }

        [RelayCommand]
        private void CancelarEdicion()
        {
            IsEditing = false;
            UbicacionEnEdicion = null;
            NombreNuevaUbicacion = string.Empty;
            PlantaNuevaUbicacion = string.Empty;
            TipoSeleccionado = TiposUbicacion.FirstOrDefault() ?? "";
        }

        [RelayCommand]
        private void Guardar()
        {
            if (string.IsNullOrWhiteSpace(NombreNuevaUbicacion)) return;

            if (IsEditing && UbicacionEnEdicion != null)
            {
                UbicacionEnEdicion.Nombre = NombreNuevaUbicacion;
                UbicacionEnEdicion.Planta = PlantaNuevaUbicacion;
                UbicacionEnEdicion.Tipo = TipoSeleccionado;

                _dbService.UpdateUbicacion(UbicacionEnEdicion);
                MessageBox.Show("Ubicación actualizada correctamente.");
            }
            else
            {
                var nueva = new Ubicacion
                {
                    Nombre = NombreNuevaUbicacion,
                    Planta = PlantaNuevaUbicacion,
                    Tipo = TipoSeleccionado
                };
                _dbService.InsertUbicacion(nueva);
            }

            CancelarEdicion();
            CargarUbicaciones();
        }

        // ═══════════════════════════════════════════════════════════
        //  IMPRESIÓN CON VISTA PREVIA
        // ═══════════════════════════════════════════════════════════



        [RelayCommand]
        private void ImprimirUbicaciones()
        {
            if (ListaUbicaciones == null || ListaUbicaciones.Count == 0)
            {
                MessageBox.Show("No hay ubicaciones para imprimir.", "Vista previa",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                // ── 1. DataTable con las 3 columnas que quieres ────────────
                var dt = new DataTable();
                dt.Columns.Add("NOMBRE", typeof(string));
                dt.Columns.Add("PLANTA", typeof(string));
                dt.Columns.Add("TIPO", typeof(string));

                foreach (var u in ListaUbicaciones)
                {
                    dt.Rows.Add(
                        u.Nombre ?? "",
                        u.Planta ?? "",
                        u.Tipo ?? ""
                    );
                }

                // ── 2. PDF temporal (misma carpeta que Informes) ───────────
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Residencia_Preview");

                if (!Directory.Exists(folder))
                    Directory.CreateDirectory(folder);

                string tempPath = Path.Combine(folder,
                    $"temp_ubicaciones_{DateTime.Now:HHmmssfff}.pdf");

                string titulo = "Gestión de Ubicaciones";
                string subtitulo = $"Total: {ListaUbicaciones.Count} ubicación(es) · " +
                                   $"Generado el {DateTime.Now:dd/MM/yyyy HH:mm}";

                ReportService.GenerarCualquierInforme(tempPath, titulo, subtitulo, dt);

                // ── 3. Abrir la MISMA ventana de vista previa de Informes ──
                var ventana = new Views.VistaPreviaPdfWindow(
                    tempPath,
                    titulo,
                    $"Ubicaciones_{DateTime.Now:yyyyMMdd_HHmm}.pdf");

                ventana.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al generar la vista previa:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void IrAInformeUbicacion(Ubicacion u)
        {
            if (u == null) return;

            VariablesGlobales.DebeCargarAutomaticamente = true;
            VariablesGlobales.UbicacionIdSeleccionada = u.Id;
            VariablesGlobales.UbicacionNombreSeleccionada = u.Nombre;
            VariablesGlobales.InformePorDefecto = "Ficha Técnica por Ubicación";

            if (Application.Current.MainWindow.DataContext is MainViewModel mainVM)
            {
                mainVM.CurrentView = new InformesViewModel();
            }
        }
    }
}