using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace ResidenciaMantenimiento.Models
{
    public class PpclIncendios : INotifyPropertyChanged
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

        private string _temperatura = string.Empty;
        public string Temperatura
        {
            get => _temperatura;
            set { _temperatura = value; OnPropertyChanged(); }
        }

        private string _cloro = string.Empty;
        public string Cloro
        {
            get => _cloro;
            set { _cloro = value; OnPropertyChanged(); }
        }

        private string _ph = string.Empty;
        public string Ph
        {
            get => _ph;
            set { _ph = value; OnPropertyChanged(); }
        }

        private string _medidas = string.Empty;
        public string Medidas
        {
            get => _medidas;
            set { _medidas = value; OnPropertyChanged(); }
        }

        private string _firma = string.Empty;
        public string Firma
        {
            get => _firma;
            set { _firma = value; OnPropertyChanged(); }
        }

        private string _mes = string.Empty;
        public string Mes
        {
            get => _mes;
            set { _mes = value; OnPropertyChanged(); }
        }

        // ========== DECIMALES ==========
        public decimal TemperaturaDecimal
        {
            get => decimal.TryParse(Temperatura?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { Temperatura = value.ToString("F1", CultureInfo.InvariantCulture); OnPropertyChanged(); }
        }

        public decimal CloroDecimal
        {
            get => decimal.TryParse(Cloro?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { Cloro = value.ToString("F2", CultureInfo.InvariantCulture); OnPropertyChanged(); }
        }

        public decimal PhDecimal
        {
            get => decimal.TryParse(Ph?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { Ph = value.ToString("F1", CultureInfo.InvariantCulture); OnPropertyChanged(); }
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

        public event PropertyChangedEventHandler? PropertyChanged = delegate { };
        protected void OnPropertyChanged([CallerMemberName] string name = "") =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}