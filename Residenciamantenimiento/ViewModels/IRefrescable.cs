namespace ResidenciaMantenimiento.ViewModels
{
    /// <summary>
    /// ViewModels que pueden recargar su contenido desde la BD sin salir de la vista.
    /// </summary>
    public interface IRefrescable
    {
        void Refrescar();
    }
}