using MotorStudio.Services;
using OxyPlot.Series;
using Sumarte.Adapters.ViewModels;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;
using System.Xml.Linq;
using static Sumarte.MotorStudio.ViewModels.MotorViewModel;
using static System.Net.Mime.MediaTypeNames;

namespace Sumarte.MotorStudio.ViewModels
{
    /// <summary>
    /// 
    /// </summary>
    public class McuViewModel : ViewModel<McuModel>
    {
        private ICollectionView _configurationsignalsView;
        #region Clock and ADC Configuration

        /// <summary>
        /// System clock frequency in Hz.
        /// </summary>
        public long SysCLKFreq
        {
            get => Model?.SYSCLK_FREQ ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.SYSCLK_FREQ = value;
                }
                OnPropertyChanged(nameof(SysCLKFreq));
            }
        }

        /// <summary>
        /// Timer clock divider coefficient.
        /// </summary>
        public int TimClockDivider
        {
            get => Model?.TIM_CLOCK_DIVIDER ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.TIM_CLOCK_DIVIDER = value;
                }
                OnPropertyChanged(nameof(TimClockDivider));
            }
        }

        /// <summary>
        /// Advanced timer clock frequency in MHz.
        /// </summary>
        public int AdvTimClkMhz
        {
            get => Model?.ADV_TIM_CLK_MHZ ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.ADV_TIM_CLK_MHZ = value;
                }
                OnPropertyChanged(nameof(AdvTimClkMhz));
            }
        }

        /// <summary>
        /// ADC clock frequency in MHz.
        /// </summary>
        public int AdcClkMhz
        {
            get => Model?.ADC_CLK_MHZ ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.ADC_CLK_MHZ = value;
                }
                OnPropertyChanged(nameof(AdcClkMhz));
            }
        }

        /// <summary>
        /// Bus voltage software filter bandwidth factor.
        /// </summary>
        public int VbusSwFilterBwFactor
        {
            get => Model?.VBUS_SW_FILTER_BW_FACTOR ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.VBUS_SW_FILTER_BW_FACTOR = value;
                }
                OnPropertyChanged(nameof(VbusSwFilterBwFactor));
            }
        }

        /// <summary>
        /// ADC trigger conversion latency in cycles.
        /// </summary>
        public double AdcTrigConvLatencyCycles
        {
            get => Model?.ADC_TRIG_CONV_LATENCY_CYCLES ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.ADC_TRIG_CONV_LATENCY_CYCLES = Math.Round(value, 1);
                }
                OnPropertyChanged(nameof(AdcTrigConvLatencyCycles));
            }
        }

        /// <summary>
        /// ADC successive approximation register (SAR) conversion cycles.
        /// </summary>
        public double AdcSarCycles
        {
            get => Model?.ADC_SAR_CYCLES ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.ADC_SAR_CYCLES = Math.Round(value, 1);
                }
                OnPropertyChanged(nameof(AdcSarCycles));
            }
        }

        #endregion

        #region Current Conversion

        /// <summary>
        /// ADC reference voltage in volts.
        /// </summary>
        public double AdcReferenceVoltage
        {
            get => Model?.ADC_REFERENCE_VOLTAGE ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.ADC_REFERENCE_VOLTAGE = Math.Round(value, 1);
                }
                OnPropertyChanged(nameof(AdcReferenceVoltage));
            }
        }

        #endregion

        #region Control Frequencies and Delays

        /// <summary>
        /// System tick frequency in Hz.
        /// </summary>
        public ushort SysTickFrequency
        {
            get => Model?.SYS_TICK_FREQUENCY ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.SYS_TICK_FREQUENCY = value;
                }
                OnPropertyChanged(nameof(SysTickFrequency));
            }
        }

        #endregion

        #region PWM Generation and Current Sensing

        /// <summary>
        /// Minimum high-level time (overwritten at runtime).
        /// </summary>
        public ushort Htmin
        {
            get => Model?.HTMIN ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.HTMIN = value;
                }
                OnPropertyChanged(nameof(Htmin));
            }
        }

        /// <summary>
        /// Temperature sensor software filter bandwidth factor (to be implemented).
        /// </summary>
        public uint TempSwFilterBwFactor
        {
            get => Model?.TEMP_SW_FILTER_BW_FACTOR ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.TEMP_SW_FILTER_BW_FACTOR = value;
                }
                OnPropertyChanged(nameof(TempSwFilterBwFactor));
            }
        }

        /// <summary>
        /// ADC sampling cycle correction for STM32G431RBTx.
        /// </summary>
        public double SamplingCycleCorrection
        {
            get => Model?.SAMPLING_CYCLE_CORRECTION ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.SAMPLING_CYCLE_CORRECTION = Math.Round(value, 1);
                }
                OnPropertyChanged(nameof(SamplingCycleCorrection));
            }
        }

        #endregion

        #region Encoder Timer

        /// <summary>
        /// Encoder input capture filter value.
        /// </summary>
        public int EncIcFilter
        {
            get => Model?.ENC_IC_FILTER ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.ENC_IC_FILTER = value;
                }
                OnPropertyChanged(nameof(EncIcFilter));
            }
        }

        #endregion

        #region Speed Measurement

        /// <summary>
        /// Number of speed measurement errors before fault detection.
        /// </summary>
        public int SsMeasErrorsBeforeFaults
        {
            get => Model?.SS_MEAS_ERRORS_BEFORE_FAULTS ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.SS_MEAS_ERRORS_BEFORE_FAULTS = value;
                }
                OnPropertyChanged(nameof(SsMeasErrorsBeforeFaults));
            }
        }

        /// <summary>
        /// Position control loop execution frequency in Hz.
        /// </summary>
        public ushort PositionLoopFrequencyHz
        {
            get => Model?.POSITION_LOOP_FREQUENCY_HZ ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.POSITION_LOOP_FREQUENCY_HZ = value;
                }
                OnPropertyChanged(nameof(PositionLoopFrequencyHz));
            }
        }

        /// <summary>
        /// Depth of FIFO for averaging mechanical speed.
        /// </summary>
        public int EncAvrgFifoDepth
        {
            get => Model?.ENC_AVRG_FIFO_DEPTH ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.ENC_AVRG_FIFO_DEPTH = value;
                }
                OnPropertyChanged(nameof(EncAvrgFifoDepth));
            }
        }

        #endregion

        #region PWM Generation and Current Reading

        /// <summary>
        /// PWM frequency in Hz.
        /// </summary>
        public int PwmFrequency
        {
            get => Model?.PWM_FREQUENCY ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PWM_FREQUENCY = value;
                }
                OnPropertyChanged(nameof(PwmFrequency));
            }
        }

        /// <summary>
        /// PWM frequency scaling factor.
        /// </summary>
        public int PwmFreqScaling
        {
            get => Model?.PWM_FREQ_SCALING ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PWM_FREQ_SCALING = value;
                }
                OnPropertyChanged(nameof(PwmFreqScaling));
            }
        }

        /// <summary>
        /// Field-oriented control (FOC) execution rate in PWM cycles.
        /// </summary>
        public int RegulationExecutionRate
        {
            get => Model?.REGULATION_EXECUTION_RATE ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.REGULATION_EXECUTION_RATE = value;
                }
                OnPropertyChanged(nameof(RegulationExecutionRate));
            }
        }

        #endregion

        #region Control Loops

        /// <summary>
        /// Default control mode (speed control).
        /// </summary>
        public string DefaultControlMode
        {
            get => Model?.DEFAULT_CONTROL_MODE ?? "";
            set
            {
                if (Model != null)
                {
                    Model.DEFAULT_CONTROL_MODE = value;
                }
                OnPropertyChanged(nameof(DefaultControlMode));
            }
        }

        /// <summary>
        /// Default torque control loop proportional gain.
        /// </summary>
        public Int16 PidTorqueKpDefault
        {
            get => Model?.PID_TORQUE_KP_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_TORQUE_KP_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidTorqueKpDefault));
            }
        }

        /// <summary>
        /// Default torque control loop integral gain.
        /// </summary>
        public Int16 PidTorqueKiDefault
        {
            get => Model?.PID_TORQUE_KI_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_TORQUE_KI_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidTorqueKiDefault));
            }
        }

        /// <summary>
        /// Default torque control loop differential gain.
        /// </summary>
        public Int16 PidTorqueKdDefault
        {
            get => Model?.PID_TORQUE_KD_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_TORQUE_KD_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidTorqueKdDefault));
            }
        }

        /// <summary>
        /// Torque control loop proportional gain divider.
        /// </summary>
        public UInt16 PidTorqueKpDiv
        {
            get => Model?.PID_TORQUE_KP_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_TORQUE_KP_DIV = value;
                    Model.PID_TORQUE_KP_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidTorqueKpDiv));
            }
        }

        /// <summary>
        /// Torque control loop integral gain divider.
        /// </summary>
        public UInt16 PidTorqueKiDiv
        {
            get => Model?.PID_TORQUE_KI_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_TORQUE_KI_DIV = value;
                    Model.PID_TORQUE_KI_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidTorqueKiDiv));
            }
        }

        /// <summary>
        /// Torque control loop differential gain divider.
        /// </summary>
        public UInt16 PidTorqueKdDiv
        {
            get => Model?.PID_TORQUE_KD_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_TORQUE_KD_DIV = value;
                    Model.PID_TORQUE_KD_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidTorqueKdDiv));
            }
        }

        /// <summary>
        /// Enable differential term for Torque control loops.
        /// </summary>
        public int PidTorqueDiffTermEnabling
        {
            get => Model?.PID_TORQUE_DIFF_TERM_ENABLING ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_TORQUE_DIFF_TERM_ENABLING = value;
                }
                OnPropertyChanged(nameof(PidTorqueDiffTermEnabling));
            }
        }

        /// <summary>
        /// Default flux control loop proportional gain.
        /// </summary>
        public Int16 PidFluxKpDefault
        {
            get => Model?.PID_FLUX_KP_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FLUX_KP_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidFluxKpDefault));
            }
        }

        /// <summary>
        /// Default flux control loop integral gain.
        /// </summary>
        public Int16 PidFluxKiDefault
        {
            get => Model?.PID_FLUX_KI_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FLUX_KI_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidFluxKiDefault));
            }
        }

        /// <summary>
        /// Default flux control loop differential gain.
        /// </summary>
        public Int16 PidFluxKdDefault
        {
            get => Model?.PID_FLUX_KD_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FLUX_KD_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidFluxKdDefault));
            }
        }

        /// <summary>
        /// Flux control loop proportional gain divider.
        /// </summary>
        public UInt16 PidFluxKpDiv
        {
            get => Model?.PID_FLUX_KP_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FLUX_KP_DIV = value;
                    Model.PID_FLUX_KP_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidFluxKpDiv));
            }
        }

        /// <summary>
        /// Flux control loop integral gain divider.
        /// </summary>
        public UInt16 PidFluxKiDiv
        {
            get => Model?.PID_FLUX_KI_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FLUX_KI_DIV = value;
                    Model.PID_FLUX_KI_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidFluxKiDiv));
            }
        }

        /// <summary>
        /// Flux control loop differential gain divider.
        /// </summary>
        public UInt16 PidFluxKdDiv
        {
            get => Model?.PID_FLUX_KD_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FLUX_KD_DIV = value;
                    Model.PID_FLUX_KD_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidFluxKdDiv));
            }
        }

        /// <summary>
        /// Enable differential term for flux control loops.
        /// </summary>
        public int PidFluxDiffTermEnabling
        {
            get => Model?.PID_FLUX_DIFF_TERM_ENABLING ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FLUX_DIFF_TERM_ENABLING = value;
                }
                OnPropertyChanged(nameof(PidFluxDiffTermEnabling));
            }
        }

        /// <summary>
        /// Default Speed control loop proportional gain.
        /// </summary>
        public Int16 PidSpeedKpDefault
        {
            get => Model?.PID_SPEED_KP_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_SPEED_KP_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidSpeedKpDefault));
            }
        }

        /// <summary>
        /// Default Speed control loop integral gain.
        /// </summary>
        public Int16 PidSpeedKiDefault
        {
            get => Model?.PID_SPEED_KI_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_SPEED_KI_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidSpeedKiDefault));
            }
        }

        /// <summary>
        /// Default Speed control loop differential gain.
        /// </summary>
        public Int16 PidSpeedKdDefault
        {
            get => Model?.PID_SPEED_KD_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_SPEED_KD_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidSpeedKdDefault));
            }
        }

        /// <summary>
        /// Speed control loop proportional gain divider.
        /// </summary>
        public UInt16 PidSpeedKpDiv
        {
            get => Model?.PID_SPEED_KP_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_SPEED_KP_DIV = value;
                    Model.PID_SPEED_KP_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidSpeedKpDiv));
            }
        }

        /// <summary>
        /// Speed control loop integral gain divider.
        /// </summary>
        public UInt16 PidSpeedKiDiv
        {
            get => Model?.PID_SPEED_KI_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_SPEED_KI_DIV = value;
                    Model.PID_SPEED_KI_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidSpeedKiDiv));
            }
        }

        /// <summary>
        /// Speed control loop differential gain divider.
        /// </summary>
        public UInt16 PidSpeedKdDiv
        {
            get => Model?.PID_SPEED_KD_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_SPEED_KD_DIV = value;
                    Model.PID_SPEED_KD_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidSpeedKdDiv));
            }
        }

        /// <summary>
        /// Enable differential term for speed control loop.
        /// </summary>
        public int PidSpeedDiffTermEnabling
        {
            get => Model?.PID_SPEED_DIFF_TERM_ENABLING ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_SPEED_DIFF_TERM_ENABLING = value;
                }
                OnPropertyChanged(nameof(PidSpeedDiffTermEnabling));
            }
        }

        /// <summary>
        /// Default position control loop proportional gain.
        /// </summary>
        public Int16 PidPosKpDefault
        {
            get => Model?.PID_POS_KP_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_POS_KP_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidPosKpDefault));
            }
        }

        /// <summary>
        /// Default position control loop integral gain.
        /// </summary>
        public Int16 PidPosKiDefault
        {
            get => Model?.PID_POS_KI_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_POS_KI_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidPosKiDefault));
            }
        }

        /// <summary>
        /// Default position control loop differential gain.
        /// </summary>
        public Int16 PidPosKdDefault
        {
            get => Model?.PID_POS_KD_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_POS_KD_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidPosKdDefault));
            }
        }

        /// <summary>
        /// Position control loop proportional gain divider.
        /// </summary>
        public UInt16 PidPosKpDiv
        {
            get => Model?.PID_POS_KP_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_POS_KP_DIV = value;
                    Model.PID_POS_KP_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidPosKpDiv));
            }
        }

        /// <summary>
        /// Position control loop integral gain divider.
        /// </summary>
        public UInt16 PidPosKiDiv
        {
            get => Model?.PID_POS_KI_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_POS_KI_DIV = value;
                    Model.PID_POS_KI_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidPosKiDiv));
            }
        }

        /// <summary>
        /// Position control loop differential gain divider.
        /// </summary>
        public UInt16 PidPosKdDiv
        {
            get => Model?.PID_POS_KD_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_POS_KD_DIV = value;
                    Model.PID_POS_KD_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidPosKdDiv));
            }
        }

        /// <summary>
        /// Position control loop angle step in degrees.
        /// </summary>
        public double PidPosAngleStep
        {
            get => Model?.PID_POS_ANGLE_STEP ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_POS_ANGLE_STEP = Math.Round(value, 1);
                }
                OnPropertyChanged(nameof(PidPosAngleStep));
            }
        }

        /// <summary>
        /// Position control loop movement duration in milliseconds.
        /// </summary>
        public double PidPosMovDuration
        {
            get => Model?.PID_POS_MOV_DURATION ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_POS_MOV_DURATION = Math.Round(value, 1);
                }
                OnPropertyChanged(nameof(PidPosMovDuration));
            }
        }


        /// <summary>
        /// Default position control loop proportional gain.
        /// </summary>
        public Int16 PidFwcKpDefault
        {
            get => Model?.PID_FWC_KP_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FWC_KP_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidFwcKpDefault));
            }
        }

        /// <summary>
        /// Default position control loop integral gain.
        /// </summary>
        public Int16 PidFwcKiDefault
        {
            get => Model?.PID_FWC_KI_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FWC_KI_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidFwcKiDefault));
            }
        }

        /// <summary>
        /// Default position control loop differential gain.
        /// </summary>
        public Int16 PidFwcKdDefault
        {
            get => Model?.PID_FWC_KD_DEFAULT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FWC_KD_DEFAULT = value;
                }
                OnPropertyChanged(nameof(PidFwcKdDefault));
            }
        }

        /// <summary>
        /// Position control loop proportional gain divider.
        /// </summary>
        public UInt16 PidFwcKpDiv
        {
            get => Model?.PID_FWC_KP_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FWC_KP_DIV = value;
                    Model.PID_FWC_KP_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidFwcKpDiv));
            }
        }

        /// <summary>
        /// Position control loop integral gain divider.
        /// </summary>
        public UInt16 PidFwcKiDiv
        {
            get => Model?.PID_FWC_KI_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FWC_KI_DIV = value;
                    Model.PID_FWC_KI_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidFwcKiDiv));
            }
        }

        /// <summary>
        /// Position control loop differential gain divider.
        /// </summary>
        public UInt16 PidFwcKdDiv
        {
            get => Model?.PID_FWC_KD_DIV ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.PID_FWC_KD_DIV = value;
                    Model.PID_FWC_KD_DIV_LOG = PowerOfTwo(value);
                }
                OnPropertyChanged(nameof(PidFwcKdDiv));
            }
        }
      

        #endregion

        #region Protection Parameters

        /// <summary>
        /// Overvoltage protection threshold in volts.
        /// </summary>
        public int OvVoltageThresholdV
        {
            get => Model?.OV_VOLTAGE_THRESHOLD_V ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.OV_VOLTAGE_THRESHOLD_V = value;
                }
                OnPropertyChanged(nameof(OvVoltageThresholdV));
            }
        }

        /// <summary>
        /// Undervoltage protection threshold in volts.
        /// </summary>
        public int UdVoltageThresholdV
        {
            get => Model?.UD_VOLTAGE_THRESHOLD_V ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.UD_VOLTAGE_THRESHOLD_V = value;
                }
                OnPropertyChanged(nameof(UdVoltageThresholdV));
            }
        }

        #endregion

        #region Startup Parameters

        /// <summary>
        /// Encoder alignment duration in milliseconds.
        /// </summary>
        public int AlignmentDuration
        {
            get => Model?.ALIGNMENT_DURATION ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.ALIGNMENT_DURATION = value;
                }
                OnPropertyChanged(nameof(AlignmentDuration));
            }
        }

        /// <summary>
        /// Switch-over duration in milliseconds.
        /// </summary>
        public int TransitionDuration
        {
            get => Model?.TRANSITION_DURATION ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.TRANSITION_DURATION = value;
                }
                OnPropertyChanged(nameof(TransitionDuration));
            }
        }

        #endregion

        #region Power Stage Parameters

        /// <summary>
        /// Hardware dead time in nanoseconds.
        /// </summary>
        public int HwDeadTimeNs
        {
            get => Model?.HW_DEAD_TIME_NS ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.HW_DEAD_TIME_NS = value;
                }
                OnPropertyChanged(nameof(HwDeadTimeNs));
            }
        }

        /// <summary>
        /// Bus voltage partitioning factor.
        /// </summary>
        public double VbusPartitioningFactor
        {
            get => Model?.VBUS_PARTITIONING_FACTOR ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.VBUS_PARTITIONING_FACTOR = Math.Round(value, 2);
                }
                OnPropertyChanged(nameof(VbusPartitioningFactor));
            }
        }

        /// <summary>
        /// Shunt resistor value in ohms.
        /// </summary>
        public double Rshunt
        {
            get => Model?.RSHUNT ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.RSHUNT = Math.Round(value, 2);
                }
                OnPropertyChanged(nameof(Rshunt));
            }
        }

        /// <summary>
        /// Current sensing amplification gain.
        /// </summary>
        public double AmplificationGain
        {
            get => Model?.AMPLIFICATION_GAIN ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.AMPLIFICATION_GAIN = Math.Round(value, 1);
                }
                OnPropertyChanged(nameof(AmplificationGain));
            }
        }

        /// <summary>
        /// Noise duration in nanoseconds.
        /// </summary>
        public int TnoisNs
        {
            get => Model?.TNOIS_NS ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.TNOIS_NS = value;
                }
                OnPropertyChanged(nameof(TnoisNs));
            }
        }

        /// <summary>
        /// Rise time in nanoseconds.
        /// </summary>
        public int TriseNs
        {
            get => Model?.TRISE_NS ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.TRISE_NS = value;
                }
                OnPropertyChanged(nameof(TriseNs));
            }
        }



        public List<SignalViewModel> _configuration_signals { get; set; } = new List<SignalViewModel>();


        public ICollection<SignalViewModel> ConfigurationSignals => _configuration_signals;


        public ICollectionView ConfigurationSignalsView
        {
            get => _configurationsignalsView;
            set
            {
                _configurationsignalsView = value;
                OnPropertyChanged(nameof(ConfigurationSignalsView));
            }
        }
        #endregion

        /// <summary>
        /// Update the MCU parameters after the model has been changed.
        /// </summary>
        protected override void OnModelChanged()
        {
            if (Model == null)
                return;

            SysCLKFreq = Model.SYSCLK_FREQ;
            TimClockDivider = Model.TIM_CLOCK_DIVIDER;
            AdvTimClkMhz = Model.ADV_TIM_CLK_MHZ;
            AdcClkMhz = Model.ADC_CLK_MHZ;
            VbusSwFilterBwFactor = Model.VBUS_SW_FILTER_BW_FACTOR;
            AdcTrigConvLatencyCycles = Model.ADC_TRIG_CONV_LATENCY_CYCLES;
            AdcSarCycles = Model.ADC_SAR_CYCLES;
            AdcReferenceVoltage = Model.ADC_REFERENCE_VOLTAGE;
            SysTickFrequency = Model.SYS_TICK_FREQUENCY;
            Htmin = Model.HTMIN;
            TempSwFilterBwFactor = Model.TEMP_SW_FILTER_BW_FACTOR;
            SamplingCycleCorrection = Model.SAMPLING_CYCLE_CORRECTION;
            EncIcFilter = Model.ENC_IC_FILTER;
            SsMeasErrorsBeforeFaults = Model.SS_MEAS_ERRORS_BEFORE_FAULTS;
            PositionLoopFrequencyHz = Model.POSITION_LOOP_FREQUENCY_HZ;
            EncAvrgFifoDepth = Model.ENC_AVRG_FIFO_DEPTH;
            PwmFrequency = Model.PWM_FREQUENCY;
            PwmFreqScaling = Model.PWM_FREQ_SCALING;
            RegulationExecutionRate = Model.REGULATION_EXECUTION_RATE;
            DefaultControlMode = Model.DEFAULT_CONTROL_MODE;
            PidTorqueKpDefault = Model.PID_TORQUE_KP_DEFAULT;
            PidTorqueKiDefault = Model.PID_TORQUE_KI_DEFAULT;
            PidTorqueKdDefault = Model.PID_TORQUE_KD_DEFAULT;
            PidTorqueKpDiv = Model.PID_TORQUE_KP_DIV;
            PidTorqueKiDiv = Model.PID_TORQUE_KI_DIV;
            PidTorqueKdDiv = Model.PID_TORQUE_KD_DIV;
            PidTorqueDiffTermEnabling = Model.PID_TORQUE_DIFF_TERM_ENABLING;
            PidFluxKpDefault = Model.PID_FLUX_KP_DEFAULT;
            PidFluxKiDefault = Model.PID_FLUX_KI_DEFAULT;
            PidFluxKdDefault = Model.PID_FLUX_KD_DEFAULT;
            PidFluxKpDiv = Model.PID_FLUX_KP_DIV;
            PidFluxKiDiv = Model.PID_FLUX_KI_DIV;
            PidFluxKdDiv = Model.PID_FLUX_KD_DIV;
            PidFluxDiffTermEnabling = Model.PID_FLUX_DIFF_TERM_ENABLING;
            PidSpeedKpDefault = Model.PID_SPEED_KP_DEFAULT;
            PidSpeedKiDefault = Model.PID_SPEED_KI_DEFAULT;
            PidSpeedKdDefault = Model.PID_SPEED_KD_DEFAULT;
            PidSpeedKpDiv = Model.PID_SPEED_KP_DIV;
            PidSpeedKiDiv = Model.PID_SPEED_KI_DIV;
            PidSpeedKdDiv = Model.PID_SPEED_KD_DIV;
            PidSpeedDiffTermEnabling = Model.PID_SPEED_DIFF_TERM_ENABLING;
            PidPosKpDefault = Model.PID_POS_KP_DEFAULT;
            PidPosKiDefault = Model.PID_POS_KI_DEFAULT;
            PidPosKdDefault = Model.PID_POS_KD_DEFAULT;
            PidPosKpDiv = Model.PID_POS_KP_DIV;
            PidPosKiDiv = Model.PID_POS_KI_DIV;
            PidPosKdDiv = Model.PID_POS_KD_DIV;
            PidPosAngleStep = Model.PID_POS_ANGLE_STEP;
            PidPosMovDuration = Model.PID_POS_MOV_DURATION;


            PidFwcKpDefault = Model.PID_FWC_KP_DEFAULT;
            PidFwcKiDefault = Model.PID_FWC_KI_DEFAULT;
            PidFwcKdDefault = Model.PID_FWC_KD_DEFAULT;
            PidFwcKpDiv = Model.PID_FWC_KP_DIV;
            PidFwcKiDiv = Model.PID_FWC_KI_DIV;
            PidFwcKdDiv = Model.PID_FWC_KD_DIV;

            OvVoltageThresholdV = Model.OV_VOLTAGE_THRESHOLD_V;
            UdVoltageThresholdV = Model.UD_VOLTAGE_THRESHOLD_V;
            AlignmentDuration = Model.ALIGNMENT_DURATION;
            TransitionDuration = Model.TRANSITION_DURATION;
            HwDeadTimeNs = Model.HW_DEAD_TIME_NS;
            VbusPartitioningFactor = Model.VBUS_PARTITIONING_FACTOR;
            Rshunt = Model.RSHUNT;
            AmplificationGain = Model.AMPLIFICATION_GAIN;
            TnoisNs = Model.TNOIS_NS;
            TriseNs = Model.TRISE_NS;

            _configuration_signals.Clear();
            foreach (var signal in Model.Signals)
            {
                var vm = new SignalViewModel(signal);
                vm.Value = signal.Value;
                var aa = vm.Value;
                _configuration_signals.Add(vm);
            }
            ConfigurationSignalsView.Refresh();
        }

        // <summary>
        /// Create the view model for the mcu control ultility.
        /// </summary>
        public McuViewModel()
        {
            ConfigurationSignalsView = CollectionViewSource.GetDefaultView(ConfigurationSignals);
        }

        public static byte PowerOfTwo(UInt16 n)
        {
            byte exponent = 0;

            while (n > 1)
            {
                n >>= 1;
                exponent++;
            }

            return exponent;
        }
    }
}
