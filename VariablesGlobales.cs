namespace ResidenciaMantenimiento
{
    public static class VariablesGlobales
    {
        public static DateTime? FechaInicioFiltro { get; set; } = null;
        public static DateTime? FechaFinFiltro { get; set; } = null;
        public static string InformePorDefecto { get; set; } = "General"; // o string.Empty
        public static string UbicacionNombreSeleccionada { get; set; } = string.Empty;
        public static bool DebeCargarAutomaticamente { get; set; } // Nuevo
        public static int? UbicacionIdSeleccionada { get; set; }
        public static bool SoloFinalizadosInforme { get; set; } = false;

    }
}