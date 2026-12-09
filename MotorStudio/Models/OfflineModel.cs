using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.Models
{
    public class OfflineModel
    {
        public bool IsTurnCalibration { get; set; } = false;
        public bool IsHallSelfLearning { get; set; } = false;
        public bool IsMotorAlignment { get; set; } = false;
    }
}
