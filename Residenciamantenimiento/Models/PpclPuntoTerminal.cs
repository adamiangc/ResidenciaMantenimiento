                                                                                                                                                                                                                                                                                using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace ResidenciaMantenimiento.Models
{
    public class PpclPuntoTerminal : INotifyPropertyChanged
    {
        public int Id { get; set; }
        public int PuntoMuestreoId { get; set; }

        // Solo para mostrar en la UI, no se mapea a BD
        public string NombrePunto { get; set; } = "";

        private string _fecha = string.Empty;
        public string Fecha
        {
            get => _fecha;
            set { _fecha = value; OnPropertyChanged(); OnPropertyChanged(nameof(FechaDate)); }
        }

        public DateTime? FechaDate
        {
            get => DateTime.TryParse(Fecha, out var d) ? d : null;
            set { Fecha = value?.ToString("yyyy-MM-dd") ?? ""; OnPropertyChanged(); }
        }

        private string _tFria = string.Empty;
        public string TFria
        {
            get => _tFria;
            set { _tFria = value; OnPropertyChanged(); OnPropertyChanged(nameof(TFriaColor)); }
        }

        private string _tCal = "";
        public string TCal
        {
            get => _tCal;
            set { _tCal = value; OnPropertyChanged(); OnPropertyChanged(nameof(TCalColor)); }
        }

        private string _cloro = "";
        public string Cloro
        {
            get => _cloro;
            set { _cloro = value; OnPropertyChanged(); OnPropertyChanged(nameof(CloroColor)); }
        }

        private string _estado = "OK";
        public string Estado
        {
            get => _estado;
            set { _estado = value; OnPropertyChanged(); }
        }

        private string _observaciones = "";
        public string Observaciones
        {
            get => _observaciones;
            set { _observaciones = value; OnPropertyChanged(); }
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

        public decimal TFriaDecimal
        {
            get => decimal.TryParse(TFria?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { TFria = value.ToString("F1", CultureInfo.InvariantCulture); OnPropertyChanged(); OnPropertyChanged(nameof(TFriaColor)); }
        }

        public decimal TCalDecimal
        {
            get => decimal.TryParse(TCal?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { TCal = value.ToString("F1", CultureInfo.InvariantCulture); OnPropertyChanged(); OnPropertyChanged(nameof(TCalColor)); }
        }

        public decimal CloroDecimal
        {
            get => decimal.TryParse(Cloro?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { Cloro = value.ToString("F2", CultureInfo.InvariantCulture); OnPropertyChanged(); OnPropertyChanged(nameof(CloroColor)); }
        }

        public string TFriaColor => ObtenerColor(TFria, v => v < 20);
        public string TCalColor => ObtenerColor(TCal, v => v >= 50);
        public string CloroColor => ObtenerColor(Cloro, v => v >= 0.2m && v <= 1.0m);

        private string ObtenerColor(string valor, Func<decimal, bool> condicion)
        {
            if (string.IsNullOrWhiteSpace(valor)) return "Transparent";
            if (decimal.TryParse(valor.Replace(".", ","), out var num))
                return condicion(num) ? "#A7F3D0" : "#FECACA";
            return "#FECACA";
        }

        public event PropertyChangedEventHandler? PropertyChanged = delegate { };
        protected void OnPropertyChanged([CallerMemberName] string name = "") =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}