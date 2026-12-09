using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.Models
{
    public class BenchData
    {
        public Int16 Speed { get; set; }
        public Int32 ServoPosition { get; set; }
        public float Torque { get; set; }

        public bool Enable { get; set; }
        public BenchData(Int16 speed,Int32 servoPosition, float torque, bool enable)
        {
            Speed = speed;
            Enable = enable;
            Torque = torque;
            ServoPosition = servoPosition;
        }
    }
}
