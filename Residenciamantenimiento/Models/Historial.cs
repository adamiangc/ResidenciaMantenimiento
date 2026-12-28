using System;

namespace ResidenciaMantenimiento.Models
{
    public class Historial
    {
        public int Id { get; set; }
        public DateTime FechaHora { get; set; } = DateTime.Now;
        public string Accion { get; set; } = string.Empty;
        public string Entidad { get; set; } = string.Empty;
        public string Detalle { get; set; } = string.Empty;

        // Añadimos esto para que el XAML que busca "Fecha" funcione sin cambiar la vista
        public DateTime Fecha => FechaHora;
    }
}