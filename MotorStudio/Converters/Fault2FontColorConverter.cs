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
    public class Fault2FontColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (targetType != typeof(Brush) || parameter is not string paramString)
            {
                return new SolidColorBrush(Colors.Gray); // 默认回退：灰色
            }
            try
            {

                int Value;

                if (value == null || !Int32.TryParse(value.ToString(), out Value))
                {
                    return Visibility.Collapsed;
                }
                int bitMask = int.Parse(paramString);

                // 检查位标志：(faultValue & bitMask) != 0 表示故障位设置
                bool isFaultActive = (Value & bitMask) != 0;
                return isFaultActive
                    ? new SolidColorBrush(Colors.Red)      // 故障：红色
                    : new SolidColorBrush(Colors.Gray);    // 正常：灰色
            }
            catch
            {
                return new SolidColorBrush(Colors.Gray); // 默认回退：灰色
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException(); // 单向绑定，无需反向转换
        }
    }
}
