using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Sumarte.MotorStudio.Converters
{
    public class SelectedItemToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {

            if (value == null || parameter == null)
            {
                return Visibility.Collapsed;
            }

            int selectedItem = -1;
            if (!int.TryParse(value.ToString(), out selectedItem))
            {
                return Visibility.Collapsed;
            }

            int panelName = -1;
            if (!int.TryParse(parameter.ToString(), out panelName))
            {
                return Visibility.Collapsed;
            }

            // 比较 SelectedItem 和 panelName
            return selectedItem == panelName ? Visibility.Visible : Visibility.Collapsed;


        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // 不需要反向转换，因为 Visibility 是只读绑定
            throw new NotSupportedException("ConvertBack is not supported.");
        }
    }
}