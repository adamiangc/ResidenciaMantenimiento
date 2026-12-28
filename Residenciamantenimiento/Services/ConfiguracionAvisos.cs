using System;

namespace ResidenciaMantenimiento.Services
{
    /// <summary>
    /// Configuración global de avisos (notas + recordatorios).
    /// Todos los valores se guardan en BD → sobreviven al reinicio.
    /// Se pueden cambiar desde la vista Configuración.
    /// </summary>
    public static class ConfiguracionAvisos
    {
        // ═══════════════════════════════════════════════════════════
        //  MODO PRUEBAS
        // ═══════════════════════════════════════════════════════════
        public static bool ModoPruebas
        {
            get => GetDb().GetConfig("Avisos_ModoPruebas", false);
            set => GetDb().SetConfig("Avisos_ModoPruebas", value);
        }

        // ═══════════════════════════════════════════════════════════
        //  INTERVALO DE COMPROBACIÓN (en segundos)
        // ═══════════════════════════════════════════════════════════
        public static int IntervaloComprobacionSegundos
        {
            get
            {
                var def = ModoPruebas ? 15 : 300; // 15s o 5 min
                return GetDb().GetConfig("Avisos_IntervaloComprobacion", def);
            }
            set => GetDb().SetConfig("Avisos_IntervaloComprobacion", value);
        }

        public static TimeSpan IntervaloComprobacion =>
            TimeSpan.FromSeconds(IntervaloComprobacionSegundos);

        // ═══════════════════════════════════════════════════════════
        //  TIEMPOS DE PAUSA (calculados según el modo)
        // ═══════════════════════════════════════════════════════════
        public static TimeSpan Pausa30m =>
            ModoPruebas ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(30);

        public static TimeSpan Pausa2h =>
            ModoPruebas ? TimeSpan.FromMinutes(2) : TimeSpan.FromHours(2);

        public static int PausaCustomDefaultMinutos =>
            ModoPruebas ? 3 : 60;

        public static DateTime SilencioMananaFecha =>
            ModoPruebas
                ? DateTime.Now.AddMinutes(5)
                : DateTime.Today.AddDays(1).AddHours(7);

        // ═══════════════════════════════════════════════════════════
        //  🔁 REPETIR AVISOS "VISTA" EN MODO PRUEBAS
        // ═══════════════════════════════════════════════════════════
        /// <summary>
        /// En Modo Pruebas: cerrar con "vista" NO marca la nota como notificada,
        /// así vuelve a salir en el siguiente tick (iterar rápido).
        /// En Producción: siempre false (no molestar).
        /// </summary>
        public static bool RepetirVistasEnPruebas => ModoPruebas;

        // ═══════════════════════════════════════════════════════════
        //  HELPER
        // ═══════════════════════════════════════════════════════════
        private static DatabaseService GetDb()
        {
            return App.Database ?? new DatabaseService();
        }
    }
}