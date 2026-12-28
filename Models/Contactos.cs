using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ResidenciaMantenimiento.Models
{
    public class Contactos
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;      
        public string Empresa { get; set; } = string.Empty;     
        public string Telefono { get; set; } = string.Empty;    
        public string Email { get; set; } = string.Empty;       
        public string Notas { get; set; } = string.Empty;       
        public string Uuid { get; set; } = string.Empty;        
        public bool IsDeleted { get; set; }
        public DateTime FechaModificacion { get; set; } = DateTime.Now;
    }
}