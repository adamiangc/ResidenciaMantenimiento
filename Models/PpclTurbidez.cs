using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ResidenciaMantenimiento.Models
{
    public class PpclTurbidez : INotifyPropertyChanged
    {
        public int Id { get; set; }

        private string _semana = "";
        public string Semana
        {
            get => _semana;
            set { _semana = value; OnPropertyChanged(); }
        }

        private string _fecha = string.Empty;
        public string Fecha
        {
            get => _fecha;
            set { _fecha = value; OnPropertyChanged(); }
        }

        public DateTime? FechaDate
        {
            get => DateTime.TryParse(Fecha, out var d) ? d : null;
            set { Fecha = value?.ToString("yyyy-MM-dd")                                                                                                                                                                                                                                                                                                                                  ?? ""; OnPropertyChanged(); }
        }

        private string _turbidezFria = string.Empty;
        public string TurbidezFria
        {
            get => _turbidezFria;
            set { _turbidezFria = value; OnPropertyChanged(); OnPropertyChanged(nameof(TurbidezFriaColor)); }
        }

        private string _turbidezCal = string.Empty;
        public string TurbidezCal
        {
            get => _turbidezCal;
            set { _turbidezCal = value; OnPropertyChanged(); OnPropertyChanged(nameof(TurbidezCalColor)); }
        }

        public string TurbidezFriaColor
        {
            get
            {
                if (string.IsNullOrWhiteSpace(TurbidezFria)) return "Transparent";
                if (decimal.TryParse(TurbidezFria.Replace(".", ","), out var v)) return v < 4 ? "#A7F3D0" : "#FECACA";
                return "#FECACA";
            }
        }

        public string TurbidezCalColor
        {
            get
            {
                if (string.IsNullOrWhiteSpace(TurbidezCal)) return "Transparent";
                if (decimal.TryParse(TurbidezCal.Replace(".", ","), out var v)) return v < 4 ? "#A7F3D0" : "#FECACA";
                return "#FECACA";
            }
        }

        private string _medidas = string.Empty;
        public string Medidas
        {
            get => _medidas;
            set { _medidas = value; OnPropertyChanged(); }
        }

        private string _puntoRevisado = string.Empty;
        public string PuntoRevisado
        {
            get => _puntoRevisado;
            set { _puntoRevisado = value; OnPropertyChanged(); }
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