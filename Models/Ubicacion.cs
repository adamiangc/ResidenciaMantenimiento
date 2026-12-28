using System.Windows.Media;

namespace ResidenciaMantenimiento.Models
{
    public class Ubicacion
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Planta { get; set; } = string.Empty;
        public string Tipo { get; set; } = "Habitación";
        public string? Uuid { get; set; }                // 🆕 identidad global para sync
        public bool IsDeleted { get; set; }
        public DateTime FechaModificacion { get; set; }

        // Nueva propiedad para el conteo de averías recientes
        public int ConteoAverias { get; set; }

        // Lógica del semáforo
        public Brush ColorSemaforo => ConteoAverias switch
        {
            0 => Brushes.Transparent, // Sin averías, limpio
            1 => Brushes.LightGreen,  // 1 avería: Todo bien
            2 or 3 => Brushes.Gold,    // 2-3 averías: Atención (Amarillo)
            _ => Brushes.Tomato       // +3 averías: Crítico (Rojo)
        };

        public int ConteoAverias30Dias { get; set; }

        public int ConteoAveriasAnual { get; set; }


        // Color para el estado actual
        public Brush ColorSemaforoReciente => ConteoAverias30Dias switch
        {
            0 => Brushes.Transparent,
            1 or 2 => Brushes.LightGreen,
            3 => Brushes.Gold,
            _ => Brushes.Tomato
        };

        // Color para el deterioro a largo plazo
        public Brush ColorSemaforoHistorico => ConteoAveriasAnual switch
        {
            <= 4 => Brushes.LightGreen,
            <= 10 => Brushes.Gold,
            _ => Brushes.Tomato
        };
    }
}