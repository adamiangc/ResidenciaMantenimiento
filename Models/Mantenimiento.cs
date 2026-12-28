using System;

namespace ResidenciaMantenimiento.Models
{
    public class Mantenimiento
    {
        public int Id { get; set; }
        public string? Uuid { get; set; }
        public DateTime? Fecha { get; set; } = DateTime.Now;
        public DateTime? FechaProgramada { get; set; } = DateTime.Now;

        public DateTime FechaModificacion { get; set; } = DateTime.Now;
        public int UbicacionId { get; set; }
        public string NombreUbicacion { get; set; } = "";

        public string Tipo { get; set; } = "Preventivo";
        public string Categoria { get; set; } = "General";

        public string Descripcion { get; set; } = "";
        public string Estado { get; set; } = "Pendiente";
        public int Urgente { get; set; }
        public string Tecnico { get; set; } = "No asignado";

        public int? RecordatorioId { get; set; } = null;
        public bool IsDeleted { get; set; }
        public string ColorEstado { get; set; } = "#FFFFFF";

        public string TooltipText =>
            $"Técnico: {Tecnico ?? "No asignado"}\n" +
            $"Fecha creación: {Fecha:dd/MM/yyyy}\n" +
            $"Fecha programada: {FechaProgramada:dd/MM/yyyy}\n" +
            $"Categoría: {Categoria}\n" +
            $"Descripción: {Descripcion}";

        /// <summary>
        /// Desde dónde se finalizó la tarea: null (no finalizada), "PC" o "Movil".
        /// </summary>
        public string? FinalizadoDesde { get; set; }

        // 🆕 Pausa individual por tarea (réplica de Notas y Recordatorios)
        public string? PausadoHasta { get; set; }        // ISO 8601 o null

        /// <summary>
        /// True si la tarea está pausada en este momento.
        /// </summary>
        public bool EstaPausada =>
            !string.IsNullOrEmpty(PausadoHasta) &&
            DateTime.TryParse(PausadoHasta, out var h) && h > DateTime.Now;

        /// <summary>
        /// Texto "⏸️ HH:mm" si está pausada, vacío si no.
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

        public string EstadoMostrar
        {
            get
            {
                if (string.Equals(Estado, "Finalizado", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(FinalizadoDesde, "Movil", StringComparison.OrdinalIgnoreCase))
                {
                    return "En revisión";
                }
                return Estado;
            }
        }

        public Mantenimiento() { }
    }
}