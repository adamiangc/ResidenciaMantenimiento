using System;

namespace ResidenciaMantenimiento.Models
{
    public class ControlSeguridadItem
    {
        public int Id { get; set; }
        public string Uuid { get; set; } = "";
        public string Habitacion { get; set; } = "";
        public string HabTimbre { get; set; } = "";
        public string HabBusca { get; set; } = "";
        public string HabPila { get; set; } = "";
        public string AseoTimbre { get; set; } = "";
        public string AseoBusca { get; set; } = "";
        public string AseoPila { get; set; } = "";
        public string FechaRevision { get; set; } = "";
        public string Usuario { get; set; } = "";
        public bool IsDeleted { get; set; }
        public DateTime FechaModificacion { get; set; } = DateTime.Now;
    }
}