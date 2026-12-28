using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ResidenciaMantenimiento.Converters
{
    /// <summary>
    /// Convierte null → Collapsed, no-null → Visible.
    /// Se usa para mostrar bloques solo cuando hay un elemento seleccionado.
    /// </summary>
    public class NullToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value == null ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}