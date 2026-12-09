using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.Models
{
    public class BinHeaderInfo
    {
        /// <summary>AES-256 密钥（Base64），加密时随机生成</summary>
        public string Key { get; set; } = "";

        /// <summary>AES 初始向量 IV（Base64），加密时随机生成</summary>
        public string IV { get; set; } = "";

        /// <summary>bin 文件版本号（手动输入）</summary>
        public string BinVersion { get; set; } = "";

        /// <summary>bin 文件日期（手动输入）</summary>
        public string BinDate { get; set; } = "";

        /// <summary>项目名称号（手动输入）</summary>
        public string ProjectName { get; set; } = "";

        /// <summary>bin 文件硬件版本号（手动输入）</summary>
        public string HardwareVersion { get; set; } = "";
    }
}
