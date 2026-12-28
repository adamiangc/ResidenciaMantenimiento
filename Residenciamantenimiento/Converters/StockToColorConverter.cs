using System;
using System.Globalization;
using System.Windows.Data;
using ResidenciaMantenimiento.Models;

namespace ResidenciaMantenimiento.Converters
{
    public class StockToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Repuesto repuesto)
            {
                return repuesto.Stock < repuesto.Minimo ? "#E74C3C" : "#27AE60";
            }
            return "#27AE60";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}