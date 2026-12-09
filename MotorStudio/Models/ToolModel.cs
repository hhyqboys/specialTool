using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.Models
{
    public class ToolModel
    {
        /// <summary>
        /// 电压转换值（格式化字符串，单位：V）
        /// </summary>
        public string? ConversionVoltage { get; set; }

        /// <summary>
        /// 电流转换值（格式化字符串，单位：A）
        /// </summary>
        public string? ConversionCurrent { get; set; }

        /// <summary>
        /// 母线电压转换值（格式化字符串，单位：V）
        /// </summary>
        public string? ConversionBusVoltage { get; set; }

        /// <summary>
        /// 电压值（单位：V）
        /// </summary>
        public double Voltage { get; set; }

        /// <summary>
        /// 电流值（单位：A）
        /// </summary>
        public double Current { get; set; }

        /// <summary>
        /// 母线电压值（单位：V）
        /// </summary>
        public double BusVoltage { get; set; }
    }
}