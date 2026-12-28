using System;

namespace ResidenciaMantenimiento.Models
{
    public class RegistroAgua
    {
        public int Id { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Today;

        // Elemento terminal (Ej: "Habitación 104 - Lavabo", "Acumulador", "Depósito")
        public string Elemento { get; set; } = string.Empty;

        // Columnas exactas de tu plantilla de firmas
        public double? TempAguaFria { get; set; }    // T.FRIA < 20°C
        public double? TempAguaCaliente { get; set; } // T.CALIENTE >= 50°C
        public double? Cloro { get; set; }           // Cloro (0.4 - 1.5 ppm)

        public string Estado { get; set; } = "OK";   // OK / Incidencia
        public string Observaciones { get; set; } = string.Empty;
        public string Responsable { get; set; } = string.Empty; // Quién lo firma
    }
}