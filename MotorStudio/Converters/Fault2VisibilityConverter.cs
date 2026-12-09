using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows;

namespace Sumarte.MotorStudio.Converters
{
    public class Fault2VisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (targetType != typeof(Visibility)|| parameter is not string paramString)
            {
                return Visibility.Collapsed;
            }
            try
            {
                int Value;
                if(value == null || !Int32.TryParse(value.ToString(), out Value))
                {
                    return Visibility.Collapsed;
                }
               
                int mask = int.Parse(paramString);
                bool hasFault = (Value & mask) != 0;
                // 有故障 → 显示；无故障 → 隐藏（Collapsed会不占布局空间）
                return hasFault ? Visibility.Visible : Visibility.Collapsed;
            }
            catch
            {
                return Visibility.Collapsed;

            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
