using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows;
using System.Windows.Input;

namespace Sumarte.MotorStudio.ViewModels
{
    /// <summary>
    /// 
    /// </summary>
    public class MotorViewModel : ViewModel<MotorModel>
    {
       
        public MotorModel _model { get; set; } = new MotorModel();

        public List<int> PolePairOptions { get; set; } = new List<int> { 1, 2, 4, 6, 7 };

        public int PolePairNum
        {
            get => _model.POLE_PAIR_NUM;
            set
            {
                if (null != Model)
                {
                    _model.POLE_PAIR_NUM = value;
                    Model.POLE_PAIR_NUM = value;
                    OnPropertyChanged(nameof(PolePairNum));
                }
            }
        }
        /// <summary>
        /// Stator resistance, Ohm.
        /// </summary>
        public double RS
        {
            get => Math.Round(_model.RS, 1);
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 1);
                    _model.RS = value;
                    Model.RS = value;
                    OnPropertyChanged(nameof(RS));
                }
            }
        }

        /// <summary>
        /// Stator inductance, Henry. For I-PMSM (internal) it is equal to Lq.
        /// </summary>
        public double LS
        {
            get => _model.LS;
            set
            {
                if (null != Model)
                {
                    _model.LS = Math.Round(value, 6);
                    Model.LS = _model.LS;
                    OnPropertyChanged(nameof(LS));
                }
            }
        }

        /// <summary>
        /// Maximum rated speed, RPM.
        /// </summary>
        public int MOTOR_MAX_SPEED_RPM
        {
            get => _model.MOTOR_MAX_SPEED_RPM;
            set
            {
                if (null != Model)
                {
                    _model.MOTOR_MAX_SPEED_RPM = value;
                    Model.MOTOR_MAX_SPEED_RPM = value;
                    OnPropertyChanged(nameof(MOTOR_MAX_SPEED_RPM));
                }
            }
        }

        /// <summary>
        /// Voltages RMS ph-ph/kRPM. It is used to calculate the back electrical force with formula E = Kv * n.
        /// </summary>
        public double MOTOR_VOLTAGE_CONST
        {
            get => _model.MOTOR_VOLTAGE_CONST;
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 1);
                    _model.MOTOR_VOLTAGE_CONST = value;
                    Model.MOTOR_VOLTAGE_CONST = value;
                    OnPropertyChanged(nameof(MOTOR_VOLTAGE_CONST));
                }
            }
        }

        /// <summary>
        /// Nominal current, Ampere. When using Id = 0, NOMINAL_CURRENT is utilized to saturate the output
        /// of the PID for speed regulation (i.e. reference torque).
        /// Transformation of real currents (A) into int16_t format must be done accordingly with
        /// formula: Phase current (int16_t 0-to-peak) = (Phase current (A 0-to-peak) * 32767 * Rshunt *
        /// Amplifying network gain)/(MCU supply voltage/2).
        /// </summary>
        public double NOMINAL_CURRENT_A
        {
            get => _model.NOMINAL_CURRENT_A;
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 1);
                    _model.NOMINAL_CURRENT_A = value;
                    Model.NOMINAL_CURRENT_A = value;
                    OnPropertyChanged(nameof(NOMINAL_CURRENT_A));
                }
            }
        }

        /// <summary>
        /// Demagnetization current, Ampere.
        /// </summary>
        public double ID_DEMAG_A
        {
            get => _model.ID_DEMAG_A;
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 1);
                    _model.ID_DEMAG_A = value;
                    Model.ID_DEMAG_A = value;
                    OnPropertyChanged(nameof(ID_DEMAG_A));
                }
            }
        }

        /// <summary>
        /// Number of pulses per revolution for the encoder.
        /// </summary>
        public int ENCODER_PPR
        {
            get => _model.ENCODER_PPR;
            set
            {
                if (null != Model)
                {
                    _model.ENCODER_PPR = value;
                    Model.ENCODER_PPR = value;
                    OnPropertyChanged(nameof(ENCODER_PPR));
                }
            }
        }

        /// <summary>
        /// Maximum application speed in specific units (based on MAX_APPLICATION_SPEED_RPM).
        /// </summary>
        public int MAX_APPLICATION_SPEED_UNIT
        {
            get => _model.MAX_APPLICATION_SPEED_UNIT;
            set
            {
                if (null != Model)
                {
                    _model.MAX_APPLICATION_SPEED_UNIT = value;
                    Model.MAX_APPLICATION_SPEED_UNIT = value;
                    OnPropertyChanged(nameof(MAX_APPLICATION_SPEED_UNIT));
                }
            }
        }

        /// <summary>
        /// Minimum application speed in specific units (based on MIN_APPLICATION_SPEED_RPM).
        /// </summary>
        public int MIN_APPLICATION_SPEED_UNIT
        {
            get => _model.MIN_APPLICATION_SPEED_UNIT;
            set
            {
                if (null != Model)
                {
                    _model.MIN_APPLICATION_SPEED_UNIT = value;
                    Model.MIN_APPLICATION_SPEED_UNIT = value;
                    OnPropertyChanged(nameof(MIN_APPLICATION_SPEED_UNIT));
                }
            }
        }

        ///// <summary>
        ///// Encoder pulse count per revolution (4 * ENCODER_PPR - 1).
        ///// </summary>
        //public int PUSLE_NBR
        //{
        //    get => _model.PUSLE_NBR;
        //    set
        //    {
        //        if (_model.PUSLE_NBR != value)
        //        {
        //            _model.PUSLE_NBR = value;
        //            OnPropertyChanged(nameof(PUSLE_NBR));
        //        }
        //    }
        //}

        /// <summary>
        /// Maximum application speed in RPM (4500 RPM).
        /// </summary>
        public int MAX_APPLICATION_SPEED_RPM
        {
            get => _model.MAX_APPLICATION_SPEED_RPM;
            set
            {
                if (null != Model)
                {
                    _model.MAX_APPLICATION_SPEED_RPM = value;
                    Model.MAX_APPLICATION_SPEED_RPM = value;
                    OnPropertyChanged(nameof(MAX_APPLICATION_SPEED_RPM));
                }
            }
        }

        /// <summary>
        /// Minimum application speed in RPM (0 RPM).
        /// </summary>
        public int MIN_APPLICATION_SPEED_RPM
        {
            get => _model.MIN_APPLICATION_SPEED_RPM;
            set
            {
                if (null != Model)
                {
                    _model.MIN_APPLICATION_SPEED_RPM = value;
                    Model.MIN_APPLICATION_SPEED_RPM = value;
                    OnPropertyChanged(nameof(MIN_APPLICATION_SPEED_RPM));
                }
            }
        }

        /// <summary>
        /// Maximum q-axis current in amperes (1.6 A).
        /// </summary>
        public double IQMAX_A
        {
            get => _model.IQMAX_A;
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 1);
                    _model.IQMAX_A = value;
                    Model.IQMAX_A = value;
                    OnPropertyChanged(nameof(IQMAX_A));
                }
            }
        }

        /// <summary>
        /// Default target speed in RPM (500 RPM).
        /// </summary>
        public int DEFAULT_TARGET_SPEED_RPM
        {
            get => _model.DEFAULT_TARGET_SPEED_RPM;
            set
            {
                if (null != Model)
                {
                    _model.DEFAULT_TARGET_SPEED_RPM = value;
                    Model.DEFAULT_TARGET_SPEED_RPM = value;
                    OnPropertyChanged(nameof(DEFAULT_TARGET_SPEED_RPM));
                }
            }
        }

        /// <summary>
        /// Default target speed in specific units (based on DEFAULT_TARGET_SPEED_RPM).
        /// </summary>
        public int DEFAULT_TARGET_SPEED_UNIT
        {
            get => _model.DEFAULT_TARGET_SPEED_UNIT;
            set
            {
                if (null != Model)
                {
                    _model.DEFAULT_TARGET_SPEED_UNIT = value;
                    Model.DEFAULT_TARGET_SPEED_UNIT = value;
                    OnPropertyChanged(nameof(DEFAULT_TARGET_SPEED_UNIT));
                }
            }
        }

        /// <summary>
        /// Default torque component current in amperes (0 A).
        /// </summary>
        public double DEFAULT_TORQUE_COMPONENT_A
        {
            get => _model.DEFAULT_TORQUE_COMPONENT_A;
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 1);
                    _model.DEFAULT_TORQUE_COMPONENT_A = value;
                    Model.DEFAULT_TORQUE_COMPONENT_A = value;
                    OnPropertyChanged(nameof(DEFAULT_TORQUE_COMPONENT_A));
                }
            }
        }

        /// <summary>
        /// Default flux component current in amperes (0 A).
        /// </summary>
        public double DEFAULT_FLUX_COMPONENT_A
        {
            get => _model.DEFAULT_FLUX_COMPONENT_A;
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 1);
                    _model.DEFAULT_FLUX_COMPONENT_A = value;
                    Model.DEFAULT_FLUX_COMPONENT_A = value;
                    OnPropertyChanged(nameof(DEFAULT_FLUX_COMPONENT_A));
                }
            }
        }

        /// <summary>
        /// Alignment angle in degrees (0 degrees).
        /// </summary>
        public int ALIGNMENT_ANGLE_DEG
        {
            get => _model.ALIGNMENT_ANGLE_DEG;
            set
            {
                if (null != Model)
                {
                    _model.ALIGNMENT_ANGLE_DEG = value;
                    Model.ALIGNMENT_ANGLE_DEG = value;
                    OnPropertyChanged(nameof(ALIGNMENT_ANGLE_DEG));
                }
            }
        }

        /// <summary>
        /// Final alignment current in amperes (0.5 A).
        /// </summary>
        public double FINAL_I_ALIGNMENT_A
        {
            get => _model.FINAL_I_ALIGNMENT_A;
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 1);
                    _model.FINAL_I_ALIGNMENT_A = value;
                    Model.FINAL_I_ALIGNMENT_A = value;
                    OnPropertyChanged(nameof(FINAL_I_ALIGNMENT_A));
                }
            }
        }

        /// <summary>
        /// Nominal bus voltage in volts (12 V).
        /// </summary>
        public int NOMINAL_BUS_VOLTAGE_V
        {
            get => _model.NOMINAL_BUS_VOLTAGE_V;
            set
            {
                if (null != Model)
                {
                    _model.NOMINAL_BUS_VOLTAGE_V = value;
                    Model.NOMINAL_BUS_VOLTAGE_V = value;
                    OnPropertyChanged(nameof(NOMINAL_BUS_VOLTAGE_V));
                }
            }
        }

        /// <summary>
        /// Temperature sensor reference voltage at 25°C in volts (1.055 V).
        /// </summary>
        public double V0_V
        {
            get => _model.V0_V;
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 3);
                    _model.V0_V = value;
                    Model.V0_V = value;
                    OnPropertyChanged(nameof(V0_V));
                }
            }
        }

        /// <summary>
        /// Temperature sensor reference temperature in Celsius (25°C).
        /// </summary>
        public int T0_C
        {
            get => _model.T0_C;
            set
            {
                if (null != Model)
                {
                    _model.T0_C = value;
                    Model.T0_C = value;
                    OnPropertyChanged(nameof(T0_C));
                }
            }
        }

        /// <summary>
        /// Temperature sensor voltage-temperature slope in V/°C (0.023 V/°C).
        /// </summary>
        public double dV_dT
        {
            get => _model.dV_dT;
            set
            {
                if (null != Model)
                {
                    value = Math.Round(value, 3);
                    _model.dV_dT = value;
                    Model.dV_dT = value;
                    OnPropertyChanged(nameof(dV_dT));
                }
            }
        }

        /// <summary>
        /// Maximum power stage operating temperature in Celsius (110°C).
        /// </summary>
        public int T_MAX
        {
            get => _model.T_MAX;
            set
            {
                if (null != Model)
                {
                    _model.T_MAX = value; 
                    Model.T_MAX = value;
                    OnPropertyChanged(nameof(T_MAX));
                }
            }
        }
        public MotorViewModel()
        {
            
        }

        protected override void OnModelChanged()
        {
            if (Model == null)
            {
                return;
            }

            PolePairNum = Model.POLE_PAIR_NUM;
            RS = Model.RS;
            LS = Model.LS;
            MOTOR_MAX_SPEED_RPM = Model.MAX_APPLICATION_SPEED_RPM;
            MOTOR_VOLTAGE_CONST = Model.MOTOR_VOLTAGE_CONST;
            NOMINAL_CURRENT_A = Model.NOMINAL_CURRENT_A;
            ID_DEMAG_A = Model.ID_DEMAG_A;
            ENCODER_PPR = Model.ENCODER_PPR;
            MAX_APPLICATION_SPEED_UNIT = Model.MAX_APPLICATION_SPEED_UNIT;
            MIN_APPLICATION_SPEED_UNIT = Model.MIN_APPLICATION_SPEED_UNIT;
            MAX_APPLICATION_SPEED_RPM = Model.MAX_APPLICATION_SPEED_RPM;
            MIN_APPLICATION_SPEED_RPM = Model.MIN_APPLICATION_SPEED_RPM;
            IQMAX_A = Model.IQMAX_A;
            DEFAULT_TARGET_SPEED_RPM = Model.DEFAULT_TARGET_SPEED_RPM;
            DEFAULT_TARGET_SPEED_UNIT = Model.DEFAULT_TARGET_SPEED_UNIT;
            DEFAULT_TORQUE_COMPONENT_A = Model.DEFAULT_TORQUE_COMPONENT_A;
            DEFAULT_FLUX_COMPONENT_A = Model.DEFAULT_FLUX_COMPONENT_A;
            ALIGNMENT_ANGLE_DEG = Model.ALIGNMENT_ANGLE_DEG;
            FINAL_I_ALIGNMENT_A = Model.ALIGNMENT_ANGLE_DEG;
            NOMINAL_BUS_VOLTAGE_V = Model.NOMINAL_BUS_VOLTAGE_V;
            V0_V = Model.V0_V;
            T0_C = Model.T0_C;
            dV_dT = Model.dV_dT;
            T_MAX = Model.T_MAX;
        }
    }
}
