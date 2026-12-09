using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.Models
{
    public class MotorModel
    {
        /// <summary>
        /// Number of motor pole pairs.
        /// </summary>
        public int POLE_PAIR_NUM = 14 / 2;

        /// <summary>
        /// Stator resistance, Ohm.
        /// </summary>
        public double RS = 0.1;

        /// <summary>
        /// Stator inductance, Henry. For I-PMSM (internal) it is equal to Lq.
        /// </summary>
        public double LS = 0.000037;

        /// <summary>
        /// Maximum rated speed, RPM.
        /// </summary>
        public int MOTOR_MAX_SPEED_RPM = 4500;

        /// <summary>
        /// Voltages RMS ph-ph/kRPM. It is used to calculate the back electrical force with formula E = Kv * n.
        /// </summary>
        public double MOTOR_VOLTAGE_CONST = 6.1;

        /// <summary>
        /// Nominal current, Ampere. When using Id = 0, NOMINAL_CURRENT is utilized to saturate the output
        /// of the PID for speed regulation (i.e. reference torque).
        /// Transformation of real currents (A) into int16_t format must be done accordingly with
        /// formula: Phase current (int16_t 0-to-peak) = (Phase current (A 0-to-peak) * 32767 * Rshunt *
        /// Amplifying network gain)/(MCU supply voltage/2).
        /// </summary>
        public double NOMINAL_CURRENT_A = 1.6;

        /// <summary>
        /// Demagnetization current, Ampere.
        /// </summary>
        public double ID_DEMAG_A = -1.6;

        /*************************** Motor Sensor Parameters *************************/
        /// <summary>
        /// Number of pulses per revolution for the encoder.
        /// </summary>
        public int ENCODER_PPR = 512;

        ///// <summary>
        ///// Demagnetization current in digital units (based on ID_DEMAG_A and CURRENT_CONV_FACTOR).
        ///// </summary>
        //public int ID_DEMAG { get; set; } = (int)(-1.6 * ((65536.0 * 0.01 * 16.5) / 3.3));

        ///// <summary>
        ///// Maximum q-axis current in digital units (based on IQMAX_A and CURRENT_CONV_FACTOR).
        ///// </summary>
        //public int IQMAX { get; set; } = (int)(1.6 * ((65536.0 * 0.01 * 16.5) / 3.3));

        ///// <summary>
        ///// Default torque component current in digital units (based on DEFAULT_TORQUE_COMPONENT_A).
        ///// </summary>
        //public int DEFAULT_TORQUE_COMPONENT { get; set; } = (int)(0 * ((65536.0 * 0.01 * 16.5) / 3.3));

        ///// <summary>
        ///// Default flux component current in digital units (based on DEFAULT_FLUX_COMPONENT_A).
        ///// </summary>
        //public int DEFAULT_FLUX_COMPONENT { get; set; } = (int)(0 * ((65536.0 * 0.01 * 16.5) / 3.3));

        /// <summary>
        /// Maximum application speed in specific units (based on MAX_APPLICATION_SPEED_RPM).
        /// Assumes SPEED_UNIT and U_RPM are defined elsewhere.
        /// </summary>
        public int MAX_APPLICATION_SPEED_UNIT { get; set; } = 4500; // Placeholder, requires SPEED_UNIT and U_RPM

        /// <summary>
        /// Minimum application speed in specific units (based on MIN_APPLICATION_SPEED_RPM).
        /// Assumes SPEED_UNIT and U_RPM are defined elsewhere.
        /// </summary>
        public int MIN_APPLICATION_SPEED_UNIT { get; set; } = 0; // Placeholder, requires SPEED_UNIT and U_RPM

        ///// <summary>
        ///// Encoder pulse count per revolution (4 * ENCODER_PPR - 1).
        ///// </summary>
        //public int PUSLE_NBR { get; set; } = (4 * 512) - 1;

        ///// <summary>
        ///// Final alignment current in digital units (based on FINAL_I_ALIGNMENT_A).
        ///// </summary>
        //public ushort FINAL_I_ALIGNMENT { get; set; } = (ushort)(0.5 * ((65536.0 * 0.01 * 16.5) / 3.3));

        /// <summary>
        /// Maximum application speed in RPM (4500 RPM).
        /// </summary>
        public int MAX_APPLICATION_SPEED_RPM { get; set; } = 4500;

        /// <summary>
        /// Minimum application speed in RPM (0 RPM).
        /// </summary>
        public int MIN_APPLICATION_SPEED_RPM { get; set; } = 0;

        /// <summary>
        /// Maximum q-axis current in amperes (1.6 A).
        /// </summary>
        public double IQMAX_A { get; set; } = 1.6;

        /// <summary>
        /// Default target speed in RPM (500 RPM).
        /// </summary>
        public int DEFAULT_TARGET_SPEED_RPM { get; set; } = 500;

        /// <summary>
        /// Default target speed in specific units (based on DEFAULT_TARGET_SPEED_RPM).
        /// Assumes SPEED_UNIT and U_RPM are defined elsewhere.
        /// </summary>
        public int DEFAULT_TARGET_SPEED_UNIT { get; set; } = 500; // Placeholder, requires SPEED_UNIT and U_RPM

        /// <summary>
        /// Default torque component current in amperes (0 A).
        /// </summary>
        public double DEFAULT_TORQUE_COMPONENT_A { get; set; } = 0;

        /// <summary>
        /// Default flux component current in amperes (0 A).
        /// </summary>
        public double DEFAULT_FLUX_COMPONENT_A { get; set; } = 0;

        /// <summary>
        /// Alignment angle in degrees (0 degrees).
        /// </summary>
        public int ALIGNMENT_ANGLE_DEG { get; set; } = 0;

        /// <summary>
        /// Final alignment current in amperes (0.5 A).
        /// </summary>
        public double FINAL_I_ALIGNMENT_A { get; set; } = 0.5;


        /// <summary>
        /// Nominal bus voltage in volts (12 V).
        /// </summary>
        public int NOMINAL_BUS_VOLTAGE_V { get; set; } = 12;

        /// <summary>
        /// Temperature sensor reference voltage at 25°C in volts (1.055 V).
        /// </summary>
        public double V0_V { get; set; } = 1.055;

        /// <summary>
        /// Temperature sensor reference temperature in Celsius (25°C).
        /// </summary>
        public int T0_C { get; set; } = 25;

        /// <summary>
        /// Temperature sensor voltage-temperature slope in V/°C (0.023 V/°C).
        /// </summary>
        public double dV_dT { get; set; } = 0.023;

        /// <summary>
        /// Maximum power stage operating temperature in Celsius (110°C).
        /// </summary>
        public int T_MAX { get; set; } = 110;
    }
}
