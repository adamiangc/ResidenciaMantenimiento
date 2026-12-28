using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace ResidenciaMantenimiento.Converters
{
    public class RecordatorioProximoConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is DateTime fecha)
            {
                var dias = (fecha - DateTime.Today).Days;
                if (dias >= 0 && dias <= 7)
                    return new SolidColorBrush(Color.FromRgb(255, 243, 205));
            }
            return new SolidColorBrush(Colors.White);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}