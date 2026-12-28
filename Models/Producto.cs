namespace ResidenciaMantenimiento.Models
{
    public class Producto
    {
        public long Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string? Uuid { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime FechaModificacion { get; set; } = DateTime.Now;
    }
}