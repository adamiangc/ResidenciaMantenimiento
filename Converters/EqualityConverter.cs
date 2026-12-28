using System;
using System.Globalization;
using System.Windows.Data;

namespace ResidenciaMantenimiento.Converters
{
    /// <summary>
    /// Devuelve true si los dos valores son iguales (por referencia o por Id).
    /// Pensado para comparar "item actual" con "item seleccionado" del ViewModel.
    /// </summary>
    public class EqualityConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length < 2) return false;
            var a = values[0];
            var b = values[1];

            if (a == null || b == null) return false;
            if (ReferenceEquals(a, b)) return true;

            // Comparar por propiedad "Id" si existe (Recordatorio tiene Id)
            var aId = a.GetType().GetProperty("Id")?.GetValue(a);
            var bId = b.GetType().GetProperty("Id")?.GetValue(b);
            if (aId != null && bId != null) return aId.Equals(bId);

            return a.Equals(b);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}