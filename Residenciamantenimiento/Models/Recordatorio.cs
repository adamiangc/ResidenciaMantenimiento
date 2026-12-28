using System;

namespace ResidenciaMantenimiento.Models
{
    public class Recordatorio
    {
        public int Id { get; set; }
        // public string Titulo { get; set; } = string.Empty; // Agrega esta línea
        public string? Uuid { get; set; }
        public DateTime Fecha { get; set; }
        public DateTime FechaModificacion { get; set; } = DateTime.Now;
        public int UbicacionId { get; set; }
        public string Tipo { get; set; } = string.Empty;
        public string Periodicidad { get; set; } = string.Empty; // Único, Mensual, Trimestral
        public string Descripcion { get; set; } = string.Empty;
        public bool Activo { get; set; } = true;
        public bool IsDeleted { get; set; }

        public string? PausadoHasta { get; set; }

        // Propiedad de navegación
        public string NombreUbicacion { get; set; } = string.Empty;

        public bool EstaPausado
        {
            get
            {
                if (string.IsNullOrEmpty(PausadoHasta)) return false;
                if (DateTime.TryParse(PausadoHasta, out var hasta))
                    return hasta > DateTime.Now;
                return false;
            }
        }

        public string PausadoHastaTexto
        {
            get
            {
                if (string.IsNullOrEmpty(PausadoHasta)) return "";
                if (DateTime.TryParse(PausadoHasta, out var hasta))
                {
                    if (hasta > DateTime.Now)
                        return $"⏸️ {hasta:HH:mm}";
                }
                return "";
            }
        }
        public string SyncId { get; set; } = Guid.NewGuid().ToString();
    }
}