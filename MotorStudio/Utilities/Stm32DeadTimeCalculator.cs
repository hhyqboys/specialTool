using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.Utilities
{
    public static class Stm32DeadTimeCalculator
    {
        /// <summary>
        /// 计算 STM32 TIM BDTR.DTG[7:0]
        /// </summary>
        /// <param name="timerClockHz">Timer clock (Hz)</param>
        /// <param name="prescaler">TIM PSC value</param>
        /// <param name="ckd">Internal Clock Division (1, 2, or 4)</param>
        /// <param name="deadTimeUs">Desired dead time (us)</param>
        /// <returns>DTG[7:0]</returns>
        public static byte CalculateDTG(
            double timerClockHz,
            int prescaler,
            int ckd,
            double deadTimeUs,
            out double deadTimePrecise)
        {
            // tDTS (us)
            double tDts = 1.0 / (timerClockHz / (prescaler + 1) / ckd) * 1000000;

            // dead time in seconds
            //double deadTime = deadTimeUs * 1e-6;

            // Region 1: DTG[7:5] = 000
            for (int dtg = 0; dtg <= 0x7F; dtg++)
            {
                double dt = dtg * tDts;
                if (dt >= deadTimeUs)
                {
                    deadTimePrecise = dt;
                    return (byte)dtg;
                }
            }

            // Region 2: DTG[7:5] = 100
            for (int dtg = 0; dtg <= 0x3F; dtg++)
            {
                double dt = (64 + dtg) * 2 * tDts;
                if (dt >= deadTimeUs)
                {
                    deadTimePrecise = dt;
                    return (byte)(0x80 | dtg);
                }
            }

            // Region 3: DTG[7:5] = 110
            for (int dtg = 0; dtg <= 0x1F; dtg++)
            {
                double dt = (32 + dtg) * 8 * tDts;
                if (dt >= deadTimeUs)
                {
                    deadTimePrecise = dt;
                    return (byte)(0xC0 | dtg);
                }
            }

            // Region 4: DTG[7:5] = 111
            for (int dtg = 0; dtg <= 0x1F; dtg++)
            {
                double dt = (32 + dtg) * 16 * tDts;
                if (dt >= deadTimeUs)
                {
                    deadTimePrecise = dt;
                    return (byte)(0xE0 | dtg);
                }
            }

            throw new ArgumentOutOfRangeException("Dead time too large for STM32 DTG encoding.");
        }
    }

}
