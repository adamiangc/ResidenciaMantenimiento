using System;

namespace ResidenciaMantenimiento.Models
{
    public class Usuario
    {
        public int Id { get; set; }
        public string Uuid { get; set; } = Guid.NewGuid().ToString();
        public string Username { get; set; } = string.Empty;

        // ⚠️ Aquí se guarda el HASH BCrypt, NUNCA la contraseña en texto plano
        public string Password { get; set; } = string.Empty;

        public string Rol { get; set; } = "Tecnico";
        public bool Activo { get; set; } = true;
        public bool DebeCambiarPassword { get; set; } = false;
        public bool IsDeleted { get; set; } = false;
        public DateTime FechaModificacion { get; set; } = DateTime.Now;
    }
}