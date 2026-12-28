using System;
using System.Globalization;
using System.Windows.Data;

namespace ResidenciaMantenimiento.Converters // Asegúrate de que el namespace sea correcto
{
    public class TypeToBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || parameter == null) return false;

            // Compara el nombre del tipo del objeto actual con el nombre pasado como parámetro
            return value.GetType().Name == parameter.ToString();
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}