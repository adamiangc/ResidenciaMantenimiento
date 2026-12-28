using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace ResidenciaMantenimiento.Converters
{
    public class TipoColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string tipo = value?.ToString() ?? "";

            switch (tipo)
            {
                case "Mantenimiento":
                    return new SolidColorBrush(Color.FromRgb(52, 152, 219)); // Azul
                case "Inventario":
                    return new SolidColorBrush(Color.FromRgb(243, 156, 18)); // Naranja
                case "Ubicacion":
                    return new SolidColorBrush(Color.FromRgb(46, 204, 113)); // Verde
                case "Recordatorio":
                    return new SolidColorBrush(Color.FromRgb(155, 89, 182)); // Morado
                default:
                    return new SolidColorBrush(Color.FromRgb(149, 165, 166)); // Gris
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}