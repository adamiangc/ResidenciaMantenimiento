using ResidenciaMantenimiento.Models;

namespace ResidenciaMantenimiento.Services
{
    public static class SessionService
    {
        public static Usuario? UsuarioActual { get; set; }

        // Usamos Equals con OrdinalIgnoreCase para evitar fallos por mayúsculas/minúsculas
        public static bool IsAdmin => string.Equals(UsuarioActual?.Rol, "Administrador", StringComparison.OrdinalIgnoreCase);
    }
}
