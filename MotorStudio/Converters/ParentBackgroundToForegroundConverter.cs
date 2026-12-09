using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Media;

namespace Sumarte.MotorStudio.Converters
{
    public class ParentBackgroundToForegroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is SolidColorBrush brush)
            {
                var color = brush.Color;
                if (color == Colors.Transparent)
                {
                    return new SolidColorBrush(Colors.DarkGray);
                }
                else if (color == Colors.Red)
                {
                    return new SolidColorBrush(Colors.White);
                }
            }
            // 默认返回黑色，如果背景不符合条件
            return new SolidColorBrush(Colors.Black);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // 不需要反向转换，返回 null
            return null;
        }
    }
}
