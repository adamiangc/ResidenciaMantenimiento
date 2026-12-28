using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace ResidenciaMantenimiento.Models
{
    public class PpclAcumuladorRetorno : INotifyPropertyChanged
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

        private string _acumulador = "";
        public string Acumulador
        {
            get => _acumulador;
            set { _acumulador = value; OnPropertyChanged(); OnPropertyChanged(nameof(AcumuladorColor)); }
        }

        private string _retorno = "";
        public string Retorno
        {
            get => _retorno;
            set { _retorno = value; OnPropertyChanged(); OnPropertyChanged(nameof(RetornoColor)); }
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
        public decimal AcumuladorDecimal
        {
            get => decimal.TryParse(Acumulador?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { Acumulador = value.ToString("F1", CultureInfo.InvariantCulture); OnPropertyChanged(); OnPropertyChanged(nameof(AcumuladorColor)); }
        }

        public decimal RetornoDecimal
        {
            get => decimal.TryParse(Retorno?.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            set { Retorno = value.ToString("F1", CultureInfo.InvariantCulture); OnPropertyChanged(); OnPropertyChanged(nameof(RetornoColor)); }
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
        public string AcumuladorColor
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Acumulador)) return "Transparent";
                if (decimal.TryParse(Acumulador.Replace(".", ","), NumberStyles.Any, CultureInfo.InvariantCulture, out var valor))
                    return valor >= 60 ? "#A7F3D0" : "#FECACA";
                return "#FECACA";
            }
        }

        public string RetornoColor
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Retorno)) return "Transparent";
                if (decimal.TryParse(Retorno.Replace(".", ","), NumberStyles.Any, CultureInfo.InvariantCulture, out var valor))
                    return valor >= 50 ? "#A7F3D0" : "#FECACA";
                return "#FECACA";
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged = delegate { };
        protected void OnPropertyChanged([CallerMemberName] string name = "")
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}