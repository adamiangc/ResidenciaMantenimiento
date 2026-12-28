using System;
using System.Globalization;
using System.Windows.Data;

namespace ResidenciaMantenimiento.Converters
{
    public class RecordatorioSeleccionadoConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 2) return false;

            var item = values[0];
            var seleccionado = values[1];

            if (item == null || seleccionado == null) return false;

            // Comparar por Id
            var itemId = item.GetType().GetProperty("Id")?.GetValue(item);
            var selId = seleccionado.GetType().GetProperty("Id")?.GetValue(seleccionado);

            return itemId != null && itemId.Equals(selId);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}