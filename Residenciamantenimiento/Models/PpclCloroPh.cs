using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace ResidenciaMantenimiento.Models
{
    public class PpclCloroPh : INotifyPropertyChanged
    {
        public int Id { get; set; }

        private string _fecha = string.Empty;
        public string Fecha
        {
            get => _fecha;
            set { _fecha = value; OnPropertyChanged(); }
        }

        public DateTime? FechaDate
        {
            get => DateTime.TryParse(Fecha, out var d) ? d : null;
            set { Fecha = value?.ToString("yyyy-MM-dd") ?? ""; OnPropertyChanged(); }
        }

        private string _cloro = "";
        public string Cloro
        {
            get => _cloro;
            set { _cloro = value; OnPropertyChanged(); OnPropertyChanged(nameof(CloroColor)); }
        }

        private string _ph = "";
        public string Ph
        {
            get => _ph;
            set { _ph = value; OnPropertyChanged(); OnPropertyChanged(nameof(PhColor)); }
        }

        private string _puntoRevisado = "";
        public string PuntoRevisado
        {
            get => _puntoRevisado;
            set { _puntoRevisado = value; OnPropertyChanged(); }
        }

        private string _medidas = "";
        public string Medidas
        {
            get => _medidas;
            set { _medidas = value; OnPropertyChanged(); }
        }

        private string _firma = "";
        public string Firma
        {
            get => _firma;
            set { _firma = value; OnPropertyChanged(); }
        }

        private string _mes = "";
        public string Mes
        {
            get => _mes;
            set { _mes = value; OnPropertyChanged(); }
        }

        // ========== DECIMALES ==========
        public decimal CloroDecimal
        {
            get => decimal.TryParse(Cloro?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { Cloro = value.ToString("F2", CultureInfo.InvariantCulture); OnPropertyChanged(); OnPropertyChanged(nameof(CloroColor)); }
        }

        public decimal PhDecimal
        {
            get => decimal.TryParse(Ph?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { Ph = value.ToString("F1", CultureInfo.InvariantCulture); OnPropertyChanged(); OnPropertyChanged(nameof(PhColor)); }
        }

        // ========== ESTADO ==========
        private string _estado = "OK";
        public string Estado
        {
            get => _estado;
            set { _estado = value; OnPropertyChanged(); OnPropertyChanged(nameof(EstadoColor)); }
        }

        public string EstadoColor
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Estado)) return "Transparent";
                return Estado == "OK" ? "#A7F3D0" : "#FECACA";
            }
        }

        // ========== COLORES DE RANGO ==========
        public string CloroColor
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Cloro)) return "Transparent";
                if (decimal.TryParse(Cloro.Replace(".", ","), NumberStyles.Any, CultureInfo.InvariantCulture, out var valor))
                    return (valor >= 0.4m && valor <= 1.0m) ? "#A7F3D0" : "#FECACA";
                return "#FECACA";
            }
        }

        public string PhColor
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Ph)) return "Transparent";
                if (decimal.TryParse(Ph.Replace(".", ","), NumberStyles.Any, CultureInfo.InvariantCulture, out var valor))
                    return (valor >= 6.5m && valor <= 8.5m) ? "#A7F3D0" : "#FECACA";
                return "#FECACA";
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged = delegate { };
        protected void OnPropertyChanged([CallerMemberName] string name = "")
           => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}