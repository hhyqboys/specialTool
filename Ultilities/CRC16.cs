using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.Ultilities
{
    /// <summary>
    /// 
    /// </summary>
    public class CRC16
    {
        /// <summary>
        /// 
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public static ushort Calculate(byte[] data, int startIndex, int endIndex)
        {
            ushort crc = 0xFFFF;
            for (int p = startIndex; p < endIndex; p++)
            {
                crc ^= data[p];
                for (int i = 0; i < 8; ++i)
                {
                    if ((crc & 0x0001) != 0)
                    {
                        crc = (ushort)((crc >> 1) ^ 0xA001);
                    }
                    else
                    {
                        crc = (ushort)(crc >> 1);
                    }
                }
            }
            return crc;
        }
    }
}
