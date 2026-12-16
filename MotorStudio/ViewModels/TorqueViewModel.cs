using ControlzEx.Standard;
using Microsoft.Win32;
using MotorStudio.Services;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Legends;
using OxyPlot.Series;
using Serilog;
using Sumarte.Adapters.Models;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.MotorStudio.Services;
using Sumarte.Mvvm.Commands;
using Sumarte.Protocols;
using Sumarte.Protocols.Diag;
using Sumarte.Protocols.Transforms;
using Sumarte.Ultilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using static Sumarte.MotorStudio.ViewModels.TorqueViewModel;

namespace Sumarte.MotorStudio.ViewModels
{
    public class TorqueViewModel : ViewModel<TorqueModel>
    {

        public const UInt16 DID_I_QD_REF = 0x0714;

        public const UInt16 DID_I_QD = 0x0713;

        public const UInt16 RID_START_STOP_MOTOR = 0x0201;

        public const UInt16 RID_TORQUE_RAMP = 0x0204;

        /// <summary>
        /// 
        /// </summary>
        public Int64 TorqueTimestamp { get; set; }

        /// <summary>
        /// 
        /// </summary>
        public Int64 McuTempTimestamp { get; set; }

        /// <summary>
        /// 
        /// </summary>
        public Int64 MotorTempTimestamp { get; set; }

        /// <summary>
        /// 
        /// </summary>
        public Int64 SpeedTimestamp { get; set; }

        /// <summary>
        /// 
        /// </summary>
        public Int64 IqTimestamp { get; set; }

        /// <summary>
        /// 
        /// </summary>
        public Int64 IdTimestamp { get; set; }


        /// <summary>
        /// 
        /// </summary>
        private readonly McuSecurityService _securityService;

        /// <summary>
        /// 
        /// </summary>
        public string GeneratedCode
        {
            get => _generatedCode;
            set
            {
                if (_generatedCode != value)
                {
                    _generatedCode = value;
                    OnPropertyChanged(nameof(GeneratedCode));
                }
            }
        }
        /// <summary>
        /// 
        /// </summary>
        public PlotModel MtpaPlotModel { get; private set; }

        /// <summary>
        /// 
        /// </summary>
        public double Step
        {
            get => Model?.Step ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.Step = value;
                }
                OnModelChanged();
                OnPropertyChanged(nameof(Step));
            }
        }

        public int Degree
        {
            get => _degree;
            set
            {
                _degree = value;
                OnPropertyChanged(nameof(Degree));
            }
        }
        /// <summary>
        /// 
        /// </summary>
        public double IqMax
        {
            get => Model?.IqMax ?? 0;
            set
            {
                if (value > 0.0 && value <= 128.6)
                {
                    if (Model != null)
                    {
                        Model.IqMax = value;
                        if (IdMin < 0)
                        {
                            Model.ExpandBuffer();
                        }
                        OnModelChanged();
                    }
                }
                OnPropertyChanged(nameof(IqMax));
            }
        }
        /// <summary>
        /// 
        /// </summary>
        public double IdMin
        {
            get => Model?.IdMin ?? 0;
            set
            {
                if (value <= 0.0 && value >= -153.0)
                {
                    if (Model != null)
                    {
                        Model.IdMin = value;
                        if (IqMax > 0.0)
                        {
                            Model.ExpandBuffer();
                        }
                        OnModelChanged();
                    }
                }

                OnPropertyChanged(nameof(IdMin));
            }
        }
        /// <summary>
        /// 
        /// </summary>
        public double RefIq
        {
            get => Model?.RefIq ?? 0;
            set
            {
                if (Model != null && value >= 0.0)
                {
                    Model.RefIq = value;
                    OnModelChanged();
                }

                OnPropertyChanged(nameof(RefIq));
            }
        }
        /// <summary>
        /// 
        /// </summary>
        public double RefId
        {
            get => Model?.RefId ?? 0;
            set
            {
                if (Model != null && value <= 0.0)
                {
                    Model.RefId = value;
                    OnModelChanged();
                }

                OnPropertyChanged(nameof(RefId));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double StartRefIq
        {
            get => _startRefIq;
            set
            {
                if (value >= 0.0 && value < IqMax)
                {
                    _startRefIq = value;
                }
                OnPropertyChanged(nameof(StartRefIq));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double StartRefId
        {
            get => _startRefId;
            set
            {
                if (value <= 0.0 && value > IdMin)
                {
                    _startRefId = value;
                }
                OnPropertyChanged(nameof(StartRefId));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double EndRefIq
        {
            get => _endRefIq;
            set
            {
                if (value > 0.0 && value <= IqMax && value >= _startRefIq)
                {
                    _endRefIq = value;
                }
                OnPropertyChanged(nameof(EndRefIq));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double EndRefId
        {
            get => _endRefId;
            set
            {
                if (value < 0.0 && value >= IdMin && value <= _startRefId)
                {
                    _endRefId = value;
                }
                OnPropertyChanged(nameof(EndRefId));
            }
        }

        /// <summary>
        /// 扭矩容差
        /// </summary>
        public double Tolerance
        {
            get => Model?.Tolerance ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.Tolerance = value;
                    OnModelChanged();
                    OnPropertyChanged(nameof(Tolerance));
                }
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public int IqMaxIndex
        {
            get => Model?.IqMaxIndex ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.IqMaxIndex = value;
                    OnModelChanged();
                }
            }
        }
        public double Ke
        {
            get => Model?.Ke ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.Ke = value;
                    OnModelChanged();
                }
            }
        }
        public double Lq
        {
            get => Model?.Lq ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.Lq = value;
                    OnModelChanged();
                }
            }
        }
        public double Ld
        {
            get => Model?.Ld ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.Ld = value;
                    OnModelChanged();
                }
            }
        }
        public double Pid_Lq
        {
            get => _pidLq;
            set
            {

                _pidLq = value;
                OnPropertyChanged(nameof(Pid_Lq));
            }
        }
        public double Pid_Ld
        {
            get => _pidLd;
            set
            {

                _pidLd = value;
                OnPropertyChanged(nameof(Pid_Ld));
            }
        }
        public double Pid_Rs
        {
            get => _pidRs;
            set
            {

                _pidRs = value;
                OnPropertyChanged(nameof(Pid_Rs));
            }
        }
        public UInt16 Pid_BUS_VOLTAGE_V
        {
            get => _pid_BUS_VOLTAGE_V;
            set
            {

                _pid_BUS_VOLTAGE_V = value;
                OnPropertyChanged(nameof(Pid_BUS_VOLTAGE_V));
            }
        }
        public double Pid_REFERENCE_VOLTAGE
        {
            get => _pid_REFERENCE_VOLTAGE;
            set
            {

                _pid_REFERENCE_VOLTAGE = value;
                OnPropertyChanged(nameof(Pid_REFERENCE_VOLTAGE));
            }
        }
        public double Pid_AMPLIFICATION_GAIN
        {
            get => _pid_AMPLIFICATION_GAIN;
            set
            {

                _pid_AMPLIFICATION_GAIN = value;
                OnPropertyChanged(nameof(Pid_AMPLIFICATION_GAIN));
            }
        }
        public Byte Pid_KPDP2_SPEED
        {
            get => _pid_KPDP2_SPEED;
            set
            {

                _pid_KPDP2_SPEED = value;
                OnPropertyChanged(nameof(Pid_KPDP2_SPEED));
            }
        }
        public Byte Pid_KIDP2_SPEED
        {
            get => _pid_KIDP2_SPEED;
            set
            {

                _pid_KIDP2_SPEED = value;
                OnPropertyChanged(nameof(Pid_KIDP2_SPEED));
            }
        }
        public Byte Pid_KPDP2_CURRENT
        {
            get => _pid_KPDP2_CURRENT;
            set
            {

                _pid_KPDP2_CURRENT = value;
                OnPropertyChanged(nameof(Pid_KPDP2_CURRENT));
            }
        }
        public Byte Pid_KIDP2_CURRENT
        {
            get => _pid_KIDP2_CURRENT;
            set
            {

                _pid_KIDP2_CURRENT = value;
                OnPropertyChanged(nameof(Pid_KIDP2_CURRENT));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public int IdMaxIndex
        {
            get => Model?.IdMaxIndex ?? 0;
            set
            {
                if (Model != null)
                {
                    Model.IdMaxIndex = value;
                    OnModelChanged();
                }
            }
        }
        /// <summary>
        /// 
        /// </summary>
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
        /// 
        /// </summary>
        public double MotorSpeed
        {
            get => _motorSpeed;
            set
            {
                _motorSpeed = value;
                OnPropertyChanged(nameof(MotorSpeed));
            }
        }
        /// <summary>
        /// 
        /// </summary>
        public double SpeedRange
        {
            get => _speedRange;
            set
            {
                _speedRange = value;
                OnPropertyChanged(nameof(SpeedRange));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double Torque
        {
            get => _torque;
            set
            {
                _torque = value;
                OnPropertyChanged(nameof(Torque));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double _iq { get; set; } = 0.0;

        /// <summary>
        /// 
        /// </summary>
        public double Iq
        {
            get => _iq;
            set
            {
                _iq = value;
                OnPropertyChanged(nameof(Iq));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double _id { get; set; } = 0.0;

        /// <summary>
        /// 
        /// </summary>
        public double Id
        {
            get => _id;
            set
            {
                _id = value;
                OnPropertyChanged(nameof(Id));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double realTimeMotorSpeed
        {
            get => _realTimeMotorSpeed;
            set
            {
                _realTimeMotorSpeed = value;
                OnPropertyChanged(nameof(realTimeMotorSpeed));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double realTimeMotorTemperature
        {
            get => _realTimeMotorTemperature;
            set
            {
                _realTimeMotorTemperature = value;
                OnPropertyChanged(nameof(realTimeMotorTemperature));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public double realTimeMcuTemperature
        {
            get => _realTimeMcuTemperature;
            set
            {
                _realTimeMcuTemperature = value;
                OnPropertyChanged(nameof(realTimeMcuTemperature));
            }
        }

        public string realMotorState = string.Empty;
        /// <summary>
        /// 
        /// </summary>
        public float TorqueProcess
        {
            get => _torqueProcess;
            set
            {
                _torqueProcess = value;
                OnPropertyChanged(nameof(TorqueProcess));
            }
        }

        public double StartMergeRefIq
        {
            get => _startmergeRefIq;
            set
            {
                if (value >= 0.0)
                {
                    _startmergeRefIq = value;
                    OnPropertyChanged(nameof(StartMergeRefIq));
                }
            }
        }

        public double EndMergeRefIq
        {
            get => _endmergeRefId;
            set
            {
                if (value >= 0.0)
                {
                    _endmergeRefId = value;
                }
                OnPropertyChanged(nameof(EndMergeRefIq));
            }
        }

        public double StartMergeRefId
        {
            get => _startmergeRefId;
            set
            {
                if (value <= 0.0)
                {
                    _startmergeRefId = value;
                }
                OnPropertyChanged(nameof(StartMergeRefId));
            }
        }

        public double EndMergeRefId
        {
            get => _endmergeRefIq;
            set
            {
                if (value <= 0.0)
                {
                    _endmergeRefIq = value;
                }
                OnPropertyChanged(nameof(EndMergeRefId));
            }
        }


        private  double ADC_REFERENCE_VOLTAGE = 3.3;

        public float RShunt { get; set; } = 0.0084f;

        public float Aop { get; set; } = 0.662f;

        private double AMPLIFICATION_GAIN = (0.00183);

        /// <summary>
        /// Monitor model copied from the loaded XML configuration, so current
        /// sample resistance / amplifier gain are used for encode/decode.
        /// </summary>
        private MonitorModel? _monitorModel;

        /// <summary>
        /// Attach the loaded <see cref="MonitorModel"/>; null falls back to defaults.
        /// </summary>
        public void SetMonitorModel(MonitorModel? monitor)
        {
            _monitorModel = monitor;
            if (monitor != null)
            {
                RShunt = monitor.RShunt;
                Aop = monitor.Aop;
                ADC_REFERENCE_VOLTAGE = monitor.AdcRefVolt;
            }
        }

        /// <summary>
        /// Get the affine transform for the requested unit from the loaded monitor.
        /// </summary>
        private Affine? GetAffine(string unit)
        {
            return _monitorModel?.FindAffineByUnit(unit);
        }

        private Int16 step = 10;

       private   UInt16 CURRENT_CONV_FACTOR
        {
            get
            {
                return (UInt16)((65536.0 * RShunt * AMPLIFICATION_GAIN) / ADC_REFERENCE_VOLTAGE);
            }
        }

        private OxyColor[] colorList = new[]
        {
            OxyColors.Red, OxyColors.Orange, OxyColors.Yellow, OxyColors.GreenYellow,
            OxyColors.LimeGreen, OxyColors.Cyan, OxyColors.DodgerBlue, OxyColors.Blue,
            OxyColors.Violet, OxyColors.Magenta, OxyColors.DeepPink, OxyColors.Crimson,
            OxyColors.Chocolate, OxyColors.Gold, OxyColors.LightSeaGreen, OxyColors.RoyalBlue,
            OxyColors.Indigo, OxyColors.Plum, OxyColors.Tomato, OxyColors.MediumSpringGreen
        };

        private List<double[]> Equation = new List<double[]>();
        private List<double[]> Equation1 = new List<double[]>();

        private readonly IProgress<float> _progress;

        //private SignalViewModel? MotorSpeedSignal;
        //private SignalViewModel? McuTemperatureSignal;
        //private SignalViewModel? MotorTemperatureSignal;

        public async Task<bool> IsStop()
        {
            int result = 0;

            if (_cts?.IsCancellationRequested ?? true)
            {
                await MotoStop();

                result = -1;
            }

            Int64 now = HighResolutionTimer.Milliseconds;
            if (result == 0 && (now - TorqueTimestamp > 300))
            {
                await Task.Delay(500);

                now = HighResolutionTimer.Milliseconds;
                if (now - TorqueTimestamp >= 300)
                {
                    await MotoStop();

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show("Detected abnormal torque data timeout");
                    });
                    result = -1;
                }
            }
            if (result == 0 && (now - SpeedTimestamp > 300))
            {
                await Task.Delay(500);

                now = HighResolutionTimer.Milliseconds;
                if (now - SpeedTimestamp >= 300)
                {
                    await MotoStop();

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show("Detected abnormal timeout of speed data");
                    });
                    result = -1;
                }
            }
            if (result == 0 && (now - MotorTempTimestamp > 1000))
            {
                await MotoStop();

                Application.Current.Dispatcher.Invoke(() =>
                {
                    MessageBox.Show("Detected abnormal timeout of motor temperature data");
                });
                result = -1;
            }
            if (result == 0 && (now - McuTempTimestamp > 1000))
            {
                await MotoStop();

                Application.Current.Dispatcher.Invoke(() =>
                {
                    MessageBox.Show("Detected MCU temperature timeout exception");
                });
                result = -1;

            }
            if (result == 0 && (now - IqTimestamp > 300))
            {
                await Task.Delay(500);

                now = HighResolutionTimer.Milliseconds;
                if (now - IqTimestamp >= 300)
                {
                    await MotoStop();

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show("Detected Iq timeout exception");
                    });
                    result = -1;
                }

            }
            if (result == 0 && (now - IdTimestamp > 300))
            {
                await Task.Delay(500);

                now = HighResolutionTimer.Milliseconds;
                if (now - IdTimestamp >= 300)
                {
                    await MotoStop();

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show("Detected Id timeout exception");
                    });
                    result = -1;
                }

            }
            if (result == -1)
            {
                if (_cts != null) _cts.Cancel();
                _cts = null;

                OnPropertyChanged(nameof(StartCommand));
            }

            return result == -1;
        }

        public async Task<bool> MotorIsRun()
        {
            if (realMotorState == "RUN")
            {
                return true;
            }
            else
            {
                await MotoStop();

                Application.Current.Dispatcher.Invoke(() =>
                {
                    MessageBox.Show("Motor is not Run");
                });

                return false;
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public ICommand SaveFileCommand => new AsyncCommand(async sender =>
        {
            if (string.IsNullOrEmpty(FilePath))
            {
                var dlg = new SaveFileDialog
                {
                    Title = "请选择保存文件路径",
                    Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*",
                    DefaultExt = ".csv",
                    FileName = $"MAP_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
                    OverwritePrompt = true,
                    AddExtension = true
                };

                bool? result = dlg.ShowDialog();
                if (result != true)
                    return;

                FilePath = dlg.FileName;
            }

            bool ok = Model?.Save(FilePath) ?? false;

            MessageBox.Show(ok ? "保存成功" : "保存失败");
        });
        /// <summary>
        /// 
        /// </summary>
        public ICommand CalculateCurrentPIDCommand => new AsyncCommand(async sender =>
        {
            GeneratedCode = string.Empty;
            try
            {
                GeneratedCode = CalculateCurrentPID(Pid_BUS_VOLTAGE_V, Pid_REFERENCE_VOLTAGE, Pid_AMPLIFICATION_GAIN, RShunt, Pid_NOMINAL_SPEED_RPM, Pid_Rs, Pid_Lq, Pid_Ld, Pid_PWM_FREQUENCY, PowerLevel, InertiaMomentSel, Pid_KPDP2_SPEED, Pid_KIDP2_SPEED, Pid_KPDP2_CURRENT, Pid_KIDP2_CURRENT);

            }catch(Exception ex)
            {
                GeneratedCode = ex.Message;
            }
        });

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

            bool ok = await Task.Run(() =>
            {
                return Model?.Parse(FilePath) ?? false;
            });

            OnPropertyChanged(nameof(IqMax));
            OnPropertyChanged(nameof(IdMin));
            OnPropertyChanged(nameof(RefIq));
            OnPropertyChanged(nameof(RefId));
            OnPropertyChanged(nameof(Step));

            EndRefIq = IqMax;
            EndRefId = IdMin;
            OnPropertyChanged(nameof(EndRefIq));
            OnPropertyChanged(nameof(EndRefId));

            MessageBox.Show(ok ? "打开成功" : "打开失败");
        });

        /// <summary>
        /// 
        /// </summary>
        public ICommand ExportFileCommand => new AsyncCommand(async sender =>
        {
            var dlg = new SaveFileDialog
            {
                Title = "请选择保存文件路径",
                Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*",
                DefaultExt = ".csv",
                FileName = $"MTPA_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
                OverwritePrompt = true,
                AddExtension = true
            };

            bool? result = dlg.ShowDialog();
            if (result != true)
                return;

            FilePath = dlg.FileName;

            bool ok = await Task.Run(() =>
            {
                return Model?.Export(FilePath) ?? false;
            });

            MessageBox.Show(ok ? "导出成功" : "导出失败");
        });

        /// <summary>
        /// 
        /// </summary>
        private CancellationTokenSource? _cts;

        /// <summary>
        /// 
        /// </summary>
        public ICommand StartCommand => new AsyncCommand(async sender =>
        {
            Int64 timestamp;

            // 防止重复点击
            if (_cts != null) return;
            if (Model == null || Model.TorqueMaps == null || Model.Torque == null) return;

            _cts = new CancellationTokenSource();

            _ = Task.Run(async () =>
            {
                //启动uds
                if (!_uds.Running)
                {
                    await _uds.StartAsync();
                }

                try
                {
                    TorqueProcess = 0f; // 重置进度
                    int iqx = 1;
                    int idx = 0;

                    var totalSteps = (float)(IdMaxIndex * IqMaxIndex);
                    float currentStep = 0.0f;

                    RefIq = RefIq < StartRefIq ? StartRefIq : RefIq;
                    RefId = RefId > StartRefId ? StartRefId : RefId;
                    int minIdx = (int)(-StartRefId / Step);
                    int maxIqx = (int)Math.Ceiling(EndRefIq / Step) + 1;
                    int maxIdx = (int)Math.Ceiling(-EndRefId / Step) + 1;

                    iqx = (int)(RefIq / Step);
                    idx = (int)(-RefId / Step);
                    if (iqx <= 0)
                    {
                        iqx = 1;
                    }
                    if (idx >= maxIdx || idx < minIdx)
                    {
                        idx = (iqx % 2 != 0 ? minIdx : maxIdx - 1);
                    }
                    RefIq = iqx * Step;
                    RefId = -idx * Step;

                    if (!await MotorStart())
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            MessageBox.Show("Failed to start motor");
                        });

                        return;
                    }
                    await Task.Delay(1500);

                    if (await IsStop() || !(await MotorIsRun()))
                    {
                        return;
                    }

                    Log.Debug($"Start, iqx: {iqx} idx: {idx}");
                    currentStep = (iqx - 1) * IdMaxIndex + idx;
                    _progress.Report(((float)currentStep / (float)totalSteps) * 100f);

                    for (; iqx < maxIqx; iqx++)
                    {
                        double refIq = iqx * Step;

                        RefIq = refIq;  // 更新 UI（通过属性通知）

                        if (idx >= maxIdx || idx < minIdx)
                        {
                            idx = (iqx % 2 != 0 ? minIdx : maxIdx - 1);
                        }
                        currentStep += minIdx;

                        while (true)
                        {
                            if (iqx % 2 != 0)
                            {
                                if (idx >= maxIdx)
                                    break;
                            }
                            else
                            {
                                if (idx < minIdx)
                                    break;
                            }

                            if (await IsStop() || !(await MotorIsRun()))
                            {
                                return;
                            }

                            double refId = -idx * Step;
                            RefId = refId;

                            Log.Debug($"iqx: {iqx} idx: {idx} RefIq: {refIq} RefId: {refId}");

                            if (realTimeMcuTemperature >= 78.0 || realTimeMotorTemperature >= 87.0)
                            {
                                while (true)
                                {
                                    if (await IsStop())
                                    {
                                        return;
                                    }

                                    if (await MotoStop())
                                    {
                                        break;
                                    }
                                }

                                while (true)
                                {
                                    if (await IsStop())
                                    {
                                        return;
                                    }

                                    if (realTimeMcuTemperature <= 45.0 && realTimeMotorTemperature <= 50.0)
                                    {
                                        if (await MotorStart())
                                        {
                                            await Task.Delay(1500);

                                            break;
                                        }
                                    }

                                    await Task.Delay(1000);

                                    Log.Information("Over Temperature");
                                }
                            }

                            if (!await SetMTPAZValue(refId, refIq))
                            {
                                if (_cts != null) _cts.Cancel();
                                _cts = null;
                                await MotoStop();

                                OnPropertyChanged(nameof(StartCommand));

                                Application.Current.Dispatcher.Invoke(() =>
                                {
                                    MessageBox.Show("Failed to set iq and id");
                                });
                                return;
                            }

                            Int64 time;
                            timestamp = HighResolutionTimer.Milliseconds;
                            time = timestamp;
                            do
                            {
                                if (await IsStop() || !(await MotorIsRun()))
                                {
                                    return;
                                }

                                if (Math.Abs(realTimeMotorSpeed) < (MotorSpeed - SpeedRange) || Math.Abs(realTimeMotorSpeed) > (MotorSpeed + SpeedRange))
                                {
                                    time = HighResolutionTimer.Milliseconds;
                                }

                                if (HighResolutionTimer.Milliseconds - timestamp > 30 * 1000)
                                {
                                    if (_cts != null) _cts.Cancel();
                                    _cts = null;
                                    await MotoStop();

                                    OnPropertyChanged(nameof(StartCommand));

                                    Application.Current.Dispatcher.Invoke(() =>
                                    {
                                        MessageBox.Show("Large speed fluctuations");
                                    });
                                    return;
                                }
                                //Log.Debug($"Iq: {Iq} Id: {Id} Torque: {Torque}");
                                //await Task.Delay(100);

                                await Task.Delay(40);
                            }
                            while (HighResolutionTimer.Milliseconds - time <= 1600);

                            if (await IsStop() || !(await MotorIsRun()))
                            {
                                return;
                            }

                            Log.Debug($"Iq: {Iq} Id: {Id} Torque: {Torque}");

                            Model.Torque[idx][iqx] = Torque;
                            Model.TorqueMaps[idx * IqMaxIndex + iqx].RefIq = refIq;
                            Model.TorqueMaps[idx * IqMaxIndex + iqx].RefId = refId;
                            Model.TorqueMaps[idx * IqMaxIndex + iqx].Iq = Iq;
                            Model.TorqueMaps[idx * IqMaxIndex + iqx].Id = Id;
                            Model.TorqueMaps[idx * IqMaxIndex + iqx].Torque = Torque;

                            currentStep++;
                            Log.Debug($"Step {currentStep} of {totalSteps}");
                            var progress = ((float)currentStep / (float)totalSteps) * 100f;
                            _progress.Report(progress);

                            idx = (iqx % 2 != 0 ? idx + 1 : idx - 1);
                        }
                    }

                    //_progress.Report(100f);

                    await MotoStop();

                    RefIq = 0;
                    RefId = 0;

                    // 执行完成后自动保存（如果有路径）
                    //if (!string.IsNullOrEmpty(FilePath))
                    //{
                    //    bool saved = await Task.Run(() => Model?.Save(FilePath) ?? false);
                    //    Application.Current.Dispatcher.Invoke(() =>
                    //    {
                    //        MessageBox.Show(saved ? "Saved successfully" : "Save failed");
                    //    });
                    //}

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show("operation completed");
                    });
                }
                catch (OperationCanceledException)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show("Operation canceled");
                    });
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.ToString());
                    Console.WriteLine(ex.StackTrace);

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show("An error occurred: " + ex.Message);
                    });
                }
                finally
                {
                    _cts?.Dispose();
                    _cts = null;
                    OnPropertyChanged(nameof(StartCommand));

                    // TorqueProcess = 0f;
                }
            });
        }, sender => _cts == null);

        /// <summary>
        /// 
        /// </summary>
        public ICommand StopCommand => new SyncCommand(sender =>
        {
            _cts?.Cancel();
            _cts = null;
            //Model?.Save(FilePath);
            OnPropertyChanged(nameof(StartCommand));
        });


        public ICommand TorqueDrawCommand => new SyncCommand(sender =>
        {
            _ = Task.Run(() =>
            {
                UpdateMtpaCurve();
            });
        });

        public ICommand ExitCommand => new SyncCommand(sender =>
        {
            MessageBoxResult result = MessageBox.Show("Are you sure you want to exit? Please remember to save your data before exiting!", "Exit", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                StopCommand.Execute(sender);
                CloseWindow?.Invoke();
            }

        });

        /// <summary>
        /// 
        /// </summary>
        public ICommand MergeCommand => new AsyncCommand(async sender =>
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

            bool ok = await Task.Run(() =>
            {
                return Model?.Merge(dlg.FileName, StartMergeRefIq, EndMergeRefIq, StartMergeRefId, EndMergeRefId) ?? false;
            });

            if (ok)
            {
                FilePath = "";
                MessageBox.Show("合并成功");
            }
            else
            {
                MessageBox.Show("合并失败");
            }
        });

        public UInt16 Pid_PWM_FREQUENCY
        {
            get => _pwm_frequency;
            set
            {
                _pwm_frequency = value;
                OnPropertyChanged(nameof(Pid_PWM_FREQUENCY));
            }
        }

        public UInt16 Pid_NOMINAL_SPEED_RPM
        {
            get => _nominal_speed_rpm;
            set
            {
                _nominal_speed_rpm = value;
                OnPropertyChanged(nameof(Pid_NOMINAL_SPEED_RPM));
            }
        }

        /// <summary>
        /// The command is used to start a speed ramp.
        /// </summary>
        private async Task<bool> TorqueRamp()
        {
            if (_uds == null) return false;
            var success = await _securityService.UnlockMCUNoPopAsync();
            if (success)
            {
                Affine? affine = GetAffine("A");

                if (affine != null)
                {
                    Service31 service31 = new Service31();
                    service31.Subfunc = Service31.START_ROUTINE;
                    service31.Id = RID_TORQUE_RAMP;
                    service31.BuildPayload = writer =>
                    {
                        Int16 targetTorque = (Int16)affine.Inverse(0.5);
                        writer.Write(Service31.SwapS16(targetTorque));
                        writer.Write(Service31.Swap16(700));

                        return 0;
                    };

                    Pdu? repsonse = await _uds.Request(service31.BuildRequest());
                    if (repsonse != null && service31.ParseResponse(repsonse) == 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="id"></param>
        /// <param name="iq"></param>
        /// <returns></returns>
        private async Task<bool> SetMTPAZValue(double id, double iq)
        {
            if (_uds == null) return false;
            for (int i = 0; i < 6; i++)
            {
                var success = await _securityService.UnlockMCUNoPopAsync();
                if (success)
                {
                    Affine? affine = GetAffine("A");
                    if (affine != null)
                    {
                        Service2e service2e = new Service2e();
                        service2e.Id = DID_I_QD_REF;
                        service2e.BuildPayload = writer =>
                        {
                            //TODO 等待接口实现后完成后续操作
                            Int16 idtargetTorque = (Int16)affine.Inverse(id);
                            Int16 iqtargetTorque = (Int16)affine.Inverse(iq);

                            writer.Write(Service2e.SwapS16(iqtargetTorque));
                            writer.Write(Service2e.SwapS16(idtargetTorque));
                            return 0;
                        };
                        Pdu? response = await _uds.Request(service2e.BuildRequest());
                        if (response != null && (service2e.ParseResponse(response) == 0))
                            return true;
                    }
                }

                await Task.Delay(2000);
            }

            return false;
        }

        public async Task<bool> MotorStart()
        {
            int iq = 0;
            int id = 0;

            if (!(await TorqueRamp()))
            {
                return false;
            }

            await Task.Delay(50);

            if (await IsSwitchSessionNeeded() != 0)
            {
                return false;
            }
            // Set MCU control mode and parameters first.
            Service31 service31 = new Service31();
            service31.Subfunc = Service31.START_ROUTINE;

            // Start the motor.
            service31.Id = RID_START_STOP_MOTOR;
            service31.BuildPayload = null;
            Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
            if (repsonse == null || service31.ParseResponse(repsonse) != 0)
            {
                return false;
            }

            await Task.Delay(1000);
            while (iq < (int)RefIq || id > (int)RefId)
            {
                if (await IsStop() || !(await MotorIsRun()))
                {
                    return true;
                }

                iq = (iq >= (int)RefIq - 25 ? (int)RefIq : iq + 25);
                id = (id <= (int)RefId + 25 ? (int)RefId : id - 25);
                await SetMTPAZValue(id, iq);
                await Task.Delay(500);
            }

            return true;
        }

        public async Task<bool> MotoStop()
        {
            int iq = 0;
            int id = 0;

            if (realMotorState != "RUN")
            {
                return true;
            }

            iq = (int)RefIq;
            id = (int)RefId;
            while (iq > 0 || id < 0)
            {
                iq = (iq > 20 ? iq - 20 : 0);
                id = (id < -20 ? id + 20 : 0);
                await SetMTPAZValue(id, iq);
                await Task.Delay(200);
            }

            if (await IsSwitchSessionNeeded() != 0)
            {
                return false;
            }
            Service31 service31 = new Service31();
            service31.Subfunc = Service31.STOP_ROUTINE;
            service31.Id = RID_START_STOP_MOTOR;
            Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
            if (repsonse == null || service31.ParseResponse(repsonse) != 0)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// UDS extended session switch + authentication
        /// </summary>
        /// <returns>0=Success; -1=Connection failed; Other=Command failed</returns>
        public async Task<int> IsSwitchSessionNeeded()
        {
            int result = 0;
            do
            {
                if (!_uds.Running)
                {
                    result = -1;
                    //Application.Current.Dispatcher.Invoke(() =>
                    //{
                    //    MessageBox.Show($"Connection failed.", "Tip", MessageBoxButton.OK, MessageBoxImage.Warning);
                    //});
                    break;
                }
                //Get MCU diagnostic level via UDS 22 service
                var success = await _securityService.UnlockMCUNoPopAsync();
                if (!success)
                {
                    result = -1;
                }
                break;
            } while (false);

            if (result != 0)
            {
                //Application.Current.Dispatcher.Invoke(() =>
                //{
                //    MessageBox.Show($"Routines command failed.", "Tip", MessageBoxButton.OK, MessageBoxImage.Warning);
                //});
            }
            return result;
        }
        /// <summary>
        /// 
        /// </summary>
        private DynService dynService;
        private UdsService _uds;
        private string _filePath = string.Empty;
        private double _motorSpeed = 1000;
        private double _speedRange = 5;
        private double _torque = 0;
        private double _realTimeMotorSpeed = 0;
        //private PidViewModel _pidViewModel;

        private Int64[] _torques = new Int64[10];
        private int _torquesIndex = 0;
        private double[] _iqs = new double[10];
        private int _iqsIndex = 0;
        private double[] _ids = new double[10];
        private int _idsIndex = 0;

        private float _torqueProcess = 0;
        private double _realTimeMcuTemperature = 0;
        private double _realTimeMotorTemperature = 0;
        private string _generatedCode = string.Empty;
        public Action? CloseWindow;
        private double _startRefId = 0.0;
        private double _startRefIq = 0.0;
        private double _endRefId = 0.0;
        private double _endRefIq = 0.0;
        private double _startmergeRefId = 0.0;
        private double _endmergeRefIq = 0.0;
        private double _startmergeRefIq = 0.0;
        private double _endmergeRefId = 0.0;
        private int _degree = 7;

        /// <summary>
        /// 
        /// </summary>
        /// <param name="dynService"></param>
        /// <param name="uds"></param>
        /// <param name="pidViewModel"></param>
        public TorqueViewModel(DynService dynService, UdsService uds, PidViewModel pidViewModel)
        {
            _progress = new Progress<float>(value => Application.Current.Dispatcher.Invoke(() => TorqueProcess = value));
            this.dynService = dynService;
            _uds = uds;
            _securityService = new McuSecurityService(_uds);
            this.dynService.PropertyChanged += DynService_PropertyChanged;
            Model = new TorqueModel();
            //_pidViewModel = pidViewModel;
            MtpaPlotModel = new PlotModel();
            InitializeMtpaPlotModel();

            StartRefIq = Step;
            EndRefIq = IqMax;
            EndRefId = IdMin;

            PowerLevelItems = Enum.GetValues(typeof(MotorPowerLevel))
            .Cast<MotorPowerLevel>()
            .Select(e => new PowerLevelItem
            {
                DisplayName = e.ToString(),  // 显示更友好的名称
                Value = e
            })
            .ToList()
            .AsReadOnly();

            InertiaMomentSelectItems = Enum.GetValues(typeof(InertiaMomentSelect))
            .Cast<InertiaMomentSelect>()
            .Select(e => new InertiaMomentSelectItem
            {
                DisplayName = e.ToString(),  // 显示更友好的名称
                Value = e
            })
            .ToList()
            .AsReadOnly();

        }
        private void InitializeMtpaPlotModel()
        {
            MtpaPlotModel.Title = "MTPA 轨迹曲线 (Id → Iq)";
            MtpaPlotModel.Background = OxyColors.White;
            MtpaPlotModel.PlotAreaBorderColor = OxyColors.LightGray;

            // X轴：Id (A) —— 通常为负值，向左延伸
            var idAxis = new LinearAxis
            {
                Position = AxisPosition.Bottom,
                Title = "Id (A)",
                MajorGridlineStyle = LineStyle.Dot,
                MinorGridlineStyle = LineStyle.Dot,
                MajorGridlineColor = OxyColors.LightGray,
                MinimumPadding = 0.1,
                MaximumPadding = 0.1
            };
            MtpaPlotModel.Axes.Add(idAxis);

            // Y轴：Iq (A) —— 正值，向上延伸
            var iqAxis = new LinearAxis
            {
                Position = AxisPosition.Left,
                Title = "Iq (A)",
                MajorGridlineStyle = LineStyle.Dot,
                MinorGridlineStyle = LineStyle.Dot,
                MajorGridlineColor = OxyColors.LightGray,
                Minimum = 0,
                MaximumPadding = 0.1
            };
            MtpaPlotModel.Axes.Add(iqAxis);



            // 添加一个空的 LineSeries，后续动态更新
            var mtpaSeries = new LineSeries
            {
                Title = "MTPA 轨迹",
                Color = OxyColors.Blue,
                StrokeThickness = 3,
                MarkerType = MarkerType.None,           // 初始化时就关闭
                MarkerSize = 0,                         // 尺寸为 0
                MarkerStroke = OxyColors.Transparent,
                MarkerFill = OxyColors.Transparent
            };
            MtpaPlotModel.Series.Add(mtpaSeries);
        }

        /// <summary>
        /// 更新 MTPA 轨迹曲线（X = Id，Y = Iq）
        /// </summary>
        //private void UpdateMtpaCurve()
        //{
        //    if (Model == null || MtpaPlotModel.Series.Count == 0)
        //            return;

        //    var mtpaList = Model.GetMTPA();
        //    if (mtpaList == null || mtpaList.Count == 0)
        //    {
        //        MtpaPlotModel.Subtitle = "暂无有效 MTPA 数据";
        //        MtpaPlotModel.InvalidatePlot(true);
        //        return;
        //    }

        //    var mtpaSeries = MtpaPlotModel.Series[0] as LineSeries;
        //    if (mtpaSeries == null) return;

        //    mtpaSeries.Points.Clear();

        //    // 关键修改：X = Id，Y = Iq
        //    foreach (var mtpa in mtpaList)
        //    {
        //        mtpaSeries.Points.Add(new DataPoint(mtpa.id, mtpa.iq)); // 注意顺序：(X=Id, Y=Iq)
        //    }

        //    // 标记样式
        //    // ========== 关键：彻底关闭所有标记 ==========
        //    mtpaSeries.MarkerType = MarkerType.None;          // 不显示任何标记形状
        //    mtpaSeries.MarkerSize = 0;                         // 标记尺寸为 0（双保险）
        //    mtpaSeries.MarkerStroke = OxyColors.Transparent; // 标记边框透明
        //    mtpaSeries.MarkerFill = OxyColors.Transparent;    // 标记填充透明
        //    // ============================================

        //    // 更新标题
        //    MtpaPlotModel.Title = $"MTPA 轨迹曲线 (共 {mtpaList.Count} 个点)";
        //    MtpaPlotModel.Subtitle = $"最大扭矩: {mtpaList.Max(p => p.torgue):F2} Nm";

        //    // 动态调整坐标轴范围
        //    if (mtpaSeries.Points.Count > 0)
        //    {
        //        double idMin = mtpaSeries.Points.Min(p => p.X);
        //        double idMax = mtpaSeries.Points.Max(p => p.X);
        //        double iqMin = mtpaSeries.Points.Min(p => p.Y);
        //        double iqMax = mtpaSeries.Points.Max(p => p.Y);

        //        var idAxis = MtpaPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
        //        var iqAxis = MtpaPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Left);

        //        if (idAxis != null)
        //        {
        //            // Id 通常为负值，留出适当裕度
        //            idAxis.Minimum = idMin * (idMin < 0 ? 1.15 : 0.9);  // 负方向放大
        //            idAxis.Maximum = idMax < 0 ? 0 : idMax * 1;
        //        }

        //        if (iqAxis != null)
        //        {
        //            iqAxis.Minimum = 0;
        //            iqAxis.Maximum = iqMax * 1.1;
        //        }
        //    }

        //    MtpaPlotModel.InvalidatePlot(true);

        //    // 更新生成的 C 查表代码（保持 Iq 为输入，Id 为输出，逻辑不变）
        //    GeneratedCode = GenerateMtpaLookupTableCode(mtpaList);
        //}
        /// <summary>
        /// 更新 MTPA 轨迹曲线（X = Id，Y = Iq）
        /// </summary>
        private void UpdateMtpaCurve()
        {
            if (Model == null || MtpaPlotModel.Series.Count == 0)
                return;
            MtpaPlotModel.Series.Clear();
            // 添加一个空的 LineSeries，后续动态更新
            var mtpaSeries = new LineSeries
            {
                Title = "MTPA 轨迹",
                Color = OxyColors.Blue,
                StrokeThickness = 3,
                MarkerType = MarkerType.None, // 初始化时就关闭
                MarkerSize = 0, // 尺寸为 0
                MarkerStroke = OxyColors.Transparent,
                MarkerFill = OxyColors.Transparent
            };
            var mtpaSeries1 = new LineSeries
            {
                Title = "MTPA 轨迹",
                Color = OxyColors.Red,
                StrokeThickness = 3,
                LineStyle = LineStyle.Dash,
                MarkerType = MarkerType.None, // 初始化时就关闭
                MarkerSize = 0, // 尺寸为 0
                MarkerStroke = OxyColors.Transparent,
                MarkerFill = OxyColors.Transparent
            };

            // 添加一个空的 LineSeries，后续动态更新
            MtpaPlotModel.Series.Add(mtpaSeries);
            MtpaPlotModel.Series.Add(mtpaSeries1);
            var mtpaList = Model.GetMTPA();
            var mtpaList1 = Model.GetMTPA1();
            if (mtpaList == null || mtpaList.Count == 0)
            {
                MtpaPlotModel.Subtitle = "暂无有效 MTPA 数据";
                MtpaPlotModel.InvalidatePlot(true);
                return;
            }
            // 更新生成的 C 查表代码（保持 Iq 为输入，Id 为输出，逻辑不变）
            // 使用新方法生成 64 段一阶拟合
            var result = GeneratePiecewiseLinearFrom7thOrder(mtpaList);
            var result1 = GeneratePiecewiseLinearFrom7thOrder(mtpaList1);
            var piecewiseLines = result.Equations;
            var sampledPoints = result.SampledPoints;
            var piecewiseLines1 = result1.Equations;
            var sampledPoints1 = result1.SampledPoints;
            List<double[]> mtpaCoeffList = PolynomialLeastSquares(mtpaList1);
            // 生成 C 代码（传入 piecewiseLines 而非原始点）
            GeneratedCode = CalculateCurrentPID(72, 3.3, 0.00183, 0.662, Pid_NOMINAL_SPEED_RPM, 0.0017, 0.000350, 0.000115, Pid_PWM_FREQUENCY, MotorPowerLevel.Motor_3KW, InertiaMomentSelect.Low, 5, 13, 6, 13);
            //GeneratedCode += GenerateMtpaLookupTableCodeFromLines(piecewiseLines);
            GeneratedCode += GenerateMtpaLookupTableCodeFromLines(mtpaCoeffList);
            //GeneratedCode += CalculatePID(72,3.3,);
            if (mtpaSeries == null) return;

            if (Equation != null && Equation.Count > 0)
            {
                // 现在是基于64个等间距采样点做分段线性拟合
                for (int seg = 0; seg < Equation.Count - 1; seg++) // 注意这里是 Count-1 因为我们是在两点之间画线
                {
                    double iqStart = sampledPoints[seg].iq;
                    double idStart = sampledPoints[seg].id;

                    double iqEnd = sampledPoints[seg + 1].iq;
                    double idEnd = sampledPoints[seg + 1].id;

                    var fitSeries = new LineSeries
                    {
                        Title = $"拟合段 {seg + 1}",
                        Color = colorList[seg % colorList.Length], // 循环使用颜色列表中的颜色
                        StrokeThickness = 2.5,
                        LineStyle = LineStyle.Solid
                    };
                    fitSeries.Points.Add(new DataPoint(idStart, iqStart)); // 注意顺序：(X=Id, Y=Iq)
                    fitSeries.Points.Add(new DataPoint(idEnd, iqEnd));

                    MtpaPlotModel.Series.Add(fitSeries);
                }
            }

            if (Equation != null && Equation.Count > 0)
            {
                // 现在是基于64个等间距采样点做分段线性拟合
                for (int seg = 0; seg < Equation.Count - 1; seg++) // 注意这里是 Count-1 因为我们是在两点之间画线
                {
                    double iqStart = sampledPoints1[seg].iq;
                    double idStart = sampledPoints1[seg].id;

                    double iqEnd = sampledPoints1[seg + 1].iq;
                    double idEnd = sampledPoints1[seg + 1].id;

                    var fitSeries = new LineSeries
                    {
                        Title = $"理论拟合段 {seg + 1}",
                        Color = OxyColors.SkyBlue, // 循环使用颜色列表中的颜色
                        StrokeThickness = 2.5,
                        LineStyle = LineStyle.Solid
                    };
                    fitSeries.Points.Add(new DataPoint(idStart, iqStart)); // 注意顺序：(X=Id, Y=Iq)
                    fitSeries.Points.Add(new DataPoint(idEnd, iqEnd));

                    MtpaPlotModel.Series.Add(fitSeries);
                }
            }

            // 在 UpdateMtpaCurve 方法中，替换原有 Equation1 绘制代码为以下内容：

            mtpaSeries.Points.Clear();
            // 关键修改：X = Id，Y = Iq
            foreach (var mtpa in mtpaList)
            {
                mtpaSeries.Points.Add(new DataPoint(mtpa.id, mtpa.iq)); // 注意顺序：(X=Id, Y=Iq)
            }
            foreach (var mtpa in mtpaList1)
            {
                mtpaSeries1.Points.Add(new DataPoint(mtpa.id, mtpa.iq)); // 注意顺序：(X=Id, Y=Iq)
            }
            // 标记样式
            // ========== 关键：彻底关闭所有标记 ==========
            mtpaSeries.MarkerType = MarkerType.None; // 不显示任何标记形状
            mtpaSeries.MarkerSize = 0; // 标记尺寸为 0（双保险）
            mtpaSeries.MarkerStroke = OxyColors.Transparent; // 标记边框透明
            mtpaSeries.MarkerFill = OxyColors.Transparent; // 标记填充透明
                                                           // ============================================
                                                           // 更新标题
            MtpaPlotModel.Title = $"MTPA 轨迹曲线 (共 {mtpaList.Count} 个点)";
            MtpaPlotModel.Subtitle = $"最大扭矩: {mtpaList.Max(p => p.torgue):F2} Nm";
            // 动态调整坐标轴范围
            if (mtpaSeries.Points.Count > 0)
            {
                double idMin = mtpaSeries.Points.Min(p => p.X);
                double idMax = mtpaSeries.Points.Max(p => p.X);
                double iqMin = mtpaSeries.Points.Min(p => p.Y);
                double iqMax = mtpaSeries.Points.Max(p => p.Y);
                var idAxis = MtpaPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
                var iqAxis = MtpaPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Left);
                if (idAxis != null)
                {
                    // Id 通常为负值，留出适当裕度
                    idAxis.Minimum = idMin * (idMin < 0 ? 1.15 : 0.9); // 负方向放大
                    idAxis.Maximum = idMax < 0 ? 0 : idMax * 1;
                }
                if (iqAxis != null)
                {
                    iqAxis.Minimum = 0;
                    iqAxis.Maximum = iqMax * 1.1;
                }
            }
            MtpaPlotModel.InvalidatePlot(true);
        }
        private (List<double[]> Equations, List<MtpaDataPoint> SampledPoints) GeneratePiecewiseLinearFrom7thOrder(List<MTPA> mtpaList)
        {
            var sampledPoints = new List<MtpaDataPoint>();

            if (mtpaList == null || mtpaList.Count < 8) // ⚠️ 至少需要 8 个点才能做 7 阶拟合
                return (new List<double[]>(), sampledPoints);

            // Step 1: 提取原始数据（X = Iq, Y = Id）
            double[] iqValues = mtpaList.Select(p => p.iq).ToArray();
            double[] idValues = mtpaList.Select(p => p.id).ToArray();
            // === 新增：强制通过 (0,0) 点 ===
            // 创建扩展数组，添加原点
            double[] iqExtended = new double[iqValues.Length + 1];
            double[] idExtended = new double[idValues.Length + 1];
            iqExtended[0] = 0.0;
            idExtended[0] = 0.0;
            Array.Copy(iqValues, 0, iqExtended, 1, iqValues.Length);
            Array.Copy(idValues, 0, idExtended, 1, idValues.Length);

            // Step 2: 全局 7 阶多项式拟合 Id = f(Iq)
            double[] seventhOrderCoeffs = FitPolynomial(iqValues, idValues, degree: Degree); // ← 改为 7 阶
            // === 可选增强：强制常数项为0（防止数值误差）===
            seventhOrderCoeffs[0] = 0.0;
            // Step 3: 在 Iq 范围内均匀采样 64 个点
            const int segmentCount = 65;
            double minIq = iqValues.Min();
            double maxIq = iqValues.Max();
            double stepIq = (maxIq - minIq) / (segmentCount - 1);

            for (int i = 0; i < segmentCount; i++)
            {
                double iq = minIq + i * stepIq;
                double id = EvaluatePolynomial(seventhOrderCoeffs, iq);
                sampledPoints.Add(new MtpaDataPoint(iq, id));
            }

            // Step 4: 对相邻点构造一阶函数（y = kx + b，其中 y=Id, x=Iq）
            var piecewiseLines = new List<double[]>(); // 每项为 [b, k]

            for (int i = 0; i < sampledPoints.Count - 1; i++)
            {
                double x1 = sampledPoints[i].iq;
                double y1 = sampledPoints[i].id;
                double x2 = sampledPoints[i + 1].iq;
                double y2 = sampledPoints[i + 1].id;

                // 避免除零（理论上不会发生，因 iq 严格递增）
                if (Math.Abs(x2 - x1) < 1e-12)
                    continue;

                double k = (y2 - y1) / (x2 - x1); // slope
                double b = y1 - k * x1;            // intercept

                piecewiseLines.Add(new double[] { b, k });
            }

            // 更新全局 Equation 用于绘图
            Equation = piecewiseLines;

            return (Equation, sampledPoints);
        }
        public string GenerateMtpaLookupTableCodeFromLines(List<double[]> lines)
        {
            if (lines == null || lines.Count == 0) return "// No data";

            double coefficient = 0.2;
            //if (Model != null)
            //{
            //    coefficient = Math.Abs(Model.IdMin) / lines.Count;
            //}

            var div_hex = ((Int16)Math.Round(step * coefficient * CURRENT_CONV_FACTOR)).ToString("X");

            string mtpa = "/**\n * Motor MTPA table (6th-order fitted, piecewise linearized).\n */\n" +
                          "mc_mtpa_t mc_mtpa[MC_MOTOR_NUM] = \n{\n {\n  .div = 0x" + div_hex + ",\n  .coeff =\n  {";

            for (int i = 0; i < lines.Count; i++)
            {
                if (i % 8 == 0) mtpa += "\n   ";
                double slope = lines[i][1]; // k
                Int32 slopeFixed = (Int32)Math.Round(slope * 65536);
                mtpa += "0x" + slopeFixed.ToString("X8");
                if (i < lines.Count - 1) mtpa += ",";
            }

            mtpa += "\n  },\n  .offset =\n  {";
            for (int i = 0; i < lines.Count; i++)
            {
                if (i % 8 == 0) mtpa += "\n   ";
                double offset = lines[i][0]; // b
                Int32 offsetFixed = (Int32)Math.Round(offset * 65536);
                mtpa += "0x" + offsetFixed.ToString("X8");
                if (i < lines.Count - 1) mtpa += ",";
            }

            mtpa += "\n  }\n }\n};\n";
            return mtpa;
        }
        public string GenerateMtpaLookupTableCode(List<MTPA> mtpaList)
        {
            List<double[]> mtpaCoeffList = PolynomialLeastSquares(mtpaList);

            double coefficient = 0.2;
            if (Model != null)
            {
                coefficient = (double)(Math.Abs(Model.IdMin) / mtpaCoeffList.Count());
            }
            var div_hex = ((Int16)Math.Round(step * coefficient * CURRENT_CONV_FACTOR)).ToString("X");
            string mtpa = "/**" + Environment.NewLine +
                          " * Motor MTPA table." + Environment.NewLine +
                          " */ " + Environment.NewLine +
                          "mc_mtpa_t mc_mtpa[MC_MOTOR_NUM] =  " + Environment.NewLine +
                          "{" + Environment.NewLine +
                          "  {" + Environment.NewLine +
                          "      .div = 0x" + div_hex + "," + Environment.NewLine +
                          "      .coeff = " + Environment.NewLine + "{";
            var j = 0;

            for (int i = 0; i < mtpaCoeffList.Count(); i++, j++)
            {
                if (j == 64) break;

                if ((i % 8) == 0)
                    mtpa += Environment.NewLine + "    ";

                double coeff = mtpaCoeffList[i][1];
                Int32 coeffInt32 = (Int32)Math.Round(coeff * 65536);
                mtpa += "0x" + coeffInt32.ToString("X");
                if (i != mtpaCoeffList.Count - 1)
                {
                    mtpa += ",";
                }
                else
                {
                    mtpa += Environment.NewLine + "}," + Environment.NewLine;
                }
            }
            j = 0;
            mtpa += "      .offset = " + Environment.NewLine + "{";
            for (int i = 0; i < mtpaCoeffList.Count; i++, j++)
            {
                if (j == 64) break;

                if ((i % 8) == 0)
                    mtpa += Environment.NewLine + "    ";

                double offset = mtpaCoeffList[i][0];
                Int32 offsetInt32 = (Int32)Math.Round(offset * 65536);
                mtpa += "0x" + offsetInt32.ToString("X");
                if (i != mtpaCoeffList.Count - 1)
                {
                    mtpa += ",";
                }
                else
                {
                    mtpa += Environment.NewLine + "}" + Environment.NewLine;
                }
            }
            mtpa += "  }" + Environment.NewLine +
                          "};" + Environment.NewLine;
            return mtpa;
        }

        List<double[]> PolynomialLeastSquares(List<MTPA> mtpaList)
        {
            List<double[]> coeffList = new List<double[]>();
            var lineNumber = 0;
            Equation1.Clear();
            for (int k = 0; k < (mtpaList.Count / 10); k++)
            {
                // 示例数据点
                double[] xValues = new double[10];
                double[] yValues = new double[10];
                for (int j = 0; j < 10; j++)
                {
                    xValues[j] = mtpaList[k * 10 + j].iq * CURRENT_CONV_FACTOR;
                    yValues[j] = mtpaList[k * 10 + j].id * CURRENT_CONV_FACTOR;
                }

                int degree = 1; // 拟合多项式次数（一次曲线）

                double[] coefficients = FitPolynomial(xValues, yValues, degree);


                if (coefficients[1] > 0 || (coefficients[1] * k + coefficients[0]) > 0)
                {
                    coefficients[0] = 0;
                    if (coeffList.Count > 0)
                    {
                        coefficients[1] = coeffList[coeffList.Count - 1][1];
                    }
                    else
                    {
                        coefficients[1] = 0;
                    }
                }
                if (coeffList.Count > 0)
                {
                    if (coefficients[1] > coeffList[coeffList.Count - 1][1])
                    {
                        coefficients[0] = 0;
                        coefficients[1] = coeffList[coeffList.Count - 1][1];
                    }
                }

                Equation1.Add(coefficients);
                lineNumber++;
                Console.WriteLine($"拟合多项式方程: y = {coefficients[0]:F4}" +
                    string.Join("", coefficients.Skip(1).Select((c, i) => $" + {c:F4}x^{i + 1}")));

                //Console.WriteLine("\n预测值对比:");
                for (int i = 0; i < xValues.Length; i++)
                {
                    double predicted = EvaluatePolynomial(coefficients, xValues[i]);
                    //Console.WriteLine($"x={xValues[i]}, y={yValues[i]}, 预测值={predicted:F2}");
                }

                coeffList.Add(coefficients);
                if (lineNumber == 64) break;
            }

            return coeffList;
        }
        double[] FitPolynomial(double[] x, double[] y, int degree)
        {
            if (x.Length != y.Length || x.Length == 0)
                throw new ArgumentException("数据点数量不匹配");

            // 构建范德蒙矩阵
            double[,] matrix = new double[degree + 1, degree + 2];
            for (int i = 0; i <= degree; i++)
            {
                for (int j = 0; j <= degree; j++)
                {
                    matrix[i, j] = x.Sum(xi => Math.Pow(xi, i + j));
                }
                matrix[i, degree + 1] = x.Select((xi, idx) => Math.Pow(xi, i) * y[idx]).Sum();
            }

            // 高斯消元法求解
            return SolveLinearSystem(matrix);
        }

        double[] SolveLinearSystem(double[,] matrix)
        {
            int n = matrix.GetLength(0);

            // 前向消元
            for (int i = 0; i < n; i++)
            {
                // 部分主元选择
                int maxRow = i;
                for (int k = i + 1; k < n; k++)
                    if (Math.Abs(matrix[k, i]) > Math.Abs(matrix[maxRow, i]))
                        maxRow = k;

                // 交换行
                for (int k = i; k <= n; k++)
                {
                    double temp = matrix[i, k];
                    matrix[i, k] = matrix[maxRow, k];
                    matrix[maxRow, k] = temp;
                }

                // 消元
                for (int k = i + 1; k < n; k++)
                {
                    double factor = matrix[k, i] / matrix[i, i];
                    for (int j = i; j <= n; j++)
                        matrix[k, j] -= factor * matrix[i, j];
                }
            }

            // 回代求解
            double[] solution = new double[n];
            for (int i = n - 1; i >= 0; i--)
            {
                solution[i] = matrix[i, n];
                for (int j = i + 1; j < n; j++)
                    solution[i] -= matrix[i, j] * solution[j];
                solution[i] /= matrix[i, i];
            }

            return solution;
        }

        double EvaluatePolynomial(double[] coefficients, double x)
        {
            double result = 0;
            for (int i = 0; i < coefficients.Length; i++)
                result += coefficients[i] * Math.Pow(x, i);
            return result;
        }


        /// <summary>
        /// 电机额定功率级别
        /// </summary>
        public enum MotorPowerLevel
        {
            Motor_50W,
            Motor_100W,
            Motor_200W,
            Motor_500W,
            Motor_1KW,
            Motor_3KW,
            Motor_5KW,
            Motor_6KW,
            Motor_8KW,
            Motor_10KW
        }

        // ComboBox 的数据源（只读属性，建议在构造函数或初始化时赋值一次）
        public IReadOnlyList<PowerLevelItem> PowerLevelItems { get; }
        public IReadOnlyList<InertiaMomentSelectItem> InertiaMomentSelectItems { get; }

        public int PowerLevelIndex
        {
            get => (int)PowerLevel;
            set
            {
                PowerLevel = (MotorPowerLevel)value;
                OnPropertyChanged(nameof(PowerLevelIndex));
            }
        }

        public MotorPowerLevel PowerLevel
        {
            get => _powerLevel;
            set
            {
                _powerLevel = value;
                OnPropertyChanged(nameof(PowerLevel));
            }
        }

        public int InertiaMomentSelIndex
        {
            get => (int)InertiaMomentSel;
            set
            {
                InertiaMomentSel = (InertiaMomentSelect)value;
                OnPropertyChanged(nameof(InertiaMomentSelIndex));
            }
        }

        public InertiaMomentSelect InertiaMomentSel
        {
            get => _inertiaMomentSel;
            set
            {
                _inertiaMomentSel = value;
                OnPropertyChanged(nameof(InertiaMomentSel));
            }
        }
        /// <summary>
        /// 旋转惯量选择
        /// </summary>
        public enum InertiaMomentSelect
        {
            Low, //最低
            Medium, //中值
            High //最高
        }
        public Dictionary<MotorPowerLevel, InertiaMomentRange> InertiaMomentTable = new Dictionary<MotorPowerLevel, InertiaMomentRange>()
        {
            { MotorPowerLevel.Motor_50W, new InertiaMomentRange{ min = 0.0001, max = 0.0003 } },
            { MotorPowerLevel.Motor_100W, new InertiaMomentRange{ min = 0.0002, max = 0.0005 } },
            { MotorPowerLevel.Motor_200W, new InertiaMomentRange{ min = 0.0005, max = 0.001 } },
            { MotorPowerLevel.Motor_500W, new InertiaMomentRange{ min = 0.001, max = 0.002 } },
            { MotorPowerLevel.Motor_1KW, new InertiaMomentRange{ min = 0.002, max = 0.005 } },
            { MotorPowerLevel.Motor_3KW, new InertiaMomentRange{ min = 0.003, max = 0.01 } },
            { MotorPowerLevel.Motor_5KW, new InertiaMomentRange{ min = 0.005, max = 0.02 } },
            { MotorPowerLevel.Motor_6KW, new InertiaMomentRange{ min = 0.006, max = 0.025 } },
            { MotorPowerLevel.Motor_8KW, new InertiaMomentRange{ min = 0.01, max = 0.04 } },
            { MotorPowerLevel.Motor_10KW, new InertiaMomentRange{ min = 0.02, max = 0.05 } },
        };
        private ushort _pwm_frequency = 16000;
        private ushort _nominal_speed_rpm = 6000;
        private MotorPowerLevel _powerLevel = MotorPowerLevel.Motor_3KW;
        private InertiaMomentSelect _inertiaMomentSel = InertiaMomentSelect.Low;
        private double _pidLd = 0.000115;
        private double _pidLq = 0.000350;
        private double _pidRs = 0.0017;
        private UInt16 _pid_BUS_VOLTAGE_V = 72;
        private double _pid_REFERENCE_VOLTAGE = 3.3;
        private double _pid_AMPLIFICATION_GAIN = 0.00183;
        private Byte _pid_KIDP2_CURRENT = 13;
        private Byte _pid_KPDP2_CURRENT = 6;
        private Byte _pid_KIDP2_SPEED = 13;
        private Byte _pid_KPDP2_SPEED = 5;

        string CalculateCurrentPID(UInt16 NOMINAL_BUS_VOLTAGE_V,
                    double ADC_REFERENCE_VOLTAGE,
                    double AMPLIFICATION_GAIN,
                    double RSHUNT,
                    UInt16 NOMINAL_SPEED_RPM,
                    double Rs,
                    double Ls,
                    UInt16 PWM_FREQUENCY,
                    MotorPowerLevel pwrLevel,
                    InertiaMomentSelect inertiaMomentSel,
                    Byte PID_KPDP2_SPEED,
                    Byte PID_KIDP2_SPEED,
                    Byte PID_KPDP2_CURRENT,
                    Byte PID_KIDP2_CURRENT)
        {
            double A = NOMINAL_BUS_VOLTAGE_V;
            double B = AMPLIFICATION_GAIN * RSHUNT / ADC_REFERENCE_VOLTAGE;
            double Omega = NOMINAL_SPEED_RPM * 2 * Math.PI / 60; /*Angular velocity, also the current circle bandwidth*/
            double Kp = Ls * Omega / (A * B);
            double Ki = Rs * Omega / (A * B * PWM_FREQUENCY);
            double SpeedBandWidth = Omega / 10;
            double J = 0; //Moment of Inertia
            string ret = "";

            UInt16 Kp_u16 = 0;
            UInt16 Ki_u16 = 0;

            InertiaMomentRange range = InertiaMomentTable[pwrLevel];
            switch (inertiaMomentSel)
            {
                case InertiaMomentSelect.Low:
                    J = range.min;
                    break;

                case InertiaMomentSelect.Medium:
                    J = (range.min + range.max) / 2;
                    break;

                case InertiaMomentSelect.High:
                    J = range.max;
                    break;
            }
            double Kp_speed = J * 2 * Math.PI * SpeedBandWidth;
            for (UInt16 i = 1; i < 1000; i++)
            {
                if (Kp_speed < (i / Math.Pow(2, PID_KPDP2_SPEED)))
                {
                    Kp_u16 = (UInt16)(i - 1);
                    break;
                }
            }
            if (Kp_u16 == 0)
                throw new Exception("Kp speed value not generated, adjust the PID_KPDP2 value.");

            double Ki_speed = J * 2 * Math.PI * SpeedBandWidth / (PWM_FREQUENCY / 10);
            for (UInt16 i = 1; i < 1000; i++)
            {
                if (Ki_speed < (i / Math.Pow(2, PID_KIDP2_SPEED)))
                {
                    Ki_u16 = (UInt16)(i - 1);
                    break;
                }
            }
            if (Ki_u16 == 0)
                throw new Exception("Ki speed value not generated, adjust the PID_KPDP2 value.");

            ret += "#define MOTOR_SPEED_PID_KPG " + Kp_u16 * 4 + Environment.NewLine;
            ret += "#define MOTOR_SPEED_PID_KPDP2 " + PID_KPDP2_SPEED + Environment.NewLine;
            ret += "#define MOTOR_SPEED_PID_KIG " + Ki_u16 * 2 + Environment.NewLine;
            ret += "#define MOTOR_SPEED_PID_KIDP2 " + PID_KIDP2_SPEED + Environment.NewLine;
            ret += Environment.NewLine;

            Kp_u16 = 0;
            Ki_u16 = 0;

            for (UInt16 i = 1; i < 1000; i++)
            {
                if (Kp < (i / Math.Pow(2, PID_KPDP2_CURRENT)))
                {
                    Kp_u16 = (UInt16)(i - 1);
                    break;
                }
            }
            if (Kp_u16 == 0)
                throw new Exception("Kp value not generated, adjust the PID_KPDP2 value.");

            for (UInt16 i = 1; i < 1000; i++)
            {
                if (Ki < (i / Math.Pow(2, PID_KIDP2_CURRENT)))
                {
                    Ki_u16 = (UInt16)(i - 1);
                    break;
                }
            }
            if (Ki_u16 == 0)
                throw new Exception("Ki value not generated, adjust the PID_KPDP2 value.");

            ret += "#define MOTOR_TORQUE_PID_KPG " + Kp_u16 * 4 + Environment.NewLine;
            ret += "#define MOTOR_TORQUE_PID_KPDP2 " + PID_KPDP2_CURRENT + Environment.NewLine;
            ret += "#define MOTOR_TORQUE_PID_KIG " + Ki_u16 * 3 + Environment.NewLine;
            ret += "#define MOTOR_TORQUE_PID_KIDP2 " + PID_KIDP2_CURRENT + Environment.NewLine;
            ret += Environment.NewLine;
            ret += "#define MOTOR_FLUX_PID_KPG " + Kp_u16 * 3 + Environment.NewLine;
            ret += "#define MOTOR_FLUX_PID_KPDP2 " + PID_KPDP2_CURRENT + Environment.NewLine;
            ret += "#define MOTOR_FLUX_PID_KIG " + Ki_u16 * 2 + Environment.NewLine;
            ret += "#define MOTOR_FLUX_PID_KIDP2 " + PID_KIDP2_CURRENT + Environment.NewLine;
            ret += Environment.NewLine;
            ret += "#define MOTOR_FWC_PID_KPG " + Kp_u16 * 5 + Environment.NewLine;
            ret += "#define MOTOR_FWC_PID_KPDP2 " + PID_KPDP2_CURRENT + Environment.NewLine;
            ret += "#define MOTOR_FWC_PID_KIG " + Ki_u16 * 4 + Environment.NewLine;
            ret += "#define MOTOR_FWC_PID_KIDP2 " + PID_KIDP2_CURRENT + Environment.NewLine;
            ret += Environment.NewLine;

            return ret;
        }

        /// <summary>
        /// 计算速度环PID
        /// </summary>
        /// <param name="NOMINAL_BUS_VOLTAGE_V">电池电压</param>
        /// <param name="ADC_REFERENCE_VOLTAGE">参考电压</param>
        /// <param name="AMPLIFICATION_GAIN">放大增益</param>
        /// <param name="RSHUNT">分流电阻</param>
        /// <param name="NOMINAL_SPEED_RPM">目标速度</param>
        /// <param name="Rs">Rs</param>
        /// <param name="Lq">Lq</param>
        /// <param name="Ld">Ld</param>
        /// <param name="PWM_FREQUENCY">PWM频率</param>
        /// <param name="pwrLevel">pwrLevel</param>
        /// <param name="inertiaMomentSel">inertiaMomentSel</param>
        /// <param name="PID_KPDP2_SPEED">PID_KPDP2_SPEED</param>
        /// <param name="PID_KIDP2_SPEED">PID_KIDP2_SPEED</param>
        /// <param name="PID_KPDP2_CURRENT">PID_KPDP2_CURRENT</param>
        /// <param name="PID_KIDP2_CURRENT">PID_KIDP2_CURRENT</param>
        /// <returns></returns>
        string CalculateCurrentPID(
                           UInt16 NOMINAL_BUS_VOLTAGE_V,
                           double ADC_REFERENCE_VOLTAGE,
                           double AMPLIFICATION_GAIN,
                           double RSHUNT,
                           UInt16 NOMINAL_SPEED_RPM,
                           double Rs,
                           double Lq,
                           double Ld,
                           UInt16 PWM_FREQUENCY,
                           MotorPowerLevel pwrLevel,
                           InertiaMomentSelect inertiaMomentSel,
                           Byte PID_KPDP2_SPEED,
                           Byte PID_KIDP2_SPEED,
                           Byte PID_KPDP2_CURRENT,
                           Byte PID_KIDP2_CURRENT)
        {
            double Ls = (Lq + Ld) / 3;

            return CalculateCurrentPID(NOMINAL_BUS_VOLTAGE_V,
                                ADC_REFERENCE_VOLTAGE,
                                AMPLIFICATION_GAIN,
                                RSHUNT,
                                NOMINAL_SPEED_RPM,
                                Rs,
                                Ls,
                                PWM_FREQUENCY,
                                pwrLevel,
                                inertiaMomentSel,
                                PID_KPDP2_SPEED,
                                PID_KIDP2_SPEED,
                                PID_KPDP2_CURRENT,
                                PID_KIDP2_CURRENT);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void DynService_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            _torques[_torquesIndex] = dynService.Torque;

            double temp;

            temp = _torques.Sum() / _torques.Length / 100.0;

            _torque = Math.Truncate(temp * 100) / 100.0;

            _torquesIndex++;
            _torquesIndex = (_torquesIndex >= _torques.Length ? _torquesIndex - _torques.Length : _torquesIndex);

            TorqueTimestamp = HighResolutionTimer.Milliseconds;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="Value"></param>
        public void SetMotorSpeedSignal(double Value)
        {
            _realTimeMotorSpeed = Value;
            SpeedTimestamp = HighResolutionTimer.Milliseconds;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="Value"></param>
        public void SetMotorTemperatureSignal(double Value)
        {

            _realTimeMotorTemperature = Value;
            MotorTempTimestamp = HighResolutionTimer.Milliseconds;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="Value"></param>
        public void SetMcuTemperatureSignal(double Value)
        {

            _realTimeMcuTemperature = Value;
            McuTempTimestamp = HighResolutionTimer.Milliseconds;

        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="Value"></param>
        public void SetMotorStateSignal(string Value)
        {
            realMotorState = Value;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="value"></param>
        public void SetIqSignal(double value)
        {
            _iqs[_iqsIndex] = value;

            _iq = Math.Truncate(_iqs.Sum() / _iqs.Length * 100) / 100.0;

            _iqsIndex++;
            _iqsIndex = (_iqsIndex >= _iqs.Length ? _iqsIndex - _iqs.Length : _iqsIndex);

            IqTimestamp = HighResolutionTimer.Milliseconds;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="Value"></param>
        public void SetIdSignal(double value)
        {
            _ids[_idsIndex] = value;

            _id = Math.Truncate(_ids.Sum() / _ids.Length * 100) / 100.0;

            _idsIndex++;
            _idsIndex = (_idsIndex >= _ids.Length ? _idsIndex - _ids.Length : _idsIndex);

            IdTimestamp = HighResolutionTimer.Milliseconds;
        }

        public void DetachPlotModel()
        {
            if (MtpaPlotModel != null)
            {

                InitializeMtpaPlotModel();
                OnPropertyChanged(nameof(MtpaPlotModel)); // 通知 UI 重新绑定
            }
        }
        /// <summary>
        /// 
        /// </summary>
        public void Refresh()
        {
            OnPropertyChanged(nameof(realTimeMotorSpeed));
            OnPropertyChanged(nameof(realTimeMcuTemperature));
            OnPropertyChanged(nameof(realTimeMotorTemperature));
            OnPropertyChanged(nameof(Torque));
            OnPropertyChanged(nameof(Iq));
            OnPropertyChanged(nameof(Id));
        }
    }
    public class MtpaDataPoint
    {
        public double iq { get; set; }
        public double id { get; set; }
        public MtpaDataPoint(double iq, double id)
        {
            this.iq = iq;
            this.id = id;
        }

    }

    public class PowerLevelItem
    {
        public string DisplayName { get; set; }
        public MotorPowerLevel Value { get; set; }
    }

    public class InertiaMomentSelectItem
    {
        public string DisplayName { get; set; }
        public InertiaMomentSelect Value { get; set; }
    }

}
