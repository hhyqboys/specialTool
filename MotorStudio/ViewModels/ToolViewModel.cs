using Microsoft.Win32;
using Serilog;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.MotorStudio.Utilities;
using Sumarte.Mvvm.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Xml.Serialization;

namespace Sumarte.MotorStudio.ViewModels
{
    public class ToolViewModel : ViewModel<ToolModel>
    {
        private TorqueModel _torqueModel = new TorqueModel();
        private string _filePath = "Please select a table lookup file!";
        private double _inputIq;
        private double _outTorque;
        private byte _dtg = 0x00;
        private string _deadTimeUs = "1.0";
        private string _timerClock = "170000000";
        private string _prescaler = "0";
        private string _ckd = "1";
        private double _actualDt;

        /// <summary>
        /// 电压值（单位：V）
        /// </summary>
        public double Voltage
        {
            get => Model!.Voltage;
            set
            {
                if (Model!.Voltage != value)
                {
                    Model.Voltage = value;
                    OnPropertyChanged(nameof(Voltage));
                    OnPropertyChanged(nameof(ConversionVoltage)); // 联动更新转换属性通知
                }
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public string Dtg
        {
            get => $"{_dtg}";
        }

        public string DeadTimeUs
        {
            get => _deadTimeUs;
            set
            {
                _deadTimeUs = value;
                OnPropertyChanged(nameof(DeadTimeUs));
            }
        }

        public double ActualDt
        {
            get => Math.Round(_actualDt, 3);
            set
            {
                _actualDt = value;
                OnPropertyChanged(nameof(ActualDt));
            }
        }

        public string Ckd
        {
            get => _ckd;
            set
            {
                _ckd = value;
                OnPropertyChanged(nameof(Ckd));
            }
        }

        public string Prescaler
        {
            get => _prescaler;
            set
            {
                _prescaler = value;
                OnPropertyChanged(nameof(Prescaler));
            }
        }

        public string TimerClock
        {
            get => _timerClock;
            set
            {
                _timerClock = value;
                OnPropertyChanged(nameof(TimerClock));
            }
        }

        public float RSHUNT { get; set; } = 0.0084f;
        public float Aop { get; set; } = 0.662f;

        public float VbusAop { get; set; } = 41.5f;

        public float NominalBusVoltage { get; set; } = 72.0f;

        public float AdcRefVolt { get; set; } = 3.3f;


        public TorqueModel torqueModel
        {
            get => _torqueModel;
            set
            {
                _torqueModel = value;
                OnPropertyChanged(nameof(torqueModel));
            }
        }


        public string FilePath
        {
            get => _filePath;
            set
            {
                _filePath = value;
                OnPropertyChanged(nameof(FilePath));
            }
        }
        /// <summary>
        /// 电流值（单位：A）
        /// </summary>
        public double Current
        {
            get => Model!.Current;
            set
            {
                if (Model!.Current != value)
                {
                    Model.Current = value;
                    OnPropertyChanged(nameof(Current));
                    OnPropertyChanged(nameof(ConversionCurrent)); // 联动更新转换属性通知
                }
            }
        }

        /// <summary>
        /// 母线电压值（单位：V）
        /// </summary>
        public double BusVoltage
        {
            get => Model!.BusVoltage;
            set
            {
                if (Model!.BusVoltage != value)
                {
                    Model.BusVoltage = value;
                    OnPropertyChanged(nameof(BusVoltage));
                    OnPropertyChanged(nameof(ConversionBusVoltage)); // 联动更新转换属性通知
                }
            }
        }

        /// <summary>
        /// 电压转换值（格式化字符串）
        /// </summary>
        public string ConversionVoltage
        {
            get => $"{Voltage * NominalBusVoltage / (1.73205 * 32768):F5} V";

        }

        /// <summary>
        /// 电流转换值（格式化字符串）
        /// </summary>
        public string ConversionCurrent
        {
            get => $"{Current * AdcRefVolt / (65536 * RSHUNT * Aop):F5} A";
        }

        /// <summary>
        /// 母线电压转换值（格式化字符串）
        /// </summary>
        public string ConversionBusVoltage
        {
            get => $"{BusVoltage * AdcRefVolt * VbusAop / 65535:F5} V";
        }


        public double InputIq
        {
            get => _inputIq;
            set
            {
                _inputIq = value;
                OnPropertyChanged(nameof(InputIq));
            }
        }

        public double OutTorque
        {
            get => _outTorque;
            set
            {
                _outTorque = value;
                OnPropertyChanged(nameof(OutTorque));
            }
        }


        public bool FileLoad { get; private set; } = false;


        public ToolViewModel()
        {
            Model = new ToolModel();
        }

        /// <summary>
        /// 
        /// </summary>
        public ICommand OpenFileCommand => new AsyncCommand(async sender =>
        {

            var dlg = new OpenFileDialog
            {
                Title = "请选择打开文件",
                Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*",
                DefaultExt = ".csv",
                AddExtension = true,
                CheckFileExists = true,
                CheckPathExists = true,
                Multiselect = false
            };

            bool? result = dlg.ShowDialog();

            if (result != true)
                return;

            FilePath = dlg.FileName;

            FileLoad = await Task.Run(() =>
            {
                return torqueModel?.Parse(FilePath) ?? false;
            });
            OnPropertyChanged(nameof(ConversionCommand));
            MessageBox.Show(FileLoad ? "Open successfully" : "Open failed");
        });
        /// <summary>
        /// 
        /// </summary>
        public ICommand ConversionCommand => new AsyncCommand(async sender =>
        {
            if (!FileLoad)
            {
                MessageBox.Show("Please open the file first!");
                OutTorque = 0;
                return;
            }
            if (torqueModel.TorqueMaps == null) return;
            var torqueMap = torqueModel.TorqueMaps.Where(x => x.Iq + 0.5 >= InputIq && x.Iq - 0.5 <= InputIq).ToArray();
            if (torqueMap.Length == 0)
            {
                MessageBox.Show("Please enter the correct Iq value!");
                OutTorque = 0;
            }
            else
            {
                var maxTorqueItem = torqueMap.MaxBy(x => x.Torque);
                if (maxTorqueItem != null) OutTorque = maxTorqueItem.Torque;
                else
                {
                    MessageBox.Show("No relevant data founde!");
                    OutTorque = 0;
                }

            }
        }, sender => FileLoad);
        /// <summary>
        /// 
        /// </summary>
        public ICommand CalculateDTG => new AsyncCommand(async sender =>
        {
            double actualDt;
            double.TryParse(TimerClock, out double timerClock);
            double.TryParse(DeadTimeUs, out double deadTimeUs);
            int.TryParse(Prescaler, out int prescaler);
            int.TryParse(Ckd, out int ckd);
            byte dtg = Stm32DeadTimeCalculator.CalculateDTG(
                timerClock,
                prescaler,
                ckd,
                deadTimeUs,
                out actualDt);

            _dtg = dtg;
            OnPropertyChanged(nameof(Dtg));
            ActualDt = actualDt;
        });

        // Payload mass in kilograms
        private double _payloadKg = 60;
        // Tire radius in meters
        private double _tireRadiusM = 0.3113;
        // Gear ratio (motor RPM / wheel RPM)
        private double _gearRatio = 9.39;
        // Motor rotational speed in revolutions per minute (RPM)
        private double _motorRpm = 1208;
        // Road slope as a percentage (e.g., 5 means 5% grade)
        private double _slopePercent = 0;
        // Selected Drag Coefficient
        private string _selectedDragCoefficient = "None";
        // Selected transmission type
        private string _selectedTransmission = "Chain Drive";
        // Selected frontal area category for aerodynamic drag
        private string _selectedFrontalArea = "None";
        // Selected road surface condition
        private string _selectedRoadCondition = "Concrete";

        // Calculated wheel speed in RPM (display string)
        private string _wheelSpeedRpmResult = "—";
        // Calculated vehicle speed in km/h (display string)
        private string _vehicleSpeedKmhResult = "—";
        // Required motor torque in newton-meters (display string)
        private string _motorTorqueNmResult = "—";
        // Wheel torque in newton-meters (display string)
        private string _wheelTorqueNmResult = "—";
        // Required motor power in watts (display string)
        private string _motorPowerWResult = "—";

      

        /// <summary>
        /// Gets the list of available transmission types for UI selection.
        /// </summary>
        public List<string> TransmissionTypes { get; } = new()
        {
            "Chain Drive", "Belt Drive", "Geared Gearbox", "Direct Drive (BLDC)"
        };

        /// <summary>
        /// Gets the list of available wind resistance levels for UI selection.
        /// </summary>
        public List<string> DragCoefficient { get; } = new()
        {
            "Large", "Medium", "Small", "None"
        };

        /// <summary>
        /// Gets the list of available road conditions for UI selection.
        /// </summary>
        public List<string> RoadConditions { get; } = new()
        {
            "Concrete", "Asphalt", "Gravel"
        };

        /// <summary>
        /// Gets the list of available frontal area categories for UI selection.
        /// </summary>
        public List<string> FrontalAreaLevels { get; } = new() { "Large", "Medium", "Small", "None" };

        /// <summary>
        /// Gets or sets the payload mass in kilograms.
        /// </summary>
        public double PayloadKg
        {
            get => _payloadKg;
            set
            {
                _payloadKg = value;
                OnPropertyChanged(nameof(PayloadKg));
            }
        }

        /// <summary>
        /// Gets or sets the tire radius in meters.
        /// </summary>
        public double TireRadiusM
        {
            get => _tireRadiusM;
            set
            {
                _tireRadiusM = value;
                OnPropertyChanged(nameof(TireRadiusM));
            }
        }

        /// <summary>
        /// Gets or sets the gear ratio (motor RPM divided by wheel RPM).
        /// </summary>
        public double GearRatio
        {
            get => _gearRatio;
            set
            {
                _gearRatio = value;
                OnPropertyChanged(nameof(GearRatio));
            }
        }

        /// <summary>
        /// Gets or sets the motor rotational speed in revolutions per minute (RPM).
        /// </summary>
        public double MotorRpm
        {
            get => _motorRpm;
            set
            {
                _motorRpm = value;
                OnPropertyChanged(nameof(MotorRpm));
            }
        }

        /// <summary>
        /// Gets or sets the road slope as a percentage (e.g., 5 for 5% incline).
        /// </summary>
        public double SlopePercent
        {
            get => _slopePercent;
            set
            {
                _slopePercent = value;
                OnPropertyChanged(nameof(SlopePercent));
            }
        }

        /// <summary>
        /// Gets or sets the selected wind resistance level.
        /// Valid values: "Large", "Medium", "Small", "None".
        /// </summary>
        public string SelectedDragCoefficient
        {
            get => _selectedDragCoefficient;
            set
            {
                _selectedDragCoefficient = value;
                OnPropertyChanged(nameof(SelectedDragCoefficient));
            }
        }

        /// <summary>
        /// Gets or sets the selected transmission type.
        /// Valid values: "Chain Drive", "Belt Drive", "Geared Gearbox", "Direct Drive (BLDC)".
        /// </summary>
        public string SelectedTransmission
        {
            get => _selectedTransmission;
            set
            {
                _selectedTransmission = value;
                OnPropertyChanged(nameof(SelectedTransmission));
            }
        }

        /// <summary>
        /// Gets or sets the selected frontal area category used for aerodynamic drag estimation.
        /// Valid values: "Large", "Medium", "Small", "None".
        /// </summary>
        public string SelectedFrontalArea
        {
            get => _selectedFrontalArea;
            set
            {
                _selectedFrontalArea = value;
                OnPropertyChanged(nameof(SelectedFrontalArea));
            }
        }

        /// <summary>
        /// Gets or sets the selected road surface condition.
        /// Valid values: "Concrete", "Asphalt", "Gravel".
        /// </summary>
        public string SelectedRoadCondition
        {
            get => _selectedRoadCondition;
            set
            {
                _selectedRoadCondition = value;
                OnPropertyChanged(nameof(SelectedRoadCondition));
            }
        }

        /// <summary>
        /// Gets or sets the calculated wheel speed formatted as a string (e.g., "123.45 RPM").
        /// </summary>
        public string WheelSpeedRpmResult
        {
            get => _wheelSpeedRpmResult;
            set
            {
                _wheelSpeedRpmResult = value;
                OnPropertyChanged(nameof(WheelSpeedRpmResult));
            }
        }

        /// <summary>
        /// Gets or sets the calculated vehicle speed in kilometers per hour, formatted as a string.
        /// </summary>
        public string VehicleSpeedKmhResult
        {
            get => _vehicleSpeedKmhResult;
            set
            {
                _vehicleSpeedKmhResult = value;
                OnPropertyChanged(nameof(VehicleSpeedKmhResult));
            }
        }

        /// <summary>
        /// Gets or sets the required motor torque in newton-meters, formatted as a string.
        /// </summary>
        public string MotorTorqueNmResult
        {
            get => _motorTorqueNmResult;
            set
            {
                _motorTorqueNmResult = value;
                OnPropertyChanged(nameof(MotorTorqueNmResult));
            }
        }

        /// <summary>
        /// Gets or sets the wheel torque in newton-meters, formatted as a string.
        /// </summary>
        public string WheelTorqueNmResult
        {
            get => _wheelTorqueNmResult;
            set
            {
                _wheelTorqueNmResult = value;
                OnPropertyChanged(nameof(WheelTorqueNmResult));
            }
        }

        /// <summary>
        /// Gets or sets the required motor power in watts, formatted as a string.
        /// </summary>
        public string MotorPowerWResult
        {
            get => _motorPowerWResult;
            set
            {
                _motorPowerWResult = value;
                OnPropertyChanged(nameof(MotorPowerWResult));
            }
        }

        /// <summary>
        /// Executes the motor sizing calculation and updates all result properties.
        /// </summary>
        public ICommand CalculateCommand => new AsyncCommand(async _ =>
        {
            double g = 9.81;
            try
            {
                
                double efficiency = SelectedTransmission switch
                {
                    "Chain Drive" => 0.90,
                    "Belt Drive" => 0.92,
                    "Geared Gearbox" => 0.96,
                    "Direct Drive (BLDC)" => 0.98,
                    _ => 0.90
                };

                double rollingResistance = SelectedRoadCondition switch
                {
                    "Concrete" => 0.010,
                    "Asphalt" => 0.015,
                    "Gravel" => 0.030,
                    _ => 0.015
                };

                double cd = SelectedDragCoefficient switch
                {
                    "Large" => 0.8,
                    "Medium" => 0.7,
                    "Small" => 0.6,
                    "None" => 0.5,
                    _ => 0.5
                };

                double frontalArea = SelectedFrontalArea switch
                {
                    "Large" => 0.8,
                    "Medium" => 0.7,
                    "Small" => 0.6,
                    "None" => 0.5,
                    _ => 0.5
                };

                
                
                double slope = SlopePercent / 100.0;

                // Wheel speed (r/min, revolutions per minute)
                double wheelRpm = MotorRpm / GearRatio;
                // Wheel angular velocity (rad/s, radians per second)
                double wheelRadPerSec = wheelRpm * 2 * Math.PI / 60;
                // Vehicle speed (m/s, meters per second) | Linear speed = Angular velocity × Radius
                double vehicleSpeedMps = wheelRadPerSec * TireRadiusM;
                // Vehicle speed (km/h, kilometers per hour) | m/s to km/h
                double vehicleSpeedKmh = vehicleSpeedMps * 60 * 60 / 1000;

                double sqrtTerm = Math.Sqrt(1 + slope * slope);
                double sinTheta = Math.Round(slope / sqrtTerm, 4);
                double cosTheta = Math.Round(1.0 / sqrtTerm, 4);

                double rollingForce = rollingResistance * PayloadKg * g * cosTheta;  // Rolling resistance (N)
                double gradeForce = PayloadKg * g  * sinTheta;               // Grade resistance (N) | Small-angle approx valid for slope ≤10%
                double windForce = 0.5 * 1.225 * cd * frontalArea * Math.Pow(vehicleSpeedMps, 2); // Aerodynamic wind resistance (N)
                double transmissionFrictionCoeff = 10;
                double drag = windForce * 0.05;
                double totalForce = rollingForce + gradeForce + windForce + transmissionFrictionCoeff + drag; // Total driving resistance (N)
                double motorTorque = totalForce * TireRadiusM / (GearRatio * efficiency); // N·m at motor
                double wheelTorque = motorTorque * GearRatio; // Wheel output torque (N·m)
                double motorPower = motorTorque * MotorRpm / 9550 * 1000; // Engine output power (kW, KiloWatts) 

                //WheelSpeedRpmResult = $"{wheelRpm:F2}";
                VehicleSpeedKmhResult = $"{vehicleSpeedKmh:F2}";
                MotorTorqueNmResult = $"{motorTorque:F2}";
                WheelTorqueNmResult = $"{wheelTorque:F2}";
                MotorPowerWResult = $"{motorPower:F2}";

                await Task.Delay(20);  
               
                Application.Current.Dispatcher.Invoke(() =>
                {
                    MessageBox.Show("Calculation completed successfully");
                });
            }
            catch
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    MessageBox.Show("An error occurred during calculation");
                });
                // On error, show placeholder
                WheelSpeedRpmResult = "—";
                VehicleSpeedKmhResult = "—";
                MotorTorqueNmResult = "—";
                WheelTorqueNmResult = "—";
                MotorPowerWResult = "—";
            }
        });

    }
}