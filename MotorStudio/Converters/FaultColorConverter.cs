using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Sumarte.MotorStudio.Converters
{
    public class FaultColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            try
            {
                if (value is double doubleValue)
                {
                    double faultValue = doubleValue;
                    return faultValue == 0 ? new SolidColorBrush(Colors.DarkGreen) : new SolidColorBrush(Colors.Red);
                }
                else if (value is int intValue)
                {
                    double faultValue = intValue;
                    return faultValue == 0 ? new SolidColorBrush(Colors.DarkGreen) : new SolidColorBrush(Colors.Red);
                }
                else if (value is float floatValue)
                {
                    double faultValue = floatValue;
                    return faultValue == 0 ? new SolidColorBrush(Colors.DarkGreen) : new SolidColorBrush(Colors.Red);
                }
            }
            catch (Exception)
            {
                // 在生产环境中，可记录日志；此处默认返回DarkGreen
            }

            // 默认返回DarkGreen（适用于非数字类型）
            return new SolidColorBrush(Colors.DarkGreen);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // 不支持反向转换
            return DependencyProperty.UnsetValue;
        }
    }
}
