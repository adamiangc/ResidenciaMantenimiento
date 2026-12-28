using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace ResidenciaMantenimiento.Converters
{
    public class StockBajoColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int stock)
            {
                // Necesitamos el mínimo, pero por ahora si stock < 5 se pone rojo
                if (stock < 5)
                    return new SolidColorBrush(Color.FromRgb(231, 76, 60)); // Rojo
                return new SolidColorBrush(Color.FromRgb(46, 204, 113)); // Verde
            }
            return new SolidColorBrush(Color.FromRgb(52, 152, 219)); // Azul
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}