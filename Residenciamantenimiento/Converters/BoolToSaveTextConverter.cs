using System;
using System.Globalization;
using System.Windows.Data;

namespace ResidenciaMantenimiento.Converters
{
    public class BoolToSaveTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool modoEdicion && modoEdicion)
                return "Actualizar";
            return "Guardar";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}