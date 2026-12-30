using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System.Collections.ObjectModel;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Windows;
using static QRCoder.PayloadGenerator.SwissQrCode;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class ContactosViewModel : ObservableObject
    {
        private readonly DatabaseService _db;

        [ObservableProperty]
        private ObservableCollection<Contactos> _contactos = new();

        [ObservableProperty]
        private Contactos? _contactoSeleccionado;

        [ObservableProperty]
        private string _filtroBusqueda = string.Empty;

        public ContactosViewModel()
        {
            _db = App.Database;
            CargarContactos();
        }

        [RelayCommand]
        public void CargarContactos()
        {
            _db.RepararContactosSinUuid();
            var lista = _db.GetContactos();
            Contactos = new ObservableCollection<Contactos>(lista);
            OnPropertyChanged(nameof(ContactosFiltrados));
        }

        // Propiedad para filtrar
        public ObservableCollection<Contactos> ContactosFiltrados
        {
            get
            {
                if (string.IsNullOrWhiteSpace(FiltroBusqueda))
                    return Contactos;
                var filtro = FiltroBusqueda.ToLower();
                return new ObservableCollection<Contactos>(
                    Contactos.Where(c =>
                        (c.Nombre?.ToLower().Contains(filtro) ?? false) ||
                        (c.Empresa?.ToLower().Contains(filtro) ?? false) ||
                        (c.Telefono?.ToLower().Contains(filtro) ?? false)
                    ));
            }
        }

        partial void OnFiltroBusquedaChanged(string value)
        {
            OnPropertyChanged(nameof(ContactosFiltrados));
        }

        [RelayCommand]
        private void AgregarContacto()
        {
            // Añadir una fila vacía a la colección local (no a la BD)
            var nuevo = new Contactos { Nombre = "", Telefono = "", Uuid = Guid.NewGuid().ToString() };           
            Contactos.Add(nuevo);
            OnPropertyChanged(nameof(ContactosFiltrados));
        }


        [RelayCommand]
        private void GuardarCambios()
        {
            // 1. Insertar nuevos (Id == 0)
            foreach (var c in Contactos.Where(c => c.Id == 0))
            {
                c.Id = _db.InsertContacto(c);   // ahora devuelve el ID real
            }

            // 2. Actualizar los existentes (Id > 0)
            foreach (var c in Contactos.Where(c => c.Id > 0))
            {
                _db.UpdateContacto(c);
            }

            // 3. Recargar la lista desde la base de datos (así se reflejan eliminaciones)
            CargarContactos();
            MessageBox.Show("Cambios guardados correctamente.", "Éxito",
                            MessageBoxButton.OK, MessageBoxImage.Information);
        }

        [RelayCommand]
        private void CancelarCambios()
        {
            // Si hay cambios pendientes, confirmar antes de descartar
            var confirm = MessageBox.Show(
                "¿Descartar los cambios no guardados?",
                "Cancelar cambios",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            // Recargar la lista desde la base de datos → descarta lo editado
            CargarContactos();

            MessageBox.Show("Cambios descartados.", "Cancelado",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        [RelayCommand]
        private void EliminarContacto(object? parameter)
        {
            if (parameter is Contactos contacto)
            {
                var result = MessageBox.Show($"¿Eliminar a {contacto.Nombre}?", "Confirmar",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result == MessageBoxResult.Yes)
                {
                    _db.DeleteContacto(contacto.Id);
                    CargarContactos();
                    MessageBox.Show("Contacto eliminado correctamente.", "Éxito",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            else
            {
                // Si se pulsa en la fila nueva, simplemente ignorar
                System.Diagnostics.Debug.WriteLine("Intento de eliminar fila no válida");
            }
        }


    }
}