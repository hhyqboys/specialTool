using ICSharpCode.AvalonEdit.Document;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using MotorStudio.Services;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Series;
using Serilog;
using Sumarte.Adapters.ViewModels;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.MotorStudio.Services;
using Sumarte.MotorStudio.Utilities;
using Sumarte.MotorStudio.Views;
using Sumarte.Mvvm.Commands;
using Sumarte.Protocols;
using Sumarte.Protocols.Diag;
using Sumarte.Protocols.Transforms;
using Sumarte.Ultilities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Xml.Linq;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;
namespace Sumarte.MotorStudio.ViewModels
{
    /// <summary>
    /// The view model for motor control ultility.
    /// </summary>
    public class MonitorViewModel : ViewModel<MonitorModel>
    {
        public const UInt16 DID_MCU_PC = 0xF010;
        public const UInt16 DID_MCU_DIAG_LEVEL = 0xF186;
        public const UInt16 DID_MCU_DIAG_SESSION = 0xF189;
        public const UInt16 DID_MCU_PN = 0xF187;
        public const UInt16 DID_MCU_PD = 0xF18B;
        public const UInt16 DID_MCU_PROG_DATE = 0xF18C;
        public const UInt16 DID_MCU_SERIAL_NUM = 0xF18D;
        public const UInt16 DID_MCU_CD = 0xF18E;
        public const UInt16 DID_MCU_DP = 0xF18F;
        public const UInt16 DID_MCU_CP = 0xF188;
        public const UInt16 DID_MCU_BOOT_FW_VER = 0xF196;

        public const UInt16 DID_MCU_HW_VER = 0xF193;
        public const UInt16 DID_MCU_FW_VER = 0xF195;
        public const UInt16 DID_MCU_STATE = 0x0701;
        public const UInt16 DID_MCU_MODE = 0x0702;
        public const UInt16 DID_MCU_FAULT = 0x0703;
        public const UInt16 DID_MCU_CURRENT_FAULT = 0x0722;
        public const UInt16 RID_START_STOP_MOTOR = 0x0201;
        public const UInt16 RID_ACK_FAULT = 0x0202;
        public const UInt16 RID_SPEED_RAMP = 0x0203;
        public const UInt16 RID_TORQUE_RAMP = 0x0204;
        public const UInt16 RID_SET_CURRENT_REF = 0x0205;
        public const UInt16 RID_POS_RAMP = 0x0206;
        public const UInt16 RID_THRO_OPENING_LNG = 0x0212;
        public const UInt16 RID_MISS_ITEM_LEARN = 0x0213;
        public const UInt16 RID_RESET_POERT_UP_FLAG = 0x0214;
        public const UInt16 RID_MOTOR_ALIGN = 0x0215;

        public const UInt16 IOID_ACCER_CTRL = 0xD100;
        public const UInt16 IOID_BRAKE_CTRL = 0xD101;
        public const UInt16 IOID_GEAR_POSITION_CTRL = 0xD102;

        /// <summary>
        /// The default dynamic did.
        /// </summary>
        public const UInt16 DYNAMIC_DID = 0xF2E3;


        // 在类中添加字段和属性
        private TextDocument _scriptDocument = new TextDocument();

        public TextDocument ScriptDocument
        {
            get => _scriptDocument;
            set
            {
                if (_scriptDocument != value)
                {
                    _scriptDocument = value;
                    OnPropertyChanged(nameof(ScriptDocument));
                }
            }
        }

        /// <summary>
        /// 
        /// </summary>
        private long _lastRefreshTime = 0;
        private long _lastRefreshSignalViewime = 0;
        /// <summary>
        /// 
        /// </summary>
        private const long RefreshIntervalMs = 150; // 
        private const long RefreshSignalViewIntervalMs = 300; // 

        //private const int recycling_time = 25_000;
        //private Int64 _last_recycling_time = 0;
        /// <summary>
        /// The cycle of the period read did (ms).
        /// </summary>
        public const int CYCLE = 1;

        /// <summary>
        /// The total points for the plot.
        /// </summary>
        public const int POINTS = 3000;

        /// <summary>
        /// The target speed
        /// </summary>
        private Int16 _targetSpeed = 1500;

        /// <summary>
        /// The target torque
        /// </summary>
        private float _targetTorque = 0.5f;

        /// <summary>
        /// The target position.
        /// </summary>
        private float _targetPosition = 3.1415926f;

        /// <summary>
        /// The target throttle
        /// </summary>

        private byte _targetThrottle = 30;

        /// <summary>
        ///  Controls mode switch (true=control, false=monitor)
        /// </summary>
#if DEBUG
        private bool _isEditable = true;
#else
        private bool _isEditable;
#endif
        /// <summary>
        /// Controls mode switch (true=control, false=monitor)
        /// </summary>
        private bool _isControl;


        /// <summary>
        /// 
        /// </summary>
        private UartViewModel _uartAdapter;
        private ZlgViewModel _zlgAdapter;
        private XaViewModel _xaAdapter;
        private PidViewModel _pidViewModel;
        private BluetoothViewModel _bluetoothAdapter;
        private ScriptExecutionViewModel _scriptExecutionViewModel;

        //private MotorStudioViewModel _motorStudio;


        /// <summary>
        /// The  DynService service.
        /// </summary>
        private DynService DynService { get; set; }
        private ModbusService ModbusService { get; set; }
        public bool ModbusServiceRuning => ModbusService.IsRunning;
        /// <summary>
        /// 
        /// </summary>
        private TorqueViewModel? TorqueViewModel { get; set; }
        private ReadSnapshotViewModel? ReadSnapshotViewModel { get; set; }
        /// <summary>
        /// The running state of the monitor.
        /// </summary>
        public bool Running { get; set; } = false;


        public bool _isPause = false;
        /// <summary>
        /// The plot model which used to render all current parameters.
        /// </summary>
        public PlotModel CurrentPlotModel { get; set; } = CreatePlotModel("Current", "A", -10, 10);

        /// <summary>
        /// The plot model which used to render all voltage parameters.
        /// </summary>
        public PlotModel VoltagePlotModel { get; set; } = CreatePlotModel("Voltage", "V", -40, 40);

        /// <summary>
        /// The plot model which used to render all angle parameters.
        /// </summary>
        public PlotModel AnglePlotModel { get; set; } = CreatePlotModel("Angle", "Degree", -180, 180);

        /// <summary>
        /// The plot model which used to render all angle parameters.
        /// </summary>
        public PlotModel SpeedPlotModel { get; set; } = CreatePlotModel("Speed", "RPM", -4000, 4000);


        /// <summary>
        /// The plot model which used to render all angle parameters.
        /// </summary>
        public PlotModel FluxWeakPlotModel { get; set; } = CreatePlotModel("Flux Weak", "%", -100, 1100);

        ///// <summary>
        ///// The plot model which used to render all power parameters.
        ///// </summary>
        //public PlotModel PowerPlotModel { get; set; } = CreatePlotModel("Power", "KW", 0, 3);

        /// <summary>
        /// 
        /// </summary>
        private readonly McuSecurityService _securityService;

        /// <summary>
        /// All Available colors
        /// </summary>
        private List<OxyColor> _colors = new List<OxyColor>
        {
            OxyColors.Red,
            OxyColors.Blue,
            OxyColors.Black,
            OxyColors.Brown,
            OxyColors.ForestGreen,
            OxyColors.Magenta,
            OxyColors.MediumPurple,
            OxyColors.PapayaWhip,
            OxyColors.Purple,
        };

        private int AccumulatedLength = 0;

        /// <summary>
        /// The all available signal view models.
        /// </summary>
        private List<SignalViewModel> _svms = new List<SignalViewModel>();
        private List<SignalViewModel> _svmconcises = new List<SignalViewModel>();

        /// <summary>
        /// The applicaton layer protocol.
        /// </summary>
        private UdsService _uds;

        /// <summary>
        /// The object is used to control the .....
        /// </summary>
        private CancellationTokenSource? _cts;

        /// <summary>
        /// The task is used to receive the peridic message
        /// </summary>
        private Task<int>? _rxTask;

        ///// <summary>
        ///// The dynamic did defined or not. 
        ///// </summary>
        //private bool dynamicDefined = false;

        ///// <summary>
        ///// The period did reading is defined or not.
        ///// </summary>
        //private bool periodDefined = false;

        /// <summary>
        /// 
        /// </summary>
        private List<SourceDataId> _sources = new List<SourceDataId>();

        /// <summary>
        /// 
        /// </summary>
        private DynamicDataIdentifier dynamicDid = new DynamicDataIdentifier();

        /// <summary>
        /// The all available signal view models.
        /// </summary>
        public ICollection<SignalViewModel> Signals => _svms;
        public ICollection<SignalViewModel> ConciseSignal => _svmconcises;

        public ICollectionView SignalsView
        {
            get => _signalsView;
            set
            {
                _signalsView = value;
                OnPropertyChanged(nameof(SignalsView));
            }
        }

        public ICollectionView SignalsConciseView
        {
            get => _signalsConciseView;
            set
            {
                _signalsConciseView = value;
                OnPropertyChanged(nameof(SignalsConciseView));
            }
        }

        /// <summary>
        /// Get the signal view model which id is specified by the input parameter.
        /// </summary>
        /// <param name="id">The identifier of the signal view model</param>
        /// <returns>The signal view model</returns>
        public SignalViewModel? this[int id]
        {
            get
            {
                foreach (var signal in Signals)
                {
                    if (signal.Id == id)
                    {
                        return signal;
                    }
                }

                return null;
            }
        }

        /// <summary>
        /// Return the MCU state signal.
        /// </summary>
        public SignalViewModel? McuState => this[DID_MCU_STATE];

        /// <summary>
        /// Return the MCU current fault signal.
        /// </summary>
        /// 

        public  SignalViewModel? Fault { get; set; }
        public  SignalViewModel? CurrentFault { get; set; }

        /// <summary>
        /// Return the current controlling mode.
        /// </summary>
        public SignalViewModel? CtrlMode => this[DID_MCU_MODE];


        public int CtrlModeSelectedIndex
        {
            get => _ctrlModeSelectedIndex;
            set
            {
                _ctrlModeSelectedIndex = value;
                OnPropertyChanged(nameof(CtrlModeSelectedIndex));
            }
        }
        /// <summary>
        /// The speed reference for speed closed loop control
        /// </summary>
        //public SignalViewModel? SpeedReference => this[MonitorModel.DID_MOTOR_SPEED_REF];

        /// <summary>
        /// The current speed.
        /// </summary>
        //public SignalViewModel? MechanicalSpeed => this[MonitorModel.DID_MOTOR_SPEED];

        /// <summary>
        /// The target speed for speed ramp in rpm.
        /// </summary>
        public Int16 TargetSpeed
        {
            get => _targetSpeed;
            set
            {
                _targetSpeed = value;
                OnPropertyChanged(nameof(TargetSpeed));
            }
        }


        /// <summary>
        /// The targe torque.
        /// </summary>
        public float TargetTorque
        {
            get => _targetTorque;
            set
            {
                _targetTorque = value;
                OnPropertyChanged(nameof(TargetTorque));
            }
        }



        /// <summary>
        /// 
        /// </summary>
        public float TargetPosition
        {
            get => _targetPosition;
            set
            {
                _targetPosition = value;
                OnPropertyChanged(nameof(TargetPosition));
            }
        }


        /// <summary>
        /// Gets/sets mode (true=control, false=monitor). Notifies UI on change.
        /// </summary>
        public bool IsControl
        {
            get => _isControl;
            set
            {
                _isControl = value;
                _pidViewModel.IsControl = value;
                OnPropertyChanged(nameof(IsControl));
            }
        }


        /// <summary>
        /// Gets/sets mode (true=control, false=monitor). Notifies UI on change.
        /// </summary>
        public bool IsEditable
        {
            get => _isEditable;
            set
            {
                _isEditable = value;
                OnPropertyChanged(nameof(IsEditable));
            }
        }

        /// <summary>
        /// The throttle opening value for setting.
        /// </summary>
        public byte TargetThrottle
        {
            get => _targetThrottle;
            set
            {
                if (value >= 0 && value <= 100)
                {
                    _targetThrottle = value;
                    OnPropertyChanged(nameof(TargetThrottle));
                }
                else
                {
                    MessageBox.Show("The throttle value should be between 0 and 100.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }

            }
        }

        public bool IsStartMonitor
        {
            get => _isStartMonitor;
            set
            {
                _isStartMonitor = value;
                OnPropertyChanged(nameof(IsStartMonitor));
                // 更新过滤器并刷新视图
                if (SignalsView != null)
                {
                    SignalsView.Refresh();
                    SignalsConciseView.Refresh();
                }
            }
        }
        /// <summary>
        /// Collection of gear display names for ComboBox binding
        /// </summary>
        public ObservableCollection<string> Gears { get; } = new ObservableCollection<string>
        {
            "E", "S", "S+", "R", "P"
        };

        /// <summary>
        /// Mapping between display names and transmission values
        /// </summary>
        private readonly Dictionary<string, byte> _gearMap = new Dictionary<string, byte>
        {
            { "E", 0x01 },
            { "S", 0x02 },
            { "S+", 0x03 },
            { "R", 0x04 },
            { "P", 0x05 }
        };

        /// <summary>
        /// Currently selected gear from the UI
        /// </summary>
        private string? _selectedGear;
        public string? SelectedGear
        {
            get => _selectedGear;
            set
            {
                if (_selectedGear != value)
                {
                    _selectedGear = value;
                    OnPropertyChanged(nameof(SelectedGear));
                    OnPropertyChanged(nameof(SelectedGearValue)); // Notify dependent property
                }
            }
        }

        /// <summary>
        /// Formatted string of the selected gear's transmission value
        /// For display purposes in the UI
        /// </summary>
        public string SelectedGearValue
        {
            get
            {
                byte? value = GetTransmitValue();
                return value.HasValue ? $"0x{value.Value:X2}" : "Not selected";
            }
        }

        /// <summary>
        /// Converts selected gear display name to transmission value
        /// </summary>
        /// <returns>Byte value for transmission or null if invalid</returns>
        public byte? GetTransmitValue()
        {
            if (string.IsNullOrEmpty(SelectedGear))
                return null;

            _gearMap.TryGetValue(SelectedGear, out byte value);
            return value;
        }

        /// <summary>
        /// Updates selected gear based on received value
        /// </summary>
        /// <param name="receivedValue">Value received from external source</param>
        public void SetFromReceivedValue(byte receivedValue)
        {
            var matchingGear = _gearMap.FirstOrDefault(kv => kv.Value == receivedValue).Key;
            if (matchingGear != null)
                SelectedGear = matchingGear;
        }

        /// <summary>
        /// Brake status: true = apply (0x1), false = release (0x0). Default: release.
        /// </summary>
        private bool _isBrakeApplied;
        public bool IsBrakeApplied
        {
            get => _isBrakeApplied;
            set
            {
                _isBrakeApplied = value;
                OnPropertyChanged(nameof(IsBrakeApplied));
            }
        }

        public SignalViewModel MotorTemperature
        {
            get => _motorTemperature;
        }

        public SignalViewModel MotorSpeed
        {
            get => _motorSpeed;
        }

        public SignalViewModel MotorPower
        {
            get => _motorPower;
        }

        public SignalViewModel U_OFFSET
        {
            get => _u_offset;
        }

        public SignalViewModel V_OFFSET
        {
            get => _v_offset;
        }

        public SignalViewModel W_OFFSET
        {
            get => _w_offset;
        }

        public SignalViewModel MCUTemperature
        {
            get => _mcuTemperature;
        }


        public string TestBenchEnable
        {
            get => _testBenchEnable ? "Enable" : "Disable";

        }

        public bool TestBenchEnablebo
        {
            get => _testBenchEnable;

        }

        public string TestBenchLabel
        {
            get => ModbusService.IsRunning ? "Connect" : "DisConnect";

        }


        public Int32 TestBenchSpeedTarget
        {
            get => _testBenchSpeedTarget;
            set
            {
                _testBenchSpeedTarget = value;
                OnPropertyChanged(nameof(TestBenchSpeedTarget));
            }

        }

        public string TestBenchTargetTorque
        {
            get => _testBenchTargetTorque.ToString();
            set
            {
                _testBenchTargetTorque = float.Parse(value);
                OnPropertyChanged(nameof(TestBenchTargetTorque));
            }

        }

        public Int16 TestBenchSpeed
        {
            get => _testBenchSpeed;
            set
            {
                _testBenchSpeed = value;
                OnPropertyChanged(nameof(TestBenchSpeed));
            }

        }

        public Int32 ServoPosition
        {
            get => _servoPosition;
            set
            {
                _servoPosition = value;
                OnPropertyChanged(nameof(ServoPosition));
            }

        }
        public float RShunt
        {
            get
            {
                if (Model != null)
                {
                    return Model.RShunt;
                }
                else
                {
                    return 0;
                }
            }
            set
            {
                if (Model != null)
                {
                    Model.RShunt = value;
                    Model.RefreshAffines();
                }
                OnPropertyChanged(nameof(RShunt));
            }

        }

        public string TestBenchTorqueTarget
        {
            get => _testBenchTorqueTarget.ToString();
            set
            {
                float.TryParse(value, out float intercept);

                _testBenchTorqueTarget = intercept;
                OnPropertyChanged(nameof(TestBenchTorqueTarget));
            }

        }
        public float TestBenchTorque
        {
            get => _testBenchTorque;
            set
            {
                _testBenchTorque = value;
                OnPropertyChanged(nameof(TestBenchTorque));
            }

        }

        public string TestBenchIntercept
        {
            get => _testBenchIntercept.ToString();
            set
            {
                float.TryParse(value, out float intercept);
                _testBenchIntercept = intercept;

                OnPropertyChanged(nameof(TestBenchIntercept));
            }

        }

        public string TestBenchSlope
        {
            get => _testBenchSlope.ToString();
            set
            {
                float.TryParse(value, out float intercept);
                _testBenchSlope = intercept;

                OnPropertyChanged(nameof(TestBenchSlope));
            }

        }

        public string TestBenchMotorSettingSorque
        {
            get => _testBenchMotorSettingSorque.ToString();
            set
            {
                float.TryParse(value, out float intercept);
                _testBenchMotorSettingSorque = intercept;

                OnPropertyChanged(nameof(TestBenchMotorSettingSorque));
            }

        }
        public string TestBenchInitialValue
        {
            get => _testBenchInitialValue.ToString();
            set
            {
                float.TryParse(value, out float intercept);
                _testBenchInitialValue = intercept;

                OnPropertyChanged(nameof(TestBenchInitialValue));
            }

        }

        public string TestBenchUpdateTime
        {
            get => _testBenchUpdateTime.ToString();
            set
            {
                Int16.TryParse(value, out Int16 intercept);
                _testBenchUpdateTime = intercept;

                OnPropertyChanged(nameof(TestBenchUpdateTime));
            }

        }

        public string TestBenchTorque1
        {
            get => _testBenchTorque1.ToString();
            set
            {
                float.TryParse(value, out float intercept);
                _testBenchTorque1 = intercept;

                OnPropertyChanged(nameof(TestBenchTorque1));
            }

        }
        public Brush BackgroundColor
        {
            get
            {
                if ((float)(MotorTemperature?.Value ?? 0.0f) < 70 && (float)(MCUTemperature?.Value ?? 0.0f) < 80)
                {
                    return Brushes.DarkGray;
                }
                else
                {
                    return Brushes.Red;
                }
            }
        }

        public System.Windows.Thickness BorderThickness
        {
            get
            {
                if ((float)(MotorTemperature?.Value ?? 0.0f) < 70 && (float)(MCUTemperature?.Value ?? 0.0f) < 80)
                {
                    return new System.Windows.Thickness(1);
                }
                else
                {
                    return new System.Windows.Thickness(3);
                }
            }
        }
        /// <summary>
        /// Convert brake status to transmission byte (0x0/0x1).
        /// </summary>
        public byte GetBrakeValue()
        {
            return IsBrakeApplied ? (byte)0x01 : (byte)0x00;
        }

        // ------------------------------
        // Parking Brake (Foot Brake)
        // ------------------------------
        /// <summary>
        /// Parking brake status: true = put down (0x1), false = put up (0x0). Default: put up.
        /// </summary>
        private bool _isParkingBrakeDown;
        private int _ctrlModeSelectedIndex = 0;
        private SignalViewModel _motorTemperature = new SignalViewModel(new SignalModel());
        private SignalViewModel _mcuTemperature = new SignalViewModel(new SignalModel());
        private SignalViewModel _motorPower = new SignalViewModel(new SignalModel());
        private SignalViewModel _motorSpeed = new SignalViewModel(new SignalModel());
        private SignalViewModel _motorState = new SignalViewModel(new SignalModel());
        private SignalViewModel _iq = new SignalViewModel(new SignalModel());
        private SignalViewModel _id = new SignalViewModel(new SignalModel());
        private bool _isStartMonitor = false;
        private ICollectionView _signalsView = new ListCollectionView(new List<SignalViewModel>());
        private int MaximumSignalLength = 60;
        private SignalViewModel _u_offset = new SignalViewModel(new SignalModel());
        private SignalViewModel _v_offset = new SignalViewModel(new SignalModel());
        private SignalViewModel _w_offset = new SignalViewModel(new SignalModel());
        private ICollectionView _signalsConciseView = new ListCollectionView(new List<SignalViewModel>());
        private bool _isDeviceEditable;

        public float SensorTorque { get; set; }
        public float SensorSpeed { get; set; }
        public bool SensorSpeedPoll { get; set; } = true;
        public bool SensorTorquePoll { get; set; } = true;

        private LineSeries SPeedLineSeries { get; set; } = new LineSeries();
        private LineSeries TorqueLineSeries { get; set; } = new LineSeries();

        public bool IsParkingBrakeDown
        {
            get => _isParkingBrakeDown;
            set
            {
                _isParkingBrakeDown = value;
                OnPropertyChanged(nameof(IsParkingBrakeDown));
            }
        }

        /// <summary>
        /// Convert parking brake status to transmission byte (0x0/0x1).
        /// </summary>
        public byte GetParkingBrakeValue()
        {
            return IsParkingBrakeDown ? (byte)0x01 : (byte)0x00;
        }


        /// <summary>
        /// The duration for speed ramp expressed in ms
        /// </summary>
        public UInt16 Duration { get; set; } = 700;

        /// <summary>
        /// The position ramp duration express in seconds.
        /// </summary>
        public UInt16 PosDuration { get; set; } = 2;


        public string Recordstr
        {
            get
            {
                string res = string.Empty;
                if (App.isStore)
                {
                    res = "Stop log";
                }
                else
                {
                    res = "Start log";
                }

                return res;
            }
        }

        public string ContinueOrPausestr
        {
            get
            {
                string res = string.Empty;
                if (_isPause)
                {
                    res = "Continue";
                }
                else
                {
                    res = "Pause";
                }

                return res;
            }
        }

        /// <summary>
        /// The command is used to connect the current serial port to control motor.
        /// </summary>
        public ICommand StartMonitorAction => new AsyncCommand(async sender =>
        {
            if (!_uds.Running)
            {
                await StartAsync();
            }
        },
        p =>
        {
            return ((_uartAdapter.Running || _xaAdapter.Running || _zlgAdapter.Running) && !_uds.Running);
        });

        /// <summary>
        /// The command is used to continue or pause drawing table data.
        /// </summary>
        public ICommand ContinueOrPause => new SyncCommand(sender =>
        {
            _isPause = !_isPause;
            App.isPause = _isPause;
            OnPropertyChanged(nameof(ContinueOrPausestr));
        },
        p =>
        {
            return ((_uartAdapter.Running || _xaAdapter.Running || _zlgAdapter.Running) && _uds.Running);
        });

        /// <summary>
        /// 
        /// </summary>
        public bool IsDeviceEditable
        {
            get
            {
                return _isDeviceEditable;
            }
            set
            {
                _isDeviceEditable = value;
                OnPropertyChanged(nameof(IsDeviceEditable));
            }
        }
        /// <summary>
        /// This command is used to open the signal configuration interface.
        /// </summary>
        public ICommand SignalConfigCommand => new SyncCommand(sender =>
        {
            // Get the WPF DataContext of the current view
            var currentDataContext = this;
            // Create sub windows through pure code
            var configWindow = new Window
            {
                Title = "signal configuration",
                Height = 500,
                Width = 900,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.CanResize,
                DataContext = currentDataContext,
                Owner = Application.Current.MainWindow,
                Content = new Views.SignalConfigView(),
                ShowInTaskbar = false
            };


            configWindow.Closed += (s, e) =>
            {
                SignalsConciseView.Refresh();
            };

            //Display window modal mode, block parent window interaction
            configWindow.ShowDialog();
        });

        /// <summary>
        /// Clear the maximum and minimum values
        /// </summary>
        public ICommand SignalMaxMinClearCommand => new SyncCommand(sender =>
        {
            foreach (var item in _svms)
            {
                item.ClearMaxMin();
            }
            //刷新信号视图
            SignalsConciseView.Refresh();
        });

        /// <summary>
        /// Connect or disconnect the rack link
        /// </summary>
        public ICommand TestBenchConnectionAction => new AsyncCommand(async sender =>
        {
            var count = 0;
            if (!ModbusService.IsRunning)
            {
                do
                {
                    if (count >= 1) await Task.Delay(1000);
                    ModbusService.Connect();

                } while (!ModbusService.IsRunning && count++ < 3);
                if (ModbusService.IsRunning)
                {
                    ModbusService.StartPeriodicReading();
                }
            }
            else
            {


                do
                {
                    if (count >= 1) await Task.Delay(1000);
                    ModbusService.Disconnect();
                } while (ModbusService.IsRunning && count++ < 3);
                if (!ModbusService.IsRunning)
                {
                    ModbusService.StopPeriodicReading();
                }
            }
            OnPropertyChanged(nameof(TestBenchConnectionAction));
            OnPropertyChanged(nameof(ModbusServiceRuning));
        });

        /// <summary>
        /// C
        /// </summary>
        public ICommand TestBenchEnableAction => new AsyncCommand(async sender =>
        {

            if (!_testBenchEnable)
            {
                ModbusService.SetMotorEnable(true);
                await Task.Delay(200);
                ModbusService.SetMotorServoMode(true);
            }
            else
            {
                ModbusService.SetMotorEnable(false);
            }

            OnPropertyChanged(nameof(TestBenchEnableAction));
        });



        /// <summary>
        /// Connect or disconnect the rack link
        /// </summary>
        public ICommand TestBenchStopAction => new AsyncCommand(async sender =>
        {
            //MotorStopState = !MotorStopState;
            ModbusService.SetMotorStop(true);
            await Task.Delay(300);
            ModbusService.SetMotorStop(false);

            OnPropertyChanged(nameof(TestBenchStopAction));
        });



        /// <summary>
        /// Connect or disconnect the rack link
        /// </summary>
        public ICommand TestBenchResetAction => new AsyncCommand(async sender =>
        {

            ModbusService.SetMotorHome(true);
            await Task.Delay(300);
            ModbusService.SetMotorHome(false);

            OnPropertyChanged(nameof(TestBenchResetAction));
        });

        /// <summary>
        /// Connect or disconnect the rack link
        /// </summary>
        public ICommand TestBenchAckFaultAction => new AsyncCommand(async sender =>
        {

            ModbusService.SetMotorReset(true);
            await Task.Delay(300);
            ModbusService.SetMotorReset(false);
            OnPropertyChanged(nameof(TestBenchAckFaultAction));
        });

        /// <summary>
        /// 
        /// </summary>
        public ICommand UpTestBenchloadCommand => new AsyncCommand(async sender =>
        {
            ModbusService.SetMotorSpeed(_testBenchSpeedTarget);
            await Task.Delay(1000);
            ModbusService.SetTargetTorque(_testBenchTargetTorque);
            await Task.Delay(1000);
            ModbusService.SetSlope(_testBenchSlope);
            await Task.Delay(1000);
            ModbusService.SetIntercept(_testBenchInitialValue);
            await Task.Delay(1000);
            ModbusService.SetUpdateTime(_testBenchUpdateTime);

            OnPropertyChanged(nameof(UpTestBenchloadCommand));
        });

        /// <summary>
        /// 
        /// </summary>
        public ICommand TestBenchloadCommand => new AsyncCommand(async sender =>
        {
            ModbusService.TriggerUpdate(1);

            OnPropertyChanged(nameof(TestBenchloadCommand));
        });

        /// <summary>
        /// 
        /// </summary>
        public ICommand UpTestBenchBackdragloadCommand => new AsyncCommand(async sender =>
        {
            ModbusService.SetMotorSpeed(_testBenchSpeedTarget);
            await Task.Delay(300);
            ModbusService.SetMotorTorque(_testBenchMotorSettingSorque);
            OnPropertyChanged(nameof(UpTestBenchBackdragloadCommand));
        });
        /// <summary>
        /// 
        /// </summary>
        public ICommand TestBenchBackdragloadCommand => new AsyncCommand(async sender =>
        {
            ModbusService.TriggerRisingEdge(true);
            await Task.Delay(200);
            ModbusService.TriggerRisingEdge(false);

            OnPropertyChanged(nameof(TestBenchBackdragloadCommand));
        });


        /// <summary>
        /// Open the window for drawing signal trends
        /// </summary>
        public ICommand DrawSignalTrend => new SyncCommand(sender =>
        {
            // Get the WPF DataContext of the current view
            var currentDataContext = new DrawSignalTrendViewModel();
            // Create sub windows through pure code
            var configWindow = new Window
            {
                Title = "Signal Trend",
                Height = 500,
                Width = 900,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.CanResize,
                DataContext = currentDataContext,
                Owner = Application.Current.MainWindow,
                Content = new Views.DrawSignalTrendView(),
            };


            configWindow.Closed += (s, e) =>
            {
                SignalsConciseView.Refresh();
            };

            //Display window modal mode, block parent window interaction
            configWindow.Show();
        });


        /// <summary>
        /// The command is used to continue or pause drawing table data.
        /// </summary>
        public ICommand RecordLog => new SyncCommand(sender =>
        {
            App.isStore = !App.isStore;
            OnPropertyChanged(nameof(Recordstr));
            if (!App.isStore)
            {
                System.Windows.MessageBoxResult boxResult = System.Windows.MessageBox.Show("Do you need to open the location of Datalog?", "Stop logging", System.Windows.MessageBoxButton.YesNo);
                if (boxResult == System.Windows.MessageBoxResult.Yes)
                {


                    string path = System.IO.Directory.GetCurrentDirectory() + "\\logs";
                    try
                    {
                        if (Directory.Exists(path))
                        {
                            // 使用系统资源管理器打开指定文件夹
                            Process.Start("explorer.exe", path);
                        }
                        else
                        {
                            // 如果文件夹不存在，可以提示用户或执行其他操作
                            System.Windows.MessageBox.Show($"The folder {path} does not exist.", "error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        // 处理可能的异常，例如权限问题或路径无效
                        System.Windows.MessageBox.Show($"Unable to open folder: {ex.Message}", "error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                    }
                }

            }
        });

        /// <summary>
        /// The command is used to connect the current serial port to control motor.
        /// </summary>
        public ICommand StopMonitorAction => new AsyncCommand(async sender =>
        {
            if (_uds.Running)
            {
                await StopAsync();
                //foreach (var svm in _svms)
                //{
                //    svm.StopDrawingHandler?.Invoke(this, EventArgs.Empty);
                //}
            }
        },
        p =>
        {
            return ((_uartAdapter.Running || _xaAdapter.Running || _zlgAdapter.Running) && _uds.Running);
        });




        /// <summary>
        /// Get MCU diagnostic session via UDS 22 service
        /// </summary>
        /// <returns></returns>
        private async Task<int> GetMcuSession()
        {
            int level = 0;
            // Project code.
            Service22 service22 = new Service22();
            service22.Id = DID_MCU_DIAG_SESSION;
            Pdu? pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null && pdu.Data != null)
            {
                try
                {
                    using (BinaryReader reader = new BinaryReader(new MemoryStream(pdu.Data)))
                    {
                        reader.BaseStream.Seek(3, SeekOrigin.Begin);
                        level = reader.ReadByte();
                    }
                }
                catch
                {
                    level = 0;
                }
            }
            return level;
        }


        /// <summary>
        ///  UDS extended session switch + authentication
        /// </summary>
        /// <param name="IsIoControl">false rountine  true  io control</param>
        /// <returns>0=Success; -1=Connection failed; Other=Command failed</returns>
        public async Task<int> IsSwitchSessionNeeded(bool IsIoControl = false)
        {
            int result = 0;
            do
            {
                if (!_uds.Running)
                {
                    result = -1;
                    Log.Debug($"Connection failed.");
                    break;
                }
                //Get MCU diagnostic level via UDS 22 service
                // Attempt to unlock the MCU using UDS Security Access (Service 0x27).
                // Returns true if unlock was successful, false otherwise.
                var success = await _securityService.UnlockMCUAsync();
                if (!success)
                {
                    result = -1;
                }
                break;
            } while (false);

            if (result != 0)
            {
                if (IsControl)
                {
                    Log.Debug($"Io Control failed.");
                }
                else
                {
                    Log.Debug($"Routines command failed.");
                }

            }
            return result;
        }



        /// <summary>
        /// The command is used to start the motor.
        /// </summary>
        public ICommand StartCommand => new AsyncCommand(async sender =>
        {
            int result = 0;
            result = await IsSwitchSessionNeeded();
            // Valid the result.
            if (result == 0)
            {
                // Set MCU control mode and parameters first.
                Service31 service31 = new Service31();
                service31.Subfunc = Service31.START_ROUTINE;

                // Start the motor.
                service31.Id = RID_START_STOP_MOTOR;
                service31.BuildPayload = null;
                Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                if (repsonse != null)
                {
                    result = service31.ParseResponse(repsonse);
                }
            }
        });

        /// <summary>
        /// The command is used to stop the motor.
        /// </summary>
        public ICommand StopCommand => new AsyncCommand(async sender =>
        {
            int result = 0;

            result = await IsSwitchSessionNeeded();

            if (result == 0)
            {
                Service31 service31 = new Service31();
                service31.Subfunc = Service31.STOP_ROUTINE;
                service31.Id = RID_START_STOP_MOTOR;
                Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                if (repsonse != null)
                {
                    result = service31.ParseResponse(repsonse);
                }
            }


        });

        /// <summary>
        /// The command is used to acknowledge the motor fault.
        /// After a fault condition occurs, if the motor needs to be restarted, use this method 31 RID_ACK_FAULT to clear the motor faults. 
        /// This function will clear the fault status and, provided that there are no longer any active fault conditions in the target motor,
        /// reset its state machine to mci_state_idle (idle state).
        /// The Diagnostic Trouble Codes (DTCs) will be converted to historical faults, and there is no need to invoke Service 14 to clear the DTCs.
        /// </summary>
        public ICommand AckFaultCommand => new AsyncCommand(async sender =>
        {
            int result = 0;

            // Attempt to unlock the MCU using UDS Security Access (Service 0x27).
            // Returns true if unlock was successful, false otherwise.
            var success = await _securityService.UnlockMCUAsync();
            if (!success)
            {
                result = -1;
            }
            else
            {
                result = await IsSwitchSessionNeeded();

                if (result == 0)
                {
                    Service31 service31 = new Service31();
                    service31.Subfunc = Service31.START_ROUTINE;
                    service31.Id = RID_ACK_FAULT;
                    Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                    if (repsonse != null)
                    {
                        result = service31.ParseResponse(repsonse);
                    }
                }
            }
        });
        public event Action? OnTaskCompleted;


        /// <summary>
        /// 
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        private async Task<int> setOffset(byte value)
        {
            int result = 0;

            result = await IsSwitchSessionNeeded();

            if (result == 0)
            {
                Service31 service31 = new Service31();
                service31.Subfunc = Service31.START_ROUTINE;
                service31.Id = RID_THRO_OPENING_LNG;
                service31.BuildPayload = writer =>
                {
                    writer.Write(value);
                    return 0;
                };
                Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                if (repsonse != null)
                {
                    result = service31.ParseResponse(repsonse);
                }
            }
            else
            {
                result = -1;
            }

            return result;
        }

        /// <summary>
        /// The command is used to Turn calibration;
        /// </summary>
        public ICommand TurnCalibration => new AsyncCommand(async sender =>
        {
            // Calibrate the 0-degree knob value
            int result = -1;
            // Attempt to unlock the MCU using UDS Security Access (Service 0x27).
            // Returns true if unlock was successful, false otherwise.
            var success = await _securityService.UnlockMCUAsync();
            if (success)
            {
                do
                {
                    MessageBoxResult boxResult = MessageBox.Show("Please fully release the throttle and click 'OK'. If you need to cancel the calibration, please click 'Cancel'", "Calibration", MessageBoxButton.OKCancel, MessageBoxImage.Information);
                    //Cancel calibration
                    if (boxResult == MessageBoxResult.Cancel)
                    {
                        break;
                    }


                    result = await setOffset(0);

                    if (result == 0)
                    {
                        MessageBox.Show("Calibration success!", "Calibration", MessageBoxButton.OK, MessageBoxImage.Information);
                        break;
                    }
                    else
                    {
                        boxResult = MessageBox.Show($"Calibration failed,Error:{result}, please try again.", "Calibration", MessageBoxButton.OKCancel, MessageBoxImage.Error);
                        if (boxResult == MessageBoxResult.Cancel)
                        {
                            break;
                        }
                    }

                } while (true);


                // Calibrate the 100-degree knob value
                do
                {
                    MessageBoxResult boxResult = MessageBox.Show("Please fully tighten the throttle and click 'OK'. If you need to cancel the calibration, please click 'Cancel'", "Calibration", MessageBoxButton.OKCancel, MessageBoxImage.Information);
                    //Cancel calibration
                    if (boxResult == MessageBoxResult.Cancel)
                    {
                        break;
                    }

                    result = await setOffset(0x64);

                    if (result == 0)
                    {
                        MessageBox.Show("Calibration success!", "Calibration", MessageBoxButton.OK, MessageBoxImage.Information);
                        break;
                    }
                    else
                    {
                        boxResult = MessageBox.Show($"Calibration failed,Error:{result}, please try again.", "Calibration", MessageBoxButton.OKCancel, MessageBoxImage.Error);
                        if (boxResult == MessageBoxResult.Cancel)
                        {
                            break;
                        }
                    }
                } while (true);
                MessageBox.Show("Calibration process completed!", "Calibration", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        });



        public ICommand ResetPowerUpFlag => new SyncCommand(sender =>
        {
            if (MotorSpeed != null && MotorSpeed.Value != null)
            {
                var speed = int.Parse(MotorSpeed.Text);
                //if (speed <= 1050 && speed >= 950)
                {
                    int result = 0;
                    var _task = Task.Run(async () =>
                    {
                        var success = await _securityService.UnlockMCUAsync();
                        if (!success)
                        {
                            result = -1;
                        }
                        else
                        {
                            Service31 service31 = new Service31();
                            service31.Subfunc = Service31.START_ROUTINE;
                            service31.Id = RID_RESET_POERT_UP_FLAG;
                            service31.BuildPayload = writer =>
                            {
                                return 0;
                            };
                            int _result = -1;
                            service31.ParsePayload = reader =>
                            {
                                _result = reader.ReadByte();
                                return 0;
                            };

                            Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                            if (repsonse != null)
                            {
                                result = service31.ParseResponse(repsonse);
                            }

                            if (_result == 0)
                            {
                                MessageBox.Show("Reset power up flag success!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
                            }
                            else
                            {
                                MessageBox.Show("Reset power up flag failed!", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                            }
                        }
                    });
                }
                //else
                //{
                //    MessageBox.Show("Please set the motor speed to 1000RPM first!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                //}
            }
            else
            {
                MessageBox.Show("Please set the motor speed first!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        });
        //private const int GWL_STYLE = -16;
        //private const int WS_SYSMENU = 0x80000;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        public ICommand Torque_Operation => new SyncCommand(sender =>
        {
            if (_torqueWindow != null && _torqueWindow.IsLoaded)
            {
                // 关键：先恢复窗口（从最小化状态拉出来），再置顶！
                if (_torqueWindow.WindowState == WindowState.Minimized)
                {
                    _torqueWindow.WindowState = WindowState.Normal;  // 先恢复
                }
                _torqueWindow.Activate();        // 再激活（置顶）
                _torqueWindow.Focus();          // 可选：确保获得焦点
                return;
            }
            var model = new TorqueViewModel(DynService, _uds, _pidViewModel);
            model.SetMonitorModel(Model);
            model.RShunt = RShunt;
            var window = new Window
            {
                Title = " Torque",
                Height = 800,
                Width = 1200,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                //Owner = Application.Current.MainWindow,  // 推荐加上：保持层级关系
                ShowInTaskbar = false,
                Content = new TorqueView(),
                DataContext = model
            };
            model.CloseWindow += () => window.Close();
            TorqueViewModel = model;
            NativeMethods.DisableCloseButton(window);
            _torqueWindow = window;
            window.Closed += (s, e) => _torqueWindow = null;
            window.Show();
        });

        public ICommand Read_Snapshot => new SyncCommand(sender =>
        {
            if (_readsnapshotWindow != null && _readsnapshotWindow.IsLoaded)
            {
                // 关键：先恢复窗口（从最小化状态拉出来），再置顶！
                if (_readsnapshotWindow.WindowState == WindowState.Minimized)
                {
                    _readsnapshotWindow.WindowState = WindowState.Normal;  // 先恢复
                }
                _readsnapshotWindow.Activate();        // 再激活（置顶）
                _readsnapshotWindow.Focus();          // 可选：确保获得焦点
                return;
            }
            var model = new ReadSnapshotViewModel(_uds, Model?.CustomSignals);
            var window = new Window
            {
                Title = "Read Snapshot",
                Height = 800,
                Width = 1200,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                //Owner = Application.Current.MainWindow,  // 推荐加上：保持层级关系
                ShowInTaskbar = false,
                Content = new ReadSnapshotView(),
                DataContext = model
            };
            ReadSnapshotViewModel = model;
            _readsnapshotWindow = window;
            window.Closed += (s, e) => _readsnapshotWindow = null;
            window.Show();
        });

        /// <summary>
        /// Motor alignment
        /// </summary>
        public ICommand MotorAlignment => new SyncCommand(sender =>
        {
            int result = 0;
            var _task = Task.Run(async () =>
            {
                var success = await _securityService.UnlockMCUAsync();
                if (!success)
                {
                    result = -1;
                }
                else
                {
                    Service31 service31 = new Service31();
                    service31.Subfunc = Service31.START_ROUTINE;
                    service31.Id = RID_MOTOR_ALIGN;
                    service31.BuildPayload = writer =>
                    {
                        return 0;
                    };
                    Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                    if (repsonse != null)
                    {
                        result = service31.ParseResponse(repsonse);
                    }
                }
                if (result == 0)
                {
                    Service31 service31 = new Service31();
                    string TipStr = string.Empty;
                    int ParseState = 2;
                    service31.ParsePayload += (reader) =>
                    {
                        ParseState = reader.ReadByte();
                        return 0;
                    };
                    do
                    {
                        service31.Subfunc = Service31.REQUEST_ROUTINE_RESULTS;
                        service31.Id = RID_MOTOR_ALIGN;
                        service31.BuildPayload = writer =>
                        {
                            return 0;
                        };
                        Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                        if (repsonse != null)
                        {
                            result = service31.ParseResponse(repsonse);
                        }
                        switch (ParseState)
                        {
                            case 0:
                                TipStr = "Motor alignment completed!";
                                break;
                            case 1:
                                TipStr = "Motor alignment failed.";
                                break;
                        }
                        if (ParseState != 2)
                        {
                            Application.Current.Dispatcher.Invoke(() =>
                            {
                                MessageBox.Show(TipStr, "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                            });
                            break;
                        }
                        await Task.Delay(200);
                    } while (true);
                }
                else
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show("Motor alignment failed!", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    });
                }

            });
        });



        private Window? ScriptWindow;
        /// <summary>
        /// 打开脚本编辑窗口 窗口独立运行且不影响其他窗口运行,窗口显示内容使用 views.ScriptExecutionView窗口退出函数回调需要使用能够自定义
        /// </summary>
        public ICommand OpenScriptExecutionWindow => new SyncCommand(sender =>
        {
            if (ScriptWindow != null)
            {
                ScriptWindow.Activate();
                return;
            }

            ScriptWindow = new Window
            {
                Title = "脚本编辑与执行",
                Width = 1080,
                Height = 720,
                MinWidth = 800,
                MinHeight = 600,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Application.Current.MainWindow,  // 如果希望知道归属关系但不模态，可选
                // SizeToContent = SizeToContent.WidthAndHeight,
            };

            var scriptView = new Views.ScriptExecutionView();
            ScriptWindow.Content = scriptView;
            ScriptWindow.DataContext = _scriptExecutionViewModel;

            // 保存回调
            EventHandler closedHandler = null!;
            closedHandler = (s, e) =>
            {
                //onClosedCallback?.Invoke();
                ScriptWindow.Closed -= closedHandler; // 防止内存泄漏
                ScriptWindow = null;
            };

            ScriptWindow.Closed += closedHandler;
            ScriptWindow.Show();

        });




        /// <summary>
        /// 
        /// </summary>
        private TextBlock? _messageTextBlock;
        private Button? _closeButton;
        private Window? _torqueWindow;
        private Window? _readsnapshotWindow;
        private bool _testBenchEnable;
        private short _testBenchSpeed;
        private float _testBenchTorque;
        private float _testBenchIntercept;
        private float _testBenchSlope;
        private float _testBenchTorque1;
        private Int32 _testBenchSpeedTarget;
        private float _testBenchTorqueTarget;
        private Int32 _servoPosition;
        private float _testBenchTargetTorque;
        private Int16 _testBenchUpdateTime;
        private float _testBenchInitialValue;
        private float _testBenchMotorSettingSorque;
        private bool MotorStopState = false;

        /// <summary>
        /// Create Create
        /// </summary>
        /// <returns></returns>
        public Window CreateConfigWindow()
        {
            var configWindow = new Window
            {
                Title = "Tip",
                Height = 500,
                Width = 900,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize,                  // 1. 禁止调整大小（同时会隐藏最大化/最小化按钮）
                Owner = Application.Current.MainWindow,
                WindowStyle = WindowStyle.None,                    // 2. 完全去除标题栏和边框（包括关闭按钮）
                ShowInTaskbar = false,
                AllowsTransparency = false                         // WindowStyle.None 时通常保持 false
            };

            // 主布局使用 Grid（最简单可靠的居中+右下角定位方式）
            var grid = new Grid
            {
                Background = Brushes.White,                        // Grid 背景（阴影依附于此）
                Margin = new Thickness(20)                         // 关键：外边距制造阴影可见空间
            };
            // 为 Grid 添加边缘阴影效果
            grid.Effect = new DropShadowEffect
            {
                Color = Colors.Black,       // 阴影颜色
                Direction = 315,            // 阴影方向（315° 为左上到右下）
                ShadowDepth = 5,            // 阴影偏移距离（像素）
                BlurRadius = 15,            // 模糊半径（越大越柔和）
                Opacity = 0.4               // 阴影透明度（0.3~0.5 最自然）
            };
            configWindow.Content = grid;

            // 1. 居中文字
            _messageTextBlock = new TextBlock
            {
                Text = "",
                FontSize = 24,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center
            };
            grid.Children.Add(_messageTextBlock);

            // 2. 右下角关闭按钮
            _closeButton = new Button
            {
                Content = "confirm",
                Width = 100,
                Height = 40,
                FontSize = 16,
                Visibility = Visibility.Hidden,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 20, 20)   // 距离右下角 20 像素
            };

            // 点击按钮关闭自身窗口
            _closeButton.Click += (sender, e) => configWindow.Close();

            grid.Children.Add(_closeButton);

            return configWindow;
        }


        /// <summary>
        /// 数据更新事件，用于向上层通知最新的台架数据（速度、位置、转矩、使能状态）
        /// </summary>
        public event Action? ResetCommandAction;
        /// <summary>
        /// The command is used to reset the ECU.
        /// </summary>
        public ICommand ResetCommand => new AsyncCommand(async sender =>
        {
            if (!_uds.Running)
            {
                return;
            }

            Service11 service11 = new Service11();
            service11.Subfunc = Service11.HARD_RESET;
            service11.SuppressPositiveResponse = true;
            if (_uds != null)
            {
                await (_uds.Request(service11.BuildRequest()));
            }
            ResetCommandAction?.Invoke();



        });

        /// <summary>
        /// The command is used to perform different operations.
        /// </summary>
        public ICommand UpCommand => new SyncCommand(async sender =>
        {
            //await  QueryDIDToTarget();

            var success = await _securityService.UnlockMCUAsync();

            if (success)
            {
                switch (CtrlModeSelectedIndex)
                {
                    case 0:
                        SpeedRampCommand.Execute(sender);
                        break;
                    case 1:
                        TorqueRampCommand.Execute(sender);
                        break;
                    case 2:
                        PosRampCommand.Execute(sender);
                        break;
                }
            }
        });
        /// <summary>
        /// The command is used to perform different operations.
        /// </summary>
        /// <param name="Id"> The ID of the service.</param>
        /// <param name="target"> The target value.</param> 
        /// <param name="duration"> The duration of the ramp.</param> 
        /// <returns></returns>
        public async Task RampCommandAsync(UInt16 Id, Object target, UInt16 duration)
        {
            int result = await IsSwitchSessionNeeded();

            if (result == 0)
            {
                Service31 service31 = new Service31();
                service31.Subfunc = Service31.START_ROUTINE;
                service31.Id = Id;
                service31.BuildPayload = writer =>
                {
                    // Transform the RPM to 0.1Hz
                    if (target is Int16)
                    {
                        writer.Write(Service31.SwapS16((Int16)target));

                    }
                    else if (target is byte[])
                    {
                        writer.Write((byte[])target);
                    }
                    writer.Write(Service31.Swap16(duration));

                    return 0;
                };
                if (_uds != null) await (_uds.Request(service31.BuildRequest()));
            }
        }
        /// <summary>
        /// The command is used to start a speed ramp.
        /// </summary>
        public ICommand SpeedRampCommand => new AsyncCommand(async sender =>
        {
            Int16 targetSpeed = (Int16)(TargetSpeed * 100 / 60);

            await RampCommandAsync(RID_SPEED_RAMP, targetSpeed, Duration);

        });

        /// <summary>
        /// The command is used to start a speed ramp.
        /// </summary>
        public ICommand TorqueRampCommand => new AsyncCommand(async sender =>
        {

            Affine? affine = Model?.FindAffineByUnit("A");
            if (affine != null)
            {
                Int16 targetTorque = (Int16)affine.Inverse(TargetTorque);
                await RampCommandAsync(RID_TORQUE_RAMP, targetTorque, Duration);
            }
        });

        /// <summary>
        /// The command is used to start a speed ramp.
        /// </summary>
        public ICommand PosRampCommand => new AsyncCommand(async sender =>
        {
            byte[] bytes = BitConverter.GetBytes(TargetPosition);
            Array.Reverse(bytes);
            await RampCommandAsync(RID_POS_RAMP, bytes, PosDuration);

        });




        /// <summary>
        /// The command is used to return authority shift gear.
        /// </summary>
        public ICommand ReturnShiftCommand => new AsyncCommand(async sender =>
        {
            int result = await IsSwitchSessionNeeded(true);
            if (result == 0)
            {
                Service2f service2f = new Service2f();
                service2f.Id = IOID_GEAR_POSITION_CTRL;
                service2f.Ctrl_type = Service2f.RETURN_CONTROL_TO_ECU;
                service2f.BuildPayload = writer =>
                {
                    return 0;
                };
                if (_uds != null)
                {
                    var response = await _uds.Request(service2f.BuildRequest());
                    if (response == null || service2f.ParseResponse(response) != 0)
                    {
                        MessageBoxResult megresult = MessageBox.Show("Failed to return gear authority!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                //Switch session
                Service10 service10 = new Service10();
                service10.Subfunc = Service10.EXTENDED_DIAG_SESSION;
                if (_uds != null)
                {
                    var response = await _uds.Request(service10.BuildRequest());
                    if (response == null || service10.ParseResponse(response) != 0)
                    {
                        MessageBoxResult megresult = MessageBox.Show("Extended Diagnostic Session failed!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                IsControl = false;
            }
        });

        /// <summary>
        /// The command is used to shift gear.
        /// </summary>
        public ICommand ShiftGearCommand => new AsyncCommand(async sender =>
        {
            int result = await IsSwitchSessionNeeded(true);
            if (result == 0)
            {
                Service2f service2f = new Service2f();
                service2f.Id = IOID_GEAR_POSITION_CTRL;
                service2f.Ctrl_type = Service2f.SHORT_TERM_ADJUSTMENT;
                service2f.BuildPayload = writer =>
                {
                    byte? gear = GetTransmitValue();
                    if (gear != null)
                    {
                        writer.Write((byte)gear);
                    }
                    return 0;
                };
                if (_uds != null)
                {
                    var response = await _uds.Request(service2f.BuildRequest());
                    if (response == null || service2f.ParseResponse(response) != 0)
                    {
                        MessageBoxResult megresult = MessageBox.Show("Failed to shift gear!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
        });



        /// <summary>
        /// The command is used to return throttle value.
        /// </summary>
        public ICommand ReturnThrottleCommand => new AsyncCommand(async sender =>
        {
            int result = await IsSwitchSessionNeeded(true);
            if (result == 0)
            {
                Service2f service2f = new Service2f();
                service2f.Id = IOID_ACCER_CTRL;
                service2f.Ctrl_type = Service2f.RETURN_CONTROL_TO_ECU;
                service2f.BuildPayload = writer =>
                {
                    return 0;
                };

                if (_uds != null)
                {
                    var response = await _uds.Request(service2f.BuildRequest());
                    if (response == null || service2f.ParseResponse(response) != 0)
                    {
                        MessageBoxResult megresult = MessageBox.Show("Release throttle control permission!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }

                //Switch session
                Service10 service10 = new Service10();
                service10.Subfunc = Service10.EXTENDED_DIAG_SESSION;
                if (_uds != null)
                {
                    var response = await _uds.Request(service10.BuildRequest());
                    if (response == null || service10.ParseResponse(response) != 0)
                    {
                        MessageBoxResult megresult = MessageBox.Show("Extended Diagnostic Session failed!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                IsControl = false;
            }
        });

        /// <summary>
        /// The command is used to throttle value.
        /// </summary>
        public ICommand ThrottleValCommand => new AsyncCommand(async sender =>
        {
            int result = await IsSwitchSessionNeeded(true);
            if (result == 0)
            {
                Service2f service2f = new Service2f();
                service2f.Id = IOID_ACCER_CTRL;
                service2f.Ctrl_type = Service2f.SHORT_TERM_ADJUSTMENT;
                service2f.BuildPayload = writer =>
                {
                    writer.Write(TargetThrottle);
                    return 0;
                };
                if (_uds != null)
                {
                    var response = await _uds.Request(service2f.BuildRequest());
                    if (response == null || service2f.ParseResponse(response) != 0)
                    {
                        MessageBoxResult megresult = MessageBox.Show("Failed to set throttle position!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
        });



        /// <summary>
        ///  Return brake control authority
        /// </summary>
        public ICommand ReturnBrakeCommand => new AsyncCommand(async sender =>
        {
            int result = await IsSwitchSessionNeeded(true);
            if (result == 0)
            {
                Service2f service2f = new Service2f();
                service2f.Id = IOID_BRAKE_CTRL;
                service2f.Ctrl_type = Service2f.RETURN_CONTROL_TO_ECU;
                service2f.BuildPayload = writer =>
                {
                    return 0;
                };
                if (_uds != null) await (_uds.Request(service2f.BuildRequest()));

                //Switch session
                Service10 service10 = new Service10();
                service10.Subfunc = Service10.EXTENDED_DIAG_SESSION;
                if (_uds != null)
                {
                    var response = await _uds.Request(service10.BuildRequest());
                    if (response == null || service10.ParseResponse(response) != 0)
                    {
                        MessageBoxResult megresult = MessageBox.Show("Extended Diagnostic Session failed!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                IsControl = false;
            }
        });

        /// <summary>
        /// Command to send brake control request.
        /// </summary>
        public ICommand BrakeCommand => new AsyncCommand(async sender =>
        {
            int result = await IsSwitchSessionNeeded(true);
            if (result == 0)
            {
                Service2f service2f = new Service2f();
                service2f.Id = IOID_BRAKE_CTRL;
                service2f.Ctrl_type = Service2f.SHORT_TERM_ADJUSTMENT;
                service2f.BuildPayload = writer =>
                {
                    byte brake = GetBrakeValue();
                    writer.Write(brake);
                    return 0;
                };
                if (_uds != null)
                {
                    var response = await _uds.Request(service2f.BuildRequest());
                    if (response == null || service2f.ParseResponse(response) != 0)
                    {
                        MessageBoxResult megresult = MessageBox.Show("Failed to set brake!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
        });

        public int SelectedTabIndex { get; set; } = 0;


        /// <summary>
        /// Create the view model for the motor control ultility.
        /// </summary>
        public MonitorViewModel(UdsService _udsService, UartViewModel uartAdapter, XaViewModel xaAdapter, DynService dynService, ModbusService modbusService, ZlgViewModel zlgAdapter, PidViewModel pidViewModel, TorqueViewModel torqueViewModel, BluetoothViewModel bluetoothAdapter, ScriptExecutionViewModel scriptExecutionViewModel)
        {

            //TorqueViewModel = torqueViewModel;
            DynService = dynService;
            ModbusService = modbusService;
            SelectedGear = "D1";
            _uds = _udsService;
            _securityService = new McuSecurityService(_uds);
            _uds.Pid = (byte)(DYNAMIC_DID & 0xFF);
            _uds.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(UdsService.Running))
                {
                    OnPropertyChanged(nameof(StartMonitorAction));
                    OnPropertyChanged(nameof(ContinueOrPause));
                    OnPropertyChanged(nameof(RecordLog));
                    OnPropertyChanged(nameof(StopMonitorAction));
                    OnPropertyChanged(nameof(StopMonitorAction));
                }
            };

            // Initialize the uart device.
            _uartAdapter = uartAdapter;
            _xaAdapter = xaAdapter;
            _zlgAdapter = zlgAdapter;
            _pidViewModel = pidViewModel;

            _bluetoothAdapter = bluetoothAdapter;
            _scriptExecutionViewModel = scriptExecutionViewModel;
            _scriptExecutionViewModel.FileLoaded += (s, e) =>
            {
                if (_scriptExecutionViewModel.FileName != null && ScriptWindow != null)
                {
                    ScriptWindow.Title = "脚本编辑与执行" + _scriptExecutionViewModel.FileName;
                }
            };
            _uartAdapter.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(UartViewModel.Running))
                {
                    changeUI();
                }
            };
            _xaAdapter.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(XaViewModel.Running))
                {
                    changeUI();
                }
            };
            _zlgAdapter.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(ZlgViewModel.Running))
                {
                    changeUI();
                }
            };

            _bluetoothAdapter.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(BluetoothViewModel.Running))
                {
                    changeUI();
                }
            };

            SignalsView = CollectionViewSource.GetDefaultView(Signals);
            SignalsConciseView = CollectionViewSource.GetDefaultView(ConciseSignal);

            //SignalsView.Filter = FilterPredicate; // 设置过滤器委托
            SignalsConciseView.Filter = FilterPredicate2Poll; // 设置过滤器委托


            DynService.PropertyChanged += DynService_PropertyChanged;


            ModbusService.BenchDataUpdated += ModbusService_BenchDataUpdated;
        }

        private void ModbusService_BenchDataUpdated(BenchData data)
        {
            Dispatcher.CurrentDispatcher.Invoke(() =>
            {

                if (data != null)
                {
                    TestBenchSpeed = data.Speed;
                    TestBenchTorque = data.Torque;
                    _testBenchEnable = data.Enable;
                    ServoPosition = data.ServoPosition;
                    OnPropertyChanged(nameof(TestBenchTorque));
                    OnPropertyChanged(nameof(TestBenchEnable));
                    OnPropertyChanged(nameof(TestBenchSpeed));
                    OnPropertyChanged(nameof(ServoPosition));
                    OnPropertyChanged(nameof(TestBenchEnablebo));
                    //                    Log.Debug($"TestBenchSpeed: {TestBenchSpeed}, TestBenchTorque: {TestBenchTorque}, TestBenchEnable: {_testBenchEnable}, ServoPosition: {ServoPosition}");
                }
            });
        }

        private void changeUI()
        {
            OnPropertyChanged(nameof(StartMonitorAction));
            OnPropertyChanged(nameof(ContinueOrPause));
            OnPropertyChanged(nameof(RecordLog));
            OnPropertyChanged(nameof(StopMonitorAction));
        }

        /// <summary>
        /// 自动分配初始 ShowIndex 值（1-based 递增）。
        /// </summary>
        private void AssignInitialShowIndex(List<SignalViewModel> _signals)
        {
            if (_signals == null || !_signals.Any()) return;

            // 检查是否需分配（可选：若所有为 0，则分配；否则跳过以保留用户自定义）
            bool allZero = _signals.All(s => s.ShowIndex == 0);
            if (!allZero) return;

            for (int i = 0; i < _signals.Count; i++)
            {
                _signals[i].ShowIndex = (uint)(i + 1);  // 从 1 开始分配
            }
        }

        private void DynService_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            var Timestamp = DynService.Timestamp;
            var Torque = DynService.Torque / 100.0f;
            var Speed = DynService.Speed / 10.0f;
            Dispatcher.CurrentDispatcher.Invoke(() =>
            {
                lock (this)
                {
                    if (TorqueLineSeries != null && SPeedLineSeries != null && !_isPause)
                    {

                        if (SensorTorquePoll)
                        {
                            TorqueLineSeries.Points.Add(new DataPoint(Timestamp, Torque));

                        }
                        if (SensorSpeedPoll)
                        {
                            SPeedLineSeries.Points.Add(new DataPoint(Timestamp, Speed));
                        }
                        if (TorqueLineSeries.Points.Count > 4000)
                        {
                            TorqueLineSeries.Points.RemoveAt(0);
                        }
                        if (SPeedLineSeries.Points.Count > 4000)
                        {
                            SPeedLineSeries.Points.RemoveAt(0);
                        }
                        SensorTorque = Torque;
                        SensorSpeed = Speed;
                        OnPropertyChanged(nameof(SensorTorque));
                        OnPropertyChanged(nameof(SensorSpeed));
                    }
                }
            });

        }


        private bool FilterPredicate2Poll(object item)
        {
            if (item is SignalViewModel signal)
            {
                // 当 IsStartMonitor 为 true 时，仅显示 Poll 为 true 的项
                // 为 false 时，显示所有项
                return signal.Poll;
            }
            return false;
        }
        /// <summary>
        /// Update the signal list after model has been changed.
        /// </summary>
        protected override void OnModelChanged()
        {
            Fault = new SignalViewModel(new SignalModel() { Id = DID_MCU_FAULT, Name = "MCU HISTORICAL FAULT", Type = 3, Length = 2, Offset = 1 });
            CurrentFault = new SignalViewModel(new SignalModel() { Id = DID_MCU_CURRENT_FAULT, Name = "MCU CURRENT FAULT", Type = 3, Length = 2, Offset = 1 });
            OnTaskCompleted?.Invoke();
            _svms.Clear();
            _pidViewModel._svms.Clear();
            _svmconcises.Clear();
            AccumulatedLength = 0;
            SignalsView.SortDescriptions.Clear();
            SignalsConciseView.SortDescriptions.Clear();
            // Initialze the register view models.
            foreach (var signal in Model?.Signals ?? new List<SignalModel>())
            {
                SignalViewModel vm = new SignalViewModel(signal);

                _svms.Add(vm);
                _svmconcises.Add(vm);
                _pidViewModel._svms.Add(vm);
                switch (signal.Id)
                {
                    case 0x704:
                        _mcuTemperature = vm;
                        break;
                    case 0x901:
                        _motorTemperature = vm;
                        break;
                    case 0x902:
                        _motorPower = vm;
                        break;
                    case 0x903:
                        _motorSpeed = vm;
                        break;
                    case 0x701:
                        _motorState = vm;
                        break;
                    case 0x713:
                        switch (vm.Name)
                        {
                            case "I_Q":
                                _iq = vm;
                                break;
                            case "I_D":
                                _id = vm;
                                break;
                        }
                        break;

                    case 0x720:
                        if (vm.Name == "U_OFFSET")
                        {
                            _u_offset = vm;
                        }
                        else if (vm.Name == "V_OFFSET")
                        {
                            _v_offset = vm;
                        }
                        else if (vm.Name == "W_OFFSET")
                        {
                            _w_offset = vm;
                        }
                        break;
                }
                if (vm.Poll)
                {
                    AccumulatedLength += vm.Length;
                }
                vm.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(SignalViewModel.Poll))
                    {
                        if (s is SignalViewModel svm)
                        {
                            if (svm.Poll)
                            {
                                AccumulatedLength += svm.Length;
                            }
                            else
                            {
                                AccumulatedLength -= svm.Length;
                            }
                            if (AccumulatedLength > MaximumSignalLength && svm.Poll)
                            {
                                MessageBox.Show($"The signal length exceeds {MaximumSignalLength} bytes, please check the signal configuration.", "Tip", MessageBoxButton.OK, MessageBoxImage.Warning);
                                if (svm.Poll)
                                {
                                    svm.Poll = false;
                                }
                            }
                        }
                    }
                };
            }
            AssignInitialShowIndex(_svms);
            AssignInitialShowIndex(_svmconcises);

            SignalsView.SortDescriptions.Add(new SortDescription(nameof(SignalViewModel.ShowIndex), ListSortDirection.Ascending));
            SignalsConciseView.SortDescriptions.Add(new SortDescription(nameof(SignalViewModel.ShowIndex), ListSortDirection.Ascending));

            OnPropertyChanged(nameof(McuState));
            OnPropertyChanged(nameof(Fault));
            OnPropertyChanged(nameof(CurrentFault));
            OnPropertyChanged(nameof(CtrlMode));


            // 更新过滤器并刷新视图
            if (SignalsView != null)
            {
                SignalsView.Refresh();
                _pidViewModel.SignalsView?.Refresh();
                SignalsConciseView.Refresh();
            }


            OnPropertyChanged(nameof(MCUTemperature));
            OnPropertyChanged(nameof(MotorTemperature));
            OnPropertyChanged(nameof(MotorPower));
            OnPropertyChanged(nameof(MotorSpeed));
            //OnPropertyChanged(nameof(SpeedReference));
            //OnPropertyChanged(nameof(MechanicalSpeed));
        }

        /// <summary>
        /// Create a new plot model with given parameters.
        /// </summary>
        /// <param name="title"></param>
        /// <param name="unit"></param>
        /// <returns></returns>
        public static PlotModel CreatePlotModel(string title, string unit, double min, double max)
        {
            // Create a new plot model with default setting.
            PlotModel plotModel = new PlotModel
            {
                Title = title,
                TitleFontSize = 12,// Set font Size of the title
                TitleFontWeight = OxyPlot.FontWeights.Normal,

            };

            // Create x axis with default setting.
            LinearAxis x = new LinearAxis
            {
                Position = AxisPosition.Bottom,
                Title = "Times (s)",
                Minimum = -1,
                Maximum = CYCLE * POINTS,

                LabelFormatter = value => (value / 1000.0).ToString("F0"),  // 核心！毫秒 → 秒

                AxislineStyle = LineStyle.Solid,
                AxislineThickness = 1,

                // 主刻度 = 1 秒（内部单位仍是毫秒，所以写 1000）
                MajorStep = 1000,                         // 1 秒
                MajorGridlineStyle = LineStyle.Dot,
                MajorGridlineThickness = 1,

                // 次刻度 = 0.1 秒（即 100 毫秒）
                MinorStep = 100,                          // 0.1 秒
                MinorTickSize = 4,
                MinorGridlineStyle = LineStyle.None,      // 可改成 Dot 如果想要更细的网格
            };

            // Create y axis with default setting.
            LinearAxis y = new LinearAxis
            {
                Position = AxisPosition.Left,
                Title = $"{title} ({unit})",
                Minimum = min,
                Maximum = max,
                AxislineStyle = LineStyle.Solid,
                AxislineThickness = 1,
                MajorGridlineStyle = LineStyle.Dot,
                MinorGridlineStyle = LineStyle.None,
                Key = $"{unit}"
            };

            // Add x, y axes.
            plotModel.Axes.Add(x);
            plotModel.Axes.Add(y);

            return plotModel;
        }

        /// <summary>
        /// Reset the period did setting.
        /// </summary>
        /// <returns></returns>
        public async Task<int> ResetPeriodDidAsync()
        {
            int result = 0;
            var count = 0;
            do
            {
                // Reset the period definition.
                Service2a service2a = new Service2a();
                service2a.Mode = Service2a.STOP;
                service2a.Ids = new byte[] { (byte)(DYNAMIC_DID & 0xFF) };
                Pdu? pdu = await (_uds?.Request(service2a.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                if (pdu != null)
                {
                    result = service2a.ParseResponse(pdu);
                }
                if (result == 0 && pdu != null) break;
                count++;
            } while (count < 3);

            //periodDefined = false;
            count = 0;
            do
            {
                // Reset the dynamic definition
                Service2c service2c = new Service2c();
                service2c.Id = DYNAMIC_DID;
                service2c.Subfunc = Service2c.CLEAR_DEFINITION;

                service2c.SourceDataIds = new List<SourceDataId>() { new SourceDataId() { Id = DYNAMIC_DID } };
                Pdu? pdu = await (_uds?.Request(service2c.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                if (pdu != null)
                {
                    result = service2c.ParseResponse(pdu);
                }
                if (result == 0 && pdu != null) break;
                count++;
            } while (count < 3);
            //dynamicDefined = false;

            return result;
        }

        /// <summary>
        /// Update periodic did reading according to user setting.
        /// </summary>
        /// <returns></returns>
        public async Task<int> UpdatePeriodDidAsync()
        {
            int result = 0;

            // Reset the dynamicall setting.
            dynamicDid.Clear();

            // Walk through all signal view mode to build the dynamic data identifier.
            foreach (var vm in Signals)
            {
                if (vm.Poll)
                {
                    dynamicDid.AddSignal(vm);
                }
            }

            // Try to define a dynamic did
            Service2c service2c = new Service2c();
            service2c.Id = DYNAMIC_DID;
            service2c.Subfunc = Service2c.DEFINE_BY_IDENTIFIER;
            // service2c.SourceDataIds = _sources;
            service2c.BuildPayload = w => dynamicDid.BuildRequest(w);
            Pdu? pdu = await (_uds?.Request(service2c.BuildRequest()) ?? Task.FromResult(default(Pdu)));
            if (pdu != null && 0 == (result = service2c.ParseResponse(pdu)))
            {
                //dynamicDefined = true;

                // Try to define period did
                Service2a service2a = new Service2a();
                service2a.Mode = Service2a.FAST_RATE;
                service2a.Ids = new byte[] { (byte)(DYNAMIC_DID & 0xFF) };
                pdu = await (_uds?.Request(service2a.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                if (pdu != null)
                {
                    result = service2a.ParseResponse(pdu);

                    if (0 == result)
                    {
                        //periodDefined = true;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// The method is used to restore all plot setting before start monitor.
        /// </summary>
        public void RestorePlots()
        {
            // Clear all series from the plot model to avoid the exception throw.
            CurrentPlotModel.Series.Clear();
            VoltagePlotModel.Series.Clear();
            AnglePlotModel.Series.Clear();
            SpeedPlotModel.Series.Clear();
            FluxWeakPlotModel.Series.Clear();
            // PowerPlotModel.Series.Clear();

            // The sensor speed Line series.
            SPeedLineSeries = new LineSeries
            {
                Title = "sensor speed",
                LegendKey = "sensor speed",
                StrokeThickness = 2,
                YAxisKey = "RPM",

            };
            // The sensor torque Line series.
            TorqueLineSeries = new LineSeries
            {
                Title = "sensor torque",
                LegendKey = "sensor torque",
                StrokeThickness = 2,
                YAxisKey = "V",

            };
            // Re-new all plot models.
            CurrentPlotModel = CreatePlotModel("Current", "A", -50, 50);
            VoltagePlotModel = CreatePlotModel("Voltage", "V", -100, 100);
            AnglePlotModel = CreatePlotModel("Angle", "Degree", -180, 180);
            SpeedPlotModel = CreatePlotModel("Speed", "RPM", -7500, 7500);
            // PowerPlotModel = CreatePlotModel("Power", "KW", 0, 3);
            FluxWeakPlotModel = CreatePlotModel("Flux Weak", "%", -100, 1100); ;

            // Calcuate series color with the variable below.
            int i = 0, j = 0, k = 0, l = 0, m = 0;

            // Find out all available series to add them to suitable plot with suitable color. 
            foreach (var vm in Signals)
            {
                if (vm.Plot)
                {
                    // Save the points
                    //vm.Points = POINTS;

                    // Current?
                    if (vm.Unit == CurrentPlotModel.Axes[1].Key)
                    {
                        vm.LineSeries.Color = _colors[i++];
                        vm.PointsClear();
                        CurrentPlotModel.Series.Add(vm.LineSeries);

                    }

                    // Voltage
                    if (vm.Unit == VoltagePlotModel.Axes[1].Key)
                    {
                        vm.LineSeries.Color = _colors[j++];
                        vm.PointsClear();
                        VoltagePlotModel.Series.Add(vm.LineSeries);
                    }

                    // Angle
                    if (vm.Unit == AnglePlotModel.Axes[1].Key)
                    {
                        vm.LineSeries.Color = _colors[k++];
                        vm.PointsClear();
                        AnglePlotModel.Series.Add(vm.LineSeries);
                    }

                    // Speed
                    if (vm.Unit == SpeedPlotModel.Axes[1].Key)
                    {
                        vm.LineSeries.Color = _colors[l++];
                        vm.PointsClear();
                        SpeedPlotModel.Series.Add(vm.LineSeries);
                    }

                    // Power
                    //if (vm.Unit == PowerPlotModel.Axes[1].Key)
                    //{
                    //    vm.LineSeries.Color = _colors[m++];
                    //    vm.LineSeries.Points.Clear();
                    //    PowerPlotModel.Series.Add(vm.LineSeries);
                    //}

                    // Power
                    if (vm.Unit == FluxWeakPlotModel.Axes[1].Key)
                    {
                        vm.LineSeries.Color = _colors[m++];
                        vm.PointsClear();
                        FluxWeakPlotModel.Series.Add(vm.LineSeries);
                    }
                }
            }
            // Add the sensor speed line series to the speed plot model.
            SpeedPlotModel.Series.Add(SPeedLineSeries);
            // Add the sensor torque line series to the voltage plot model.
            VoltagePlotModel.Series.Add(TorqueLineSeries);

            // Notify all plot to update
            OnPropertyChanged(nameof(CurrentPlotModel));
            OnPropertyChanged(nameof(VoltagePlotModel));
            OnPropertyChanged(nameof(AnglePlotModel));
            OnPropertyChanged(nameof(SpeedPlotModel));
            // OnPropertyChanged(nameof(PowerPlotModel));
            OnPropertyChanged(nameof(FluxWeakPlotModel));
        }

        /// <summary>
        /// The method is used to read the basic MCU information with UDS service.
        /// </summary>
        /// <returns></returns>
        private async Task<int> ReadMcuInfo()
        {
            // Project code.
            Service22 service22 = new Service22();
            service22.Id = DID_MCU_PC;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_PC]?.Parse(0, w);
                return 0;
            };
            Pdu? pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            // Project code.
            service22.Id = DID_MCU_PN;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_PN]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            // mcu Date
            service22.Id = DID_MCU_PD;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_PD]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            // ecu Date
            service22.Id = DID_MCU_PROG_DATE;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_PROG_DATE]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            // Product Date
            service22.Id = DID_MCU_HW_VER;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_HW_VER]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            service22.Id = DID_MCU_BOOT_FW_VER;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_BOOT_FW_VER]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            // Product Date
            service22.Id = DID_MCU_FW_VER;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_FW_VER]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            //ECU serial number.
            service22.Id = DID_MCU_SERIAL_NUM;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_SERIAL_NUM]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            //ECU software compilation Date.eg. "20251016"
            service22.Id = DID_MCU_CD;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_CD]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            //diagnostic protocol version
            service22.Id = DID_MCU_CP;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_CP]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            //communication protocol version
            service22.Id = DID_MCU_DP;
            service22.ParsePayload = w =>
            {
                this[DID_MCU_DP]?.Parse(0, w);
                return 0;
            };
            pdu = await _uds.Request(service22.BuildRequest());
            if (pdu != null) { service22.ParseResponse(pdu); }

            return 0;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <returns></returns>
        public async Task<int> ChangeModeAsync()
        {
            int result = 0;
            do
            {
                if (!_uds.Running)
                {
                    result = await _uds.StartAsync();
                    if (result != 0) break;
                    //await StartAsync();
                }
                break;

            } while (false);

            // Recovery if failed.
            if (0 != result)
            {
                await StopAsync();
            }
            return result;
        }
        #region 优化
        private Channel<Pdu>? _pduChannel;
        private PeriodicTimer? _uiRefreshTimer;
        private const int UiRefreshIntervalMs = 200;
        private Task? _parseTask;
        private Task? _uiRefreshTask;
        private readonly object _lock = new object();

        #endregion



        ///// <summary>
        ///// The method is used to start the protocol stack and listen on it.
        ///// </summary>
        ///// <returns></returns>
        //public async Task<int> StartAsync()
        //{
        //    int result = 0;
        //    if (AccumulatedLength > MaximumSignalLength)
        //    {
        //        MessageBox.Show($"The signal length exceeds {MaximumSignalLength} bytes, please check the signal configuration.", "Tip", MessageBoxButton.OK, MessageBoxImage.Warning);
        //        return -1;
        //    }
        //    // Restore all plots.
        //    RestorePlots();
        //    Startupstatus?.Invoke(null, true);
        //    do
        //    {
        //        // Try to open the uds service
        //        result = await _uds.StartAsync();
        //        DynService.setStarttime(HighResolutionTimer.Milliseconds);
        //        if (result != 0) break;
        //        await Task.Delay(1000);
        //        // Try to switch to the extension session.
        //        int session = await GetMcuSession();
        //        if (session != 0x03)
        //        {
        //            Service10 service10 = new Service10();
        //            service10.Subfunc = Service10.EXTENDED_DIAG_SESSION;
        //            var request = service10.BuildRequest();
        //            var response = await _uds.Request(request);
        //            if (response == null || (result = service10.ParseResponse(response)) != 0)
        //            {
        //                result = -1;
        //                break;
        //            }
        //        }

        //        // Don't need to check the result.
        //        result = await ReadMcuInfo();

        //        if (IsControl)
        //        {
        //            IsEditable = IsControl;

        //            var success = await _securityService.CheckUnlockMCUAsync();
        //            if (!success)
        //            {
        //                result = -1;
        //                break;
        //            }
        //        }

        //        // Make the period reset 
        //        await ResetPeriodDidAsync();

        //        // Define the dynamic DID
        //        result = await UpdatePeriodDidAsync();
        //        if (result != 0) break;
        //        // Reset the plot axes and data
        //        ResetPlotAxesAndData();
        //        // Create a cancel token source
        //        _cts = new CancellationTokenSource();
        //        IsStartMonitor = true;
        //        // Create a new task to receive the periodic did reading.
        //        _rxTask = Task.Run(async () =>
        //        {
        //            // Create service2a to parse the periodic pdu.
        //            Service2a service2a = new Service2a();
        //            service2a.Ids = new byte[] { (byte)(DYNAMIC_DID & 0xFF) };
        //            service2a.ParsePayload = reader =>
        //            {
        //                if (service2a.Response != null)
        //                {
        //                    // Read next source data identifier if it available.
        //                    while (reader.BaseStream.Position < reader.BaseStream.Length)
        //                    {
        //                        dynamicDid.ParseResponse((int)service2a.Response.Timestamp, reader);
        //                    }
        //                }

        //                return 0;
        //            };


        //            while (!_cts.IsCancellationRequested)
        //            {
        //                // Try to read the periodic Pdu
        //                try
        //                {
        //                    CancellationTokenSource timout = new CancellationTokenSource(40);
        //                    Pdu? pdu = await _uds.ReceivePeriodicPduAsync(timout.Token);
        //                    if (pdu != null)
        //                    {
        //                        // Update the signals.

        //                        service2a.ParseResponse(pdu);
        //                        TorqueViewModel?.SetMotorSpeedSignal(double.Parse(_motorSpeed.Text));
        //                        TorqueViewModel?.SetMotorTemperatureSignal(double.Parse(_motorTemperature.Text));
        //                        TorqueViewModel?.SetMcuTemperatureSignal(double.Parse(_mcuTemperature.Text));
        //                        TorqueViewModel?.SetMotorStateSignal(_motorState.Text);
        //                        TorqueViewModel?.SetIqSignal(double.Parse(_iq.Text));
        //                        TorqueViewModel?.SetIdSignal(double.Parse(_id.Text));
        //                        if (!_isPause)
        //                        {
        //                            var now = HighResolutionTimer.Milliseconds;
        //                            if ((now - _lastRefreshTime) > RefreshIntervalMs)
        //                            {
        //                                UpdateUIOnMainThread(() =>
        //                                {
        //                                    try
        //                                    {
        //                                        if (pdu.Timestamp > CurrentPlotModel.DefaultXAxis.Maximum)
        //                                        {
        //                                            FluxWeakPlotModel.Axes[0].Maximum = CurrentPlotModel.Axes[0].Maximum = VoltagePlotModel.Axes[0].Maximum = AnglePlotModel.Axes[0].Maximum = SpeedPlotModel.Axes[0].Maximum =/* PowerPlotModel.Axes[0].Maximum = */pdu.Timestamp;
        //                                            FluxWeakPlotModel.Axes[0].Minimum = CurrentPlotModel.Axes[0].Minimum = VoltagePlotModel.Axes[0].Minimum = AnglePlotModel.Axes[0].Minimum = SpeedPlotModel.Axes[0].Minimum =/* PowerPlotModel.Axes[0].Minimum = */pdu.Timestamp - CYCLE * POINTS;
        //                                        }
        //                                        CurrentPlotModel.InvalidatePlot(true);
        //                                        VoltagePlotModel.InvalidatePlot(true);
        //                                        AnglePlotModel.InvalidatePlot(true);
        //                                        SpeedPlotModel.InvalidatePlot(true);
        //                                        // PowerPlotModel.InvalidatePlot(false);
        //                                        FluxWeakPlotModel.InvalidatePlot(true);
        //                                    }
        //                                    catch (Exception ex)
        //                                    {
        //                                        Log.Error(ex, "Failed to update the UI");
        //                                    }
        //                                    _lastRefreshTime = now;
        //                                });
        //                            }
        //                            var now1 = HighResolutionTimer.Milliseconds;
        //                            if ((now1 - _lastRefreshSignalViewime) > RefreshSignalViewIntervalMs)
        //                            {
        //                                UpdateUIOnMainThread(() =>
        //                                {
        //                                    try
        //                                    {
        //                                        OnPropertyChanged(nameof(MCUTemperature));
        //                                        OnPropertyChanged(nameof(MotorTemperature));
        //                                        OnPropertyChanged(nameof(BackgroundColor));
        //                                        OnPropertyChanged(nameof(BorderThickness));
        //                                        OnPropertyChanged(nameof(MotorPower));
        //                                        OnPropertyChanged(nameof(MotorSpeed));
        //                                        OnPropertyChanged(nameof(Fault));
        //                                        OnPropertyChanged(nameof(CurrentFault));
        //                                        OnPropertyChanged(nameof(McuState));
        //                                        SignalsConciseView.Refresh();
        //                                        TorqueViewModel?.Refresh();
        //                                    }
        //                                    catch (Exception ex)
        //                                    {
        //                                        Log.Error(ex, "Failed to update the UI");
        //                                    }
        //                                });
        //                                _lastRefreshSignalViewime = now1;
        //                            }
        //                        }



        //                    }
        //                }
        //                catch (Exception ex)
        //                {
        //                    Log.Error(ex, "Failed to parse the received response");
        //                }
        //            }

        //            return 0;
        //        });

        //        // The protocol stack and adpater has been already started successfully.
        //        break;

        //    } while (false);

        //    // Recovery if failed.
        //    if (0 != result)
        //    {
        //        await StopAsync();
        //    }
        //    return result;
        //}

        public EventHandler<bool>? Startupstatus;
        /// <summary>
        /// The method is used to start the protocol stack and listen on it.
        /// </summary>
        /// <returns></returns>
        public async Task<int> StartAsync()
        {
            int result = 0;
            if (AccumulatedLength > MaximumSignalLength)
            {
                MessageBox.Show($"The signal length exceeds {MaximumSignalLength} bytes, please check the signal configuration.", "Tip", MessageBoxButton.OK, MessageBoxImage.Warning);
                return -1;
            }
            // Restore all plots.
            // RestorePlots();

            do
            {
                _pduChannel = Channel.CreateBounded<Pdu>(
                    new BoundedChannelOptions(2000)
                    {
                        SingleReader = true,
                        SingleWriter = true,
                        FullMode = BoundedChannelFullMode.DropOldest
                    });
                // Try to open the uds service
                result = await _uds.StartAsync();
                DynService.setStarttime(HighResolutionTimer.Milliseconds);
                if (result != 0) break;
                Startupstatus?.Invoke(null, true);
                await Task.Delay(1000);
                // Try to switch to the extension session.
                int session = await GetMcuSession();
                if (session != 0x03)
                {
                    Service10 service10 = new Service10();
                    service10.Subfunc = Service10.EXTENDED_DIAG_SESSION;
                    var request = service10.BuildRequest();
                    var response = await _uds.Request(request);
                    if (response == null || (result = service10.ParseResponse(response)) != 0)
                    {
                        result = -1;
                        break;
                    }
                }

                // Don't need to check the result.
                //result = await ReadMcuInfo();

                if (IsControl)
                {
                    IsEditable = IsControl;

                    var success = await _securityService.CheckUnlockMCUAsync();
                    if (!success)
                    {
                        result = -1;
                        break;
                    }
                }

                //// Make the period reset 
                //await ResetPeriodDidAsync();

                //// Define the dynamic DID
                //result = await UpdatePeriodDidAsync();
                //if (result != 0) break;
                //// Reset the plot axes and data
                //ResetPlotAxesAndData();
                //// Create a cancel token source
                //_cts = new CancellationTokenSource();
                //IsStartMonitor = true;
                //// Create a new task to receive the periodic did reading.
                //_rxTask = Task.Run(async () =>
                //{


                //    #region
                //    //while (!_cts.IsCancellationRequested)
                //    //{
                //    //    // Try to read the periodic Pdu
                //    //    try
                //    //    {
                //    //        CancellationTokenSource timout = new CancellationTokenSource(40);
                //    //        Pdu? pdu = await _uds.ReceivePeriodicPduAsync(timout.Token);
                //    //        if (pdu != null)
                //    //        {
                //    //            // Update the signals.

                //    //            service2a.ParseResponse(pdu);
                //    //            TorqueViewModel?.SetMotorSpeedSignal(double.Parse(_motorSpeed.Text));
                //    //            TorqueViewModel?.SetMotorTemperatureSignal(double.Parse(_motorTemperature.Text));
                //    //            TorqueViewModel?.SetMcuTemperatureSignal(double.Parse(_mcuTemperature.Text));
                //    //            TorqueViewModel?.SetMotorStateSignal(_motorState.Text);
                //    //            TorqueViewModel?.SetIqSignal(double.Parse(_iq.Text));
                //    //            TorqueViewModel?.SetIdSignal(double.Parse(_id.Text));
                //    //            if (!_isPause)
                //    //            {
                //    //                var now = HighResolutionTimer.Milliseconds;
                //    //                if ((now - _lastRefreshTime) > RefreshIntervalMs)
                //    //                {
                //    //                    UpdateUIOnMainThread(() =>
                //    //                    {
                //    //                        try
                //    //                        {
                //    //                            if (pdu.Timestamp > CurrentPlotModel.DefaultXAxis.Maximum)
                //    //                            {
                //    //                                FluxWeakPlotModel.Axes[0].Maximum = CurrentPlotModel.Axes[0].Maximum = VoltagePlotModel.Axes[0].Maximum = AnglePlotModel.Axes[0].Maximum = SpeedPlotModel.Axes[0].Maximum =/* PowerPlotModel.Axes[0].Maximum = */pdu.Timestamp;
                //    //                                FluxWeakPlotModel.Axes[0].Minimum = CurrentPlotModel.Axes[0].Minimum = VoltagePlotModel.Axes[0].Minimum = AnglePlotModel.Axes[0].Minimum = SpeedPlotModel.Axes[0].Minimum =/* PowerPlotModel.Axes[0].Minimum = */pdu.Timestamp - CYCLE * POINTS;
                //    //                            }
                //    //                            CurrentPlotModel.InvalidatePlot(true);
                //    //                            VoltagePlotModel.InvalidatePlot(true);
                //    //                            AnglePlotModel.InvalidatePlot(true);
                //    //                            SpeedPlotModel.InvalidatePlot(true);
                //    //                            // PowerPlotModel.InvalidatePlot(false);
                //    //                            FluxWeakPlotModel.InvalidatePlot(true);
                //    //                        }
                //    //                        catch (Exception ex)
                //    //                        {
                //    //                            Log.Error(ex, "Failed to update the UI");
                //    //                        }
                //    //                        _lastRefreshTime = now;
                //    //                    });
                //    //                }
                //    //                var now1 = HighResolutionTimer.Milliseconds;
                //    //                if ((now1 - _lastRefreshSignalViewime) > RefreshSignalViewIntervalMs)
                //    //                {
                //    //                    UpdateUIOnMainThread(() =>
                //    //                    {
                //    //                        try
                //    //                        {
                //    //                            OnPropertyChanged(nameof(MCUTemperature));
                //    //                            OnPropertyChanged(nameof(MotorTemperature));
                //    //                            OnPropertyChanged(nameof(BackgroundColor));
                //    //                            OnPropertyChanged(nameof(BorderThickness));
                //    //                            OnPropertyChanged(nameof(MotorPower));
                //    //                            OnPropertyChanged(nameof(MotorSpeed));
                //    //                            OnPropertyChanged(nameof(Fault));
                //    //                            OnPropertyChanged(nameof(CurrentFault));
                //    //                            OnPropertyChanged(nameof(McuState));
                //    //                            SignalsConciseView.Refresh();
                //    //                            TorqueViewModel?.Refresh();
                //    //                        }
                //    //                        catch (Exception ex)
                //    //                        {
                //    //                            Log.Error(ex, "Failed to update the UI");
                //    //                        }
                //    //                    });
                //    //                    _lastRefreshSignalViewime = now1;
                //    //                }
                //    //            }



                //    //        }
                //    //    }
                //    //    catch (Exception ex)
                //    //    {
                //    //        Log.Error(ex, "Failed to parse the received response");
                //    //    }
                //    //}
                //    #endregion
                //    // 高频接收循环 → 只负责接收和入队
                //    while (!_cts.IsCancellationRequested)
                //    {
                //        try
                //        {
                //            Pdu? pdu = await _uds.ReceivePeriodicPduAsync(_cts.Token);
                //            if (pdu != null)
                //            {
                //                await _pduChannel.Writer.WriteAsync(pdu, _cts.Token);
                //            }
                //        }
                //        catch (OperationCanceledException) { }
                //        catch (Exception ex)
                //        {
                //            Log.Error(ex, "接收周期 PDU 失败");
                //        }
                //    }
                //    return 0;
                //});

                //Pdu LastPdu = new Pdu();
                //// 另起一个 Task 负责批量解析（替换原有解析逻辑）
                //_parseTask = Task.Run(async () =>
                //{
                //    // Create service2a to parse the periodic pdu.
                //    Service2a service2a = new Service2a();
                //    service2a.Ids = new byte[] { (byte)(DYNAMIC_DID & 0xFF) };
                //    service2a.ParsePayload = reader =>
                //    {
                //        if (service2a.Response != null)
                //        {
                //            // Read next source data identifier if it available.
                //            while (reader.BaseStream.Position < reader.BaseStream.Length)
                //            {
                //                dynamicDid.ParseResponse((int)service2a.Response.Timestamp, reader);
                //            }
                //        }

                //        return 0;
                //    };
                //    while (!_cts.IsCancellationRequested)
                //    {
                //        await foreach (var pdu in _pduChannel.Reader.ReadAllAsync(_cts.Token))
                //        {
                //            try
                //            {
                //                service2a.ParseResponse(pdu);
                //                lock (_lock)
                //                {
                //                    LastPdu = pdu;
                //                }
                //            }
                //            catch (Exception ex)
                //            {
                //                Log.Error(ex, "批量解析 PDU 失败");
                //            }

                //        }
                //    }
                //});

                //// 启动独立的 UI 刷新定时器任务
                //_uiRefreshTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(UiRefreshIntervalMs));
                //_uiRefreshTask = Task.Run(async () =>
                //{
                //    while (await _uiRefreshTimer.WaitForNextTickAsync(_cts.Token))
                //    {
                //        if (_isPause) continue;
                //        if (SelectedTabIndex != 0) continue;

                //        UpdateUIOnMainThread(() =>
                //        {
                //            try
                //            {
                //                Int64 Timestamp;
                //                lock (_lock)
                //                {
                //                    Timestamp = LastPdu.Timestamp;
                //                }
                //                // 使用最后接收到的时间戳（需在解析时记录）
                //                long now = HighResolutionTimer.Milliseconds;  // 只在此处调用一次
                //                if (Timestamp > CurrentPlotModel.DefaultXAxis.Maximum)
                //                {

                //                    double max = Timestamp;
                //                    double min = max - CYCLE * POINTS;

                //                    FluxWeakPlotModel.Axes[0].Maximum = max;
                //                    CurrentPlotModel.Axes[0].Maximum = max;
                //                    VoltagePlotModel.Axes[0].Maximum = max;
                //                    AnglePlotModel.Axes[0].Maximum = max;
                //                    SpeedPlotModel.Axes[0].Maximum = max;
                //                    FluxWeakPlotModel.Axes[0].Minimum = min;
                //                    CurrentPlotModel.Axes[0].Minimum = min;
                //                    VoltagePlotModel.Axes[0].Minimum = min;
                //                    AnglePlotModel.Axes[0].Minimum = min;
                //                    SpeedPlotModel.Axes[0].Minimum = min;

                //                }
                //                try
                //                {

                //                    if (_motorSpeed.Text != "N/A") TorqueViewModel?.SetMotorSpeedSignal(double.Parse(_motorSpeed.Text));
                //                    if (_motorTemperature.Text != "N/A") TorqueViewModel?.SetMotorTemperatureSignal(double.Parse(_motorTemperature.Text));
                //                    if (_mcuTemperature.Text != "N/A") TorqueViewModel?.SetMcuTemperatureSignal(double.Parse(_mcuTemperature.Text));
                //                    if (_motorState.Text != "N/A") TorqueViewModel?.SetMotorStateSignal(_motorState.Text);
                //                    if (_iq.Text != "N/A") TorqueViewModel?.SetIqSignal(double.Parse(_iq.Text));
                //                    if (_id.Text != "N/A") TorqueViewModel?.SetIdSignal(double.Parse(_id.Text));
                //                }
                //                catch
                //                {
                //                    Log.Debug("TorqueViewModel 设置信号失败");
                //                }
                //                CurrentPlotModel.InvalidatePlot(true);
                //                VoltagePlotModel.InvalidatePlot(true);
                //                AnglePlotModel.InvalidatePlot(true);
                //                SpeedPlotModel.InvalidatePlot(true);
                //                FluxWeakPlotModel.InvalidatePlot(true);

                //                OnPropertyChanged(nameof(MCUTemperature));
                //                OnPropertyChanged(nameof(MotorTemperature));
                //                OnPropertyChanged(nameof(BackgroundColor));
                //                OnPropertyChanged(nameof(BorderThickness));
                //                OnPropertyChanged(nameof(MotorPower));
                //                OnPropertyChanged(nameof(MotorSpeed));
                //                OnPropertyChanged(nameof(Fault));
                //                OnPropertyChanged(nameof(CurrentFault));
                //                OnPropertyChanged(nameof(McuState));

                //                SignalsConciseView.Refresh();
                //                TorqueViewModel?.Refresh();
                //            }
                //            catch (Exception ex)
                //            {
                //                Log.Error(ex, "UI 刷新失败");
                //            }
                //        });
                //    }
                //}, _cts.Token);


            } while (false);

            // Recovery if failed.
            if (0 != result)
            {
                await StopAsync();
            }

            return result;
        }
        // 在 MonitorViewModel 中添加私有方法
        private void UpdateUIOnMainThread(Action updateAction)
        {
            if (Application.Current != null)
            {
                var dispatcher = Application.Current.Dispatcher;
                if (!dispatcher.CheckAccess())
                {
                    dispatcher.Invoke(updateAction, DispatcherPriority.Render);  // 使用 Invoke 而非 BeginInvoke，确保同步执行
                }
                else
                {
                    updateAction();  // 已在线程中，直接执行
                }
            }
        }
        /// <summary>
        /// The method is used to stop the protocol stack and listening.
        /// </summary>
        /// <returns></returns>
        public async Task<int> StopAsync()
        {
            int result = 0;

            if (_uds.Running)
            {
                //// Reset the period 
                await ResetPeriodDidAsync();

                await _uds.StopAsync();
            }

            // Check the task if available or not.
            if (_rxTask != null)
            {
                // Stop the task
                _cts?.Cancel();

                result = await _rxTask;

                _rxTask = null;
            }

            IsStartMonitor = false;
            _pduChannel?.Writer.TryComplete();
            _pduChannel = null;
            Startupstatus?.Invoke(null, false);
            return result;
        }

        /// <summary>
        /// The method is used to stop the protocol stack and listening.
        /// </summary>
        /// <returns></returns>
        public async Task<int> StopNoReadAsync()
        {
            int result = 0;

            if (_uds.Running)
            {
                await _uds.StopAsync();
            }

            // Check the task if available or not.
            if (_rxTask != null)
            {
                // Stop the task
                _cts?.Cancel();

                result = await _rxTask;

                _rxTask = null;
            }

            IsStartMonitor = false;
            return result;
        }


        /// <summary>
        /// 新增辅助方法：重置轴范围并清空数据
        /// </summary>
        private void ResetPlotAxesAndData()
        {
            // 假设初始时间戳为 0；如需其他值，可调整
            double initialMaximum = -1500;
            double initialMinimum = initialMaximum + CYCLE * POINTS;

            // 重置所有模型的 X 轴范围
            CurrentPlotModel.Axes[0].Maximum = initialMaximum;
            VoltagePlotModel.Axes[0].Maximum = initialMaximum;
            AnglePlotModel.Axes[0].Maximum = initialMaximum;
            SpeedPlotModel.Axes[0].Maximum = initialMaximum;
            //PowerPlotModel.Axes[0].Maximum = initialMaximum;
            FluxWeakPlotModel.Axes[0].Maximum = initialMaximum;

            CurrentPlotModel.Axes[0].Minimum = initialMinimum;
            VoltagePlotModel.Axes[0].Minimum = initialMinimum;
            AnglePlotModel.Axes[0].Minimum = initialMinimum;
            SpeedPlotModel.Axes[0].Minimum = initialMinimum;
            //PowerPlotModel.Axes[0].Minimum = initialMinimum;
            FluxWeakPlotModel.Axes[0].Minimum = initialMinimum;

            ClearPlotData(CurrentPlotModel);
            ClearPlotData(VoltagePlotModel);
            ClearPlotData(AnglePlotModel);
            ClearPlotData(SpeedPlotModel);
            //ClearPlotData(PowerPlotModel);
            ClearPlotData(FluxWeakPlotModel);

            // 刷新所有图表视图
            CurrentPlotModel.InvalidatePlot(true);
            VoltagePlotModel.InvalidatePlot(true);
            AnglePlotModel.InvalidatePlot(true);
            SpeedPlotModel.InvalidatePlot(true);
            //PowerPlotModel.InvalidatePlot(true);
            FluxWeakPlotModel.InvalidatePlot(true);
        }
        /// <summary>
        ///  辅助方法：清空单个图表模型的数据
        /// </summary>
        /// <param name="plotModel"></param>
        private void ClearPlotData(PlotModel plotModel)
        {
            if (plotModel.Series != null)
            {
                foreach (var series in plotModel.Series)
                {
                    if (series is LineSeries lineSeries)
                    {
                        lineSeries.Points.Clear();
                    }
                    // 如有其他系列类型（如 ScatterSeries），可在此扩展
                }
            }
        }

        /// <summary>
        /// This method is used to reset the position of the signal in the list.
        /// </summary>
        /// <param name="sourceModel"></param>
        /// <param name="targetIndex"></param>
        public void MoveSignalItem(SignalViewModel sourceModel, int targetIndex)
        {
            // Check if the source model is null or empty
            if (_svms == null || _svms.Count == 0 || !_svms.Any(s => s.Id == sourceModel.Id)) return;

            // Check if the target index is valid
            var sourceIndex = _svms.ToList().IndexOf(_svms.First(s => s.Id == sourceModel.Id));
            if (sourceIndex == targetIndex) return;
            // 移除源项
            _svms.RemoveAt(sourceIndex);

            // 插入到目标位置
            if (targetIndex > sourceIndex)
                targetIndex--;  // 调整偏移
            _svms.Insert(targetIndex, sourceModel);
            // 重新分配 ShowIndex（从 1 开始，uint 类型）
            for (int i = 0; i < _svms.Count; i++)
            {
                _svms[i].ShowIndex = (uint)(i + 1);
            }
            SignalsConciseView.Refresh();
            SignalsView.Refresh();
        }
    }
}
