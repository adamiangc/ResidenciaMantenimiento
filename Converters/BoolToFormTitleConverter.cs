using System;
using System.Globalization;
using System.Windows.Data;

namespace ResidenciaMantenimiento.Converters
{
    public class BoolToFormTitleConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b && b)
                return "✏️ EDITAR REPUESTO";
            return "➕ NUEVO REPUESTO";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}