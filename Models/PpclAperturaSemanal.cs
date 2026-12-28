using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ResidenciaMantenimiento.Models
{
    public class PpclAperturaSemanal : INotifyPropertyChanged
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
            set { Fecha = value?.ToString("yyyy-MM-dd") ?? ""; OnPropertyChanged(); }
        }

        private string _observaciones = "";
        public string Observaciones
        {
            get => _observaciones;
            set { _observaciones = value; OnPropertyChanged(); }
        }

        private string _medidas = "";
        public string Medidas
        {
            get => _medidas;
            set { _medidas = value; OnPropertyChanged(); }
        }

        private string _puntosAbiertos = "";
        public string PuntosAbiertos
        {
            get => _puntosAbiertos;
            set { _puntosAbiertos = value; OnPropertyChanged(); }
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
        protected void OnPropertyChanged([CallerMemberName] string name = "")
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}