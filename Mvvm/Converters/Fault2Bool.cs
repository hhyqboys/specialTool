using Serilog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace Sumarte.Mvvm.Converters
{
    /// <summary>
    /// 
    /// </summary>
    public class Fault2Bool : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool retval = false;

            try
            {
                int target = System.Convert.ToInt32(value);
                int mask = System.Convert.ToInt32(parameter);

                retval = (target & mask) != 0 ? true : false;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to transform the value or mask to integer");
            }
            
            return retval;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
