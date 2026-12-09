
// <copyright file=CanfdDatalink company="Sumarte Technology">
// Copyright (c) 2024 All Rights Reserved
// </copyright>
// <author>edcer@sumarte.com</author>
// <date>2024/9/3 16:53:07</date>
// <summary></summary>

using Serilog;
using System.Threading.Channels;

namespace Sumarte.Protocols
{
    /// <summary>
    /// The class is used to describe the CANFD datalink. The class is only used to mark the datalink
    /// is a CANFD datalink.
    /// </summary>
    public abstract class CanfdDatalink : CanDatalink
    {
        /// <summary>
        /// 
        /// </summary>
        /// <param name="dlc"></param>
        /// <returns></returns>
        public static int GetLengthFromDLC(int dlc)
        {
            if (dlc <= 8)
            {
                return 8;
            }
            else if (dlc <= 12)
            {
                return 12;
            }
            else if (dlc <= 16)
            {
                return 16;
            }
            else if (dlc <= 20)
            {
                return 20;
            }
            else if (dlc <= 24)
            {
                return 24;
            }
            else if (dlc <= 32)
            {
                return 32;
            }
            else if (dlc <= 48)
            {
                return 48;
            }
            else if (dlc <= 64)
            {
                return 64;
            }
            return 64;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="dlc"></param>
        /// <returns></returns>
        public static byte GetDLCFromLength(byte dlc)
        {
            switch (dlc)
            {
                //case 64: return 15;
                //case 48: return 14;
                //case 32: return 13;
                //case 24: return 12;
                //case 20: return 11;
                //case 16: return 10;
                //case 12: return 9;
                default: return dlc;
            }

        }

        /// <summary>
        /// The name of the high speed baudrate parameter.
        /// </summary>
        public const string HIGH_SPEED_BAUDRATE = "CANFD_HIGH_SPEED_BAUDRATE";

        /// <summary>
        /// The default value of the baudrate.
        /// </summary>
        public const int HIGH_SPEED_BAUDRATE_DEFAULT = 1000000;

        /// <summary>
        /// The default constructor 
        /// </summary>
        public CanfdDatalink():base() => SetParameter<uint>(HIGH_SPEED_BAUDRATE, 1000000, true);
    }
}
