using System.Globalization;
using System.Windows.Data;
namespace Sumarte.MotorStudio.Converters
{
    public class SingleToIntConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Single singleValue)
            {
                return (int)singleValue;  // 强制转换为 int，假设无小数部分
            }
            return value ?? 0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();  // 如需双向绑定，可实现
        }
    }
}