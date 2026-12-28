using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace ResidenciaMantenimiento.Models
{
    public partial class DiaCalendario : ObservableObject
    {
        public DateTime Fecha { get; set; }
        public int NumeroDia => Fecha.Day;
        public bool EsMesActual { get; set; }
        public bool EsHoy => Fecha.Date == DateTime.Today;

        [ObservableProperty] private bool _tieneMantenimientos;
        [ObservableProperty] private bool _tieneRecordatorios;
        [ObservableProperty] private bool _tieneUrgentes;
    }
}