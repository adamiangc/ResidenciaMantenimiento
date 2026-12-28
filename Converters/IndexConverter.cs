using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;

namespace ResidenciaMantenimiento.Converters
{
    [ValueConversion(typeof(ObservableCollection<int>), typeof(int))]
    public class IndexConverter : IValueConverter, IMultiValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ObservableCollection<int> collection && parameter is string item)
            {
                var index = collection.IndexOf(collection.FirstOrDefault());
                if (index >= 0 && index < collection.Count)
                    return collection[index];
            }
            return 0;
        }

        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values[0] is ObservableCollection<int> collection && values[1] is Border border)
            {
                var index = collection.IndexOf(collection.FirstOrDefault());
                if (index >= 0 && index < collection.Count)
                    return collection[index];
            }
            return 0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}