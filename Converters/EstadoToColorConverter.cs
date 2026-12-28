using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using ResidenciaMantenimiento.Models;   // 🆕

namespace ResidenciaMantenimiento.Converters
{
    public class EstadoToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // 🆕 Si nos pasan un Mantenimiento completo, calculamos color
            //    según Estado + Urgente + FechaProgramada
            if (value is Mantenimiento m)
            {
                // Finalizado desde móvil → naranja (pendiente de revisar)
                if (string.Equals(m.Estado, "Finalizado", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(m.FinalizadoDesde, "Movil", StringComparison.OrdinalIgnoreCase))
                {
                    return GetBrush("#F59E0B");
                }

                // Finalizado normal → verde
                if (string.Equals(m.Estado, "Finalizado", StringComparison.OrdinalIgnoreCase))
                    return GetBrush("#10B981");

                // Retrasado (cualquiera, urgente o no) → rojo. Gana siempre.
                if (m.FechaProgramada.HasValue && m.FechaProgramada.Value.Date < DateTime.Today)
                    return GetBrush("#E11D48");

                // Urgente y sin retrasar → naranja intenso
                if (m.Urgente == 1)
                    return GetBrush("#EA580C");

                // Sin fecha → gris
                if (!m.FechaProgramada.HasValue)
                    return GetBrush("#475569");

                // Próximo (≤ 7 días) → ámbar
                var dias = (m.FechaProgramada.Value.Date - DateTime.Today).TotalDays;
                if (dias <= 7)
                    return GetBrush("#F59E0B");

                // Pendiente (más lejos) → gris
                return GetBrush("#475569");
            }

            // ── Compatibilidad: si llega un número o un texto, comportamiento antiguo ──

            if (value is int intDays)
            {
                if (intDays < 0) return GetBrush("#E11D48");
                if (intDays <= 7) return GetBrush("#F59E0B");
                return GetBrush("#475569");
            }

            if (value is double doubleDays)
            {
                if (doubleDays < 0) return GetBrush("#E11D48");
                if (doubleDays <= 7) return GetBrush("#F59E0B");
                return GetBrush("#475569");
            }

            string estado = value?.ToString()?.Trim() ?? "";

            if (int.TryParse(estado, out int parsedDays))
            {
                if (parsedDays < 0) return GetBrush("#E11D48");
                if (parsedDays <= 7) return GetBrush("#F59E0B");
                return GetBrush("#475569");
            }

            return estado.ToLowerInvariant() switch
            {
                "retrasado" or "urgente" => GetBrush("#E11D48"),
                "próximo" or "proximo" or "próximo (7 días)" or "proximo (7 dias)" or "próximo 7 días" or "proximo 7 dias" => GetBrush("#F59E0B"),
                "pendiente" or "programado" => GetBrush("#475569"),
                "finalizado" or "completado" => GetBrush("#10B981"),
                _ => GetBrush("#475569")
            };
        }

        private static SolidColorBrush GetBrush(string hexColor)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hexColor));
            brush.Freeze();
            return brush;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}