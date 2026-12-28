using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ResidenciaMantenimiento.Converters
{
    /// <summary>
    /// Converter dual:
    /// - SIN ConverterParameter → "si string no vacío, Visible" (oculta TextBlock vacíos)
    /// - CON ConverterParameter → comparación de igualdad (para usos antiguos)
    /// </summary>
    public class StringToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var s = value as string;

            // ── MODO 1: con ConverterParameter → comparar igualdad ──
            // Ejemplo: Visibility="{Binding Estado, Converter=..., ConverterParameter=Finalizado}"
            if (parameter != null)
                return string.Equals(s, parameter.ToString())
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            // ── MODO 2: sin ConverterParameter → string no vacío = Visible ──
            // Ejemplo: Visibility="{Binding Ubicacion, Converter=...}"
            return string.IsNullOrWhiteSpace(s)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}