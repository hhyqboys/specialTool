using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.Models
{
    /// <summary>
    /// The mode for motor controller unit firmware.
    /// </summary>
    public class FirmwareModel
    {
        /// <summary>
        /// The full path name of the image file of the MCU firmware.
        /// </summary>
        public string? ImageFile { get; set; }

        /// <summary>
        /// The start address for binary image file.
        /// </summary>
        public UInt32 StartAddress { get; set; }
    }
}
