using System;

namespace ResidenciaMantenimiento.Models
{
    public class RepuestoUsado
    {
       
        public int Id { get; set; }

        
        public int MantenimientoId { get; set; }

        
        public int RepuestoId { get; set; }

        public int Cantidad { get; set; }

        public string SyncId { get; set; } = Guid.NewGuid().ToString();
    }
}