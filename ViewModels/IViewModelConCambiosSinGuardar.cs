namespace ResidenciaMantenimiento.ViewModels
{
    /// <summary>
    /// Interfaz que deben implementar los ViewModels que quieran avisar
    /// al usuario si intenta salir de la vista con cambios sin guardar.
    /// </summary>
    public interface IViewModelConCambiosSinGuardar
    {
        /// <summary>
        /// True si hay cambios en la vista que no se han persistido.
        /// </summary>
        bool HayCambiosSinGuardar { get; }

        /// <summary>
        /// Guarda los cambios pendientes (equivalente a pulsar el botón Guardar).
        /// Devuelve true si el guardado fue correcto.
        /// </summary>
        bool GuardarCambiosPendientes();
    }
}