using CommunityToolkit.Mvvm.ComponentModel;

namespace ResidenciaMantenimiento.Models
{
    // Heredar de ObservableObject permite que la UI "escuche" los cambios
    public partial class Repuesto : ObservableObject
    {
        private int _id;
        public int Id
        {
            get => _id;
            set => SetProperty(ref _id, value);
        }

        private string _codigo = string.Empty;
        public string Codigo
        {
            get => _codigo;
            set => SetProperty(ref _codigo, value);
        }

        private string _nombre = string.Empty;
        public string Nombre
        {
            get => _nombre;
            set => SetProperty(ref _nombre, value);
        }

        private int _stock;
        public int Stock
        {
            get => _stock;
            set
            {
                if (SetProperty(ref _stock, value))
                {
                    // Avisamos que IsBajoStock también cambió al cambiar el stock
                    OnPropertyChanged(nameof(IsBajoStock));
                }
            }
        }

        private int _minimo;
        public int Minimo
        {
            get => _minimo;
            set
            {
                if (SetProperty(ref _minimo, value))
                {
                    OnPropertyChanged(nameof(IsBajoStock));
                }
            }
        }

        // Esta es la propiedad que usa tu XAML para el color rojo
        public bool IsBajoStock => Stock <= Minimo;

        public string? Uuid { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime FechaModificacion { get; set; } = DateTime.Now;
        public string NombreCombo => string.IsNullOrWhiteSpace(Codigo)
    ? $"{Nombre} — Stock: {Stock}"
    : $"{Nombre} ({Codigo}) — Stock: {Stock}";
    }
}