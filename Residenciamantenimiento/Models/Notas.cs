
using System;

namespace ResidenciaMantenimiento.Models
{
    public class Notas
    {
        public int Id { get; set; }
        public string Uuid { get; set; } = Guid.NewGuid().ToString();
        public string Titulo { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public string Fecha { get; set; } = "";          // "yyyy-MM-dd"
        public string Hora { get; set; } = "";           // "HH:mm"
        public string Prioridad { get; set; } = "media"; // "baja" | "media" | "alta"
        public int UbicacionId { get; set; }
        public bool Completada { get; set; }
        public bool IsDeleted { get; set; }
        public string FechaCreacion { get; set; } = "";
        public DateTime FechaModificacion { get; set; } = DateTime.Now;

        // 🆕 Pausa individual por nota (réplica de Recordatorio.PausadoHasta)
        public string? PausadoHasta { get; set; }        // ISO 8601 o null

        // ── Propiedades auxiliares (NO van a la BD) ──
        public string NombreUbicacion { get; set; } = "";

        /// <summary>
        /// True si la nota está pausada en este momento.
        /// Réplica de Recordatorio.EstaPausado.
        /// </summary>
        public bool EstaPausado =>
            !string.IsNullOrEmpty(PausadoHasta) &&
            DateTime.TryParse(PausadoHasta, out var h) && h > DateTime.Now;

        /// <summary>
        /// Texto "⏸️ HH:mm" si está pausada, vacío si no.
        /// Para mostrar en la vista Notas.
        /// </summary>
        public string PausadoHastaTexto
        {
            get
            {
                if (string.IsNullOrEmpty(PausadoHasta)) return "";
                if (!DateTime.TryParse(PausadoHasta, out var h)) return "";
                if (h <= DateTime.Now) return "";
                return $"⏸️ {h:HH:mm}";
            }
        }

        public string PrioridadTexto => Prioridad switch
        {
            "alta" => "🔴 Alta",
            "baja" => "🟢 Baja",
            _ => "🟠 Media"
        };

        public bool EsHoy =>
            Fecha == DateTime.Today.ToString("yyyy-MM-dd");

        public bool EsAtrasada =>
            !Completada &&
            string.Compare(Fecha, DateTime.Today.ToString("yyyy-MM-dd")) < 0;
    }
}