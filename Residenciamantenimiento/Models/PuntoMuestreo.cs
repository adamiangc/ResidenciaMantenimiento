using System;

namespace ResidenciaMantenimiento.Models
{
    public class PuntoMuestreo
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string? Uuid { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime FechaModificacion { get; set; } = DateTime.Now;
    }
}