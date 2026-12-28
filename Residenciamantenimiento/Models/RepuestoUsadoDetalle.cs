using System;

namespace ResidenciaMantenimiento.Models
{
    /// <summary>
    /// DTO para mostrar los repuestos usados en el detalle de una tarea.
    /// </summary>
    public class RepuestoUsadoDetalle
    {
        public int Id { get; set; }
        public int MantenimientoId { get; set; }
        public int RepuestoId { get; set; }
        public int Cantidad { get; set; }
        public string Nombre { get; set; } = "";
        public string Codigo { get; set; } = "";

        // Texto combinado para mostrar en la UI
        public string NombreMostrar =>
            string.IsNullOrWhiteSpace(Codigo) ? Nombre : $"{Nombre} ({Codigo})";

        public string CantidadTexto => $"×{Cantidad}";
    }
}