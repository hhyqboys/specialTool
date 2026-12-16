using MotorStudio.Services;
using Serilog;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.ViewModels;
using Sumarte.Protocols;
using Sumarte.Protocols.Diag;
using Sumarte.Protocols.Transforms;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows;

namespace Sumarte.MotorStudio.Services
{
    /// <summary>
    /// 蓝牙自动上报数据链路（从 MotorStudio 主工程的周期 DID 上报逻辑移植）。
    ///
    /// 流程：
    ///   1) UDS 0x2C(0x01) 以 0xF2E3 为动态 DID，把需要的几个源 DID 定义成一次上报；
    ///   2) UDS 0x2A(0x03 FAST_RATE) 启动该动态 DID 的周期上报；
    ///   3) ECU 通过蓝牙持续推送 0x6A 0xF2 0xE3 ... 报文，这里不停接收 → 解析 → 刷新界面。
    ///
    /// 5 个实时量（电机转速、母线电流、电机温度、电控温度、故障码）的数据结构
    /// （DID、类型、长度、偏移、单位、故障位定义表）在 <see cref="BuildSignals"/> 中写死，
    /// 与富士帝 XML（example - 富士帝.xml / Monitor 段）完全一致。
    /// </summary>
    public class AutoReportService : INotifyPropertyChanged
    {
        /// <summary>
        /// 用于周期上报的动态 DID。
        /// </summary>
        public const UInt16 DYNAMIC_DID = 0xF2E3;

        /// <summary>
        /// 电机转速（MOTOR_SPEED, RPM, S16）。
        /// </summary>
        public const UInt16 DID_MOTOR_SPEED = 0x0903;

        /// <summary>
        /// 母线电流（IBUS, A, S16）。
        /// </summary>
        public const UInt16 DID_BUS_CURRENT = 0x0909;

        /// <summary>
        /// 电机温度（MOTOR_TEMP, Celsius, S16）。
        /// </summary>
        public const UInt16 DID_MOTOR_TEMP = 0x0901;

        /// <summary>
        /// 电控（MCU）温度（MCU_TEMP, Celsius, S16）。
        /// </summary>
        public const UInt16 DID_MCU_TEMP = 0x0704;

        /// <summary>
        /// 历史故障码（MCU HISTORICAL FAULT, U16 + 位定义表）。
        /// </summary>
        public const UInt16 DID_MCU_FAULT_HISTORY = 0x0703;

        /// <summary>
        /// 当前故障码（MCU CURRENT FAULT, U16 + 位定义表）。
        /// </summary>
        public const UInt16 DID_MCU_FAULT_CURRENT = 0x0722;

        // ===== 换算口径（与富士帝 XML 的 Monitor 段一致，用于按单位生成仿射系数） =====

        /// <summary>
        /// 采样电阻（XML: Monitor.RShunt）。
        /// </summary>
        private const float MONITOR_RSHUNT = 0.0055f;

        /// <summary>
        /// 采样放大倍数（XML: Monitor.Aop）。
        /// </summary>
        private const float MONITOR_AOP = 0.662f;

        /// <summary>
        /// 母线电压分压比（XML: Monitor.VbusAop）。
        /// </summary>
        private const float MONITOR_VBUS_AOP = 41f;

        /// <summary>
        /// ADC 参考电压（XML: Monitor.AdcRefVolt）。
        /// </summary>
        private const float MONITOR_ADC_REF_VOLT = 3.3f;

        /// <summary>
        /// 额定母线电压（XML: Monitor.NominalBusVoltage）。
        /// </summary>
        private const float MONITOR_NOMINAL_BUS_VOLTAGE = 72f;

        /// <summary>
        /// 界面刷新周期（毫秒）。上报帧率远高于界面刷新率，这里做节流，避免 UI 线程被刷爆。
        /// </summary>
        private const int UiRefreshIntervalMs = 100;

        /// <summary>
        /// P2（请求到首个响应）上限。蓝牙链路的往返+控制器处理时间可能超过默认 1500ms。
        /// </summary>
        private const int P2MaxMs = 2500;

        /// <summary>
        /// P2*（收到 0x78 之后的等待）上限。
        /// </summary>
        private const int P2StarMs = 10000;

        /// <summary>
        /// 打开 UDS 协议栈后等待链路/控制器就绪的时间（主工程同样在打开后等待 1s 再发 10 03）。
        /// </summary>
        private const int StackReadyDelayMs = 1000;

        /// <summary>
        /// 相邻诊断请求之间的间隔，给控制器把 0x2C 定义落盘的时间。
        /// </summary>
        private const int StepDelayMs = 60;

        private readonly UdsService _uds;

        /// <summary>
        /// Monitor model from the loaded XML; null uses built-in fallback defaults.
        /// </summary>
        private MonitorModel? _monitorModel;

        private CancellationTokenSource? _cts;
        private Task? _rxTask;
        private Task? _parseTask;
        private Task? _uiTask;
        private Channel<Pdu>? _channel;
        private readonly object _sync = new object();

        private readonly DynamicDataIdentifier _dynamicDid = new DynamicDataIdentifier();
        private Service2a? _service2a;
        private long _lastRxTick;
        private bool _firstFrameLogged;

        /// <summary>
        /// 默认构造函数，由依赖注入容器注入共享的 UDS 协议栈。
        /// </summary>
        public AutoReportService(UdsService udsService)
        {
            _uds = udsService;
        }

        /// <summary>
        /// Attach the loaded <see cref="MonitorModel"/> and rebuild signal coefficients.
        /// </summary>
        public void SetMonitorModel(MonitorModel? monitor)
        {
            _monitorModel = monitor;
            BuildSignals();
        }

        // ===== 信号与界面绑定属性 =====

        public SignalViewModel? MotorSpeed { get; private set; }

        public SignalViewModel? BusCurrent { get; private set; }

        public SignalViewModel? MotorTemp { get; private set; }

        public SignalViewModel? McuTemp { get; private set; }

        public SignalViewModel? FaultHistory { get; private set; }

        public SignalViewModel? FaultCurrent { get; private set; }

        /// <summary>
        /// 信号定义是否完整。
        /// </summary>
        public bool IsLoaded { get; private set; }

        /// <summary>
        /// 自动上报是否正在运行。
        /// </summary>
        public bool IsRunning { get; private set; } = false;

        /// <summary>
        /// 已解析的上报帧数量，用于现场确认数据是否真的在上来。
        /// </summary>
        public int ReportCount { get; private set; } = 0;

        /// <summary>
        /// 状态文本（待连接 / 启动中 / 运行中 / 失败原因）。
        /// </summary>
        public string StatusText { get; private set; } = string.Empty;

        public string MotorSpeedText => FormatValue(MotorSpeed);

        public string BusCurrentText => FormatValue(BusCurrent);

        public string MotorTempText => FormatValue(MotorTemp);

        public string McuTempText => FormatValue(McuTemp);

        public string FrameText => T("Realtime_FrameCount", ReportCount);

        /// <summary>
        /// 启动失败的原因明细（负响应 NRC / 超时 / 异常响应原始报文），成功时为空。
        /// </summary>
        public string DetailText { get; private set; } = string.Empty;

        /// <summary>
        /// 是否存在失败明细（用于界面显示红色提示）。
        /// </summary>
        public bool HasError { get; private set; } = false;

        /// <summary>
        /// 每完成一次界面刷新时触发（已在 UI 线程）。
        /// </summary>
        public event EventHandler? Updated;

        // ===== 信号定义（写死） =====

        /// <summary>
        /// 按富士帝协议建立 5 个实时量的数据结构：
        ///   电机转速 0x0903 / 母线电流 0x0909 / 电机温度 0x0901 / 电控温度 0x0704（S16，单位换算与 XML 一致）；
        ///   历史故障 0x0703 / 当前故障 0x0722（U16，位定义表与 XML 一致）。
        /// </summary>
        public bool BuildSignals()
        {
            try
            {
                // 优先使用 XML 配置中的采样电阻/放大倍数；未注入时回退内置默认值。
                var monitor = _monitorModel ?? new MonitorModel
                {
                    RShunt = MONITOR_RSHUNT,
                    Aop = MONITOR_AOP,
                    VbusAop = MONITOR_VBUS_AOP,
                    AdcRefVolt = MONITOR_ADC_REF_VOLT,
                    NominalBusVoltage = MONITOR_NOMINAL_BUS_VOLTAGE
                };

                MotorSpeed = CreateSignal(monitor, new SignalModel
                {
                    Id = DID_MOTOR_SPEED,
                    Name = "MOTOR_SPEED",
                    Unit = "RPM",
                    Type = SignalModel.S16,
                    Length = 2,
                    Offset = 1,
                    Description = "Measured motor speed"
                });

                BusCurrent = CreateSignal(monitor, new SignalModel
                {
                    Id = DID_BUS_CURRENT,
                    Name = "IBUS",
                    Unit = "A",
                    Type = SignalModel.S16,
                    Length = 2,
                    Offset = 1,
                    Description = "Bus Current"
                });

                MotorTemp = CreateSignal(monitor, new SignalModel
                {
                    Id = DID_MOTOR_TEMP,
                    Name = "MOTOR_TEMP",
                    Unit = "Celsius",
                    Type = SignalModel.S16,
                    Length = 2,
                    Offset = 1,
                    Description = "The motor temperature"
                });

                McuTemp = CreateSignal(monitor, new SignalModel
                {
                    Id = DID_MCU_TEMP,
                    Name = "MCU_TEMP",
                    Unit = "Celsius",
                    Type = SignalModel.S16,
                    Length = 2,
                    Offset = 1,
                    Description = "The controller temperature"
                });

                FaultHistory = CreateSignal(monitor, new SignalModel
                {
                    Id = DID_MCU_FAULT_HISTORY,
                    Name = "MCU HISTORICAL FAULT",
                    Unit = "N/A",
                    Type = SignalModel.U16,
                    Length = 2,
                    Offset = 1,
                    Description = "The historical fault of the MCU",
                    Table = CreateHistoricalFaultTable()
                });

                FaultCurrent = CreateSignal(monitor, new SignalModel
                {
                    Id = DID_MCU_FAULT_CURRENT,
                    Name = "MCU CURRENT FAULT",
                    Unit = "N/A",
                    Type = SignalModel.U16,
                    Length = 2,
                    Offset = 1,
                    Description = "The current fault of the MCU",
                    Table = CreateCurrentFaultTable()
                });

                IsLoaded = MotorSpeed != null && BusCurrent != null && MotorTemp != null
                           && McuTemp != null && FaultHistory != null && FaultCurrent != null;

                SetStatus(IsLoaded ? T("Realtime_Status_Idle") : T("Realtime_Status_SignalDefFailed"));

                RaiseAllSignalTexts();
                OnPropertyChanged(nameof(IsLoaded));
                OnPropertyChanged(nameof(FrameText));

                return IsLoaded;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "建立实时上报信号定义失败");
                IsLoaded = false;
                SetStatus(T("Realtime_Error_BuildSignals", ex.Message));
                return false;
            }
        }

        /// <summary>
        /// 建立信号视图模型：按单位绑定仿射系数，并刷新枚举表。
        /// </summary>
        private static SignalViewModel CreateSignal(MonitorModel monitor, SignalModel model)
        {
            var affine = monitor.FindAffineByUnit(model.Unit);
            if (affine != null)
            {
                model.Affine = affine;
            }

            model.BuildReferences();

            // AlwaysUpdate 保证后台解析始终写入 Value（不受界面页签 App.isAnalysis 影响）。
            return new SignalViewModel(model) { AlwaysUpdate = true };
        }

        /// <summary>
        /// 历史故障位定义（与 XML 中 0x0703 的 Table 一致）。
        /// </summary>
        private static ValueTable CreateHistoricalFaultTable()
        {
            var table = new ValueTable();
            table.Items.AddRange(new[]
            {
                new ValueItem { Key = 0, Value = "None" },
                new ValueItem { Key = 1, Value = "Duration" },
                new ValueItem { Key = 2, Value = "OverVoltage" },
                new ValueItem { Key = 4, Value = "UnderVoltage" },
                new ValueItem { Key = 8, Value = "OverCurrent" },
                new ValueItem { Key = 16, Value = "OpenPhase" },
                new ValueItem { Key = 32, Value = "DriverProtection" },
                new ValueItem { Key = 64, Value = "McuOverTemp" },
                new ValueItem { Key = 128, Value = "MotorOverTemp" },
                new ValueItem { Key = 256, Value = "Encoder" },
                new ValueItem { Key = 512, Value = "McuTempSensor" },
                new ValueItem { Key = 1024, Value = "MotorTempSensor" },
                new ValueItem { Key = 2048, Value = "SoftwareError" },
                new ValueItem { Key = 4096, Value = "StartUp" },
                new ValueItem { Key = 8192, Value = "LockedRotor" },
                new ValueItem { Key = 16384, Value = "Mosfet" },
            });
            table.Update();
            return table;
        }

        /// <summary>
        /// 当前故障位定义（与 XML 中 0x0722 的 Table 一致）。
        /// </summary>
        private static ValueTable CreateCurrentFaultTable()
        {
            var table = new ValueTable();
            table.Items.AddRange(new[]
            {
                new ValueItem { Key = 0, Value = "None" },
                new ValueItem { Key = 1, Value = "Duration" },
                new ValueItem { Key = 2, Value = "OverVoltage" },
                new ValueItem { Key = 4, Value = "UnderVoltage" },
                new ValueItem { Key = 8, Value = "OverCurrent" },
                new ValueItem { Key = 16, Value = "OpenPhase" },
                new ValueItem { Key = 32, Value = "DriverProtection" },
                new ValueItem { Key = 64, Value = "McuOverTemp" },
                new ValueItem { Key = 128, Value = "MotorOverTemp" },
                new ValueItem { Key = 256, Value = "Encoder" },
                new ValueItem { Key = 512, Value = "McuTempSensor" },
                new ValueItem { Key = 1024, Value = "MotorTempSensor" },
                new ValueItem { Key = 2048, Value = "SoftwareError" },
                new ValueItem { Key = 4096, Value = "StartUp" },
            });
            table.Update();
            return table;
        }

        // ===== 上报链路启动/停止 =====

        /// <summary>
        /// 建立周期上报：切换扩展会话 → 复位旧定义 → 0x2C 定义动态 DID → 0x2A 启动快速上报 → 起接收/解析/刷新任务。
        /// </summary>
        /// <returns>0 成功；其它为失败。</returns>
        public async Task<int> StartAsync()
        {
            if (!IsLoaded && !BuildSignals())
            {
                SetStatus(T("Realtime_Error_SignalsMissing"));
                return -1;
            }

            // 先清理上一次的任务与上报，避免重复定义。
            await StopAsync(false);

            int result = 0;

            Log.Information($"===== 启动蓝牙自动上报：动态 DID=0x{DYNAMIC_DID:X4}，周期帧首字节 Pid=0x{(byte)(DYNAMIC_DID & 0xFF):X2}，进度 P2={P2MaxMs}ms =====");

            if (!_uds.Running)
            {
                result = await _uds.StartAsync();
                if (result != 0)
                {
                    Log.Error($"打开 UDS 协议栈失败，返回 {result}");
                    SetStatus(T("Realtime_Error_OpenUds"));
                    return result;
                }
                Log.Information("UDS 协议栈已启动");
            }
            else
            {
                Log.Information("UDS 协议栈已在运行，复用现有实例");
            }

            // 周期上报帧的首字节就是动态 DID 的低字节（0xE3），协议栈据此把帧分流到周期通道。
            _uds.Pid = (byte)(DYNAMIC_DID & 0xFF);

            // 放宽 P2/P2*：蓝牙链路的往返 + 控制器处理时间经常超过默认 1500ms，
            // 否则 0x2C/0x2A 容易被误判成“超时失败”。
            try
            {
                _uds.SetParameter<int>(Uds.UDS_P2_MAX, P2MaxMs, true);
                _uds.SetParameter<int>(Uds.UDS_P2_STAR, P2StarMs, true);
            }
            catch (Exception ex)
            {
                Log.Warning("设置 UDS P2 参数失败，继续使用默认值：" + ex.Message);
            }

            SetStatus(T("Realtime_Status_Starting"));

            // 等链路与控制器就绪（主工程打开 UDS 后同样先等 1 秒再发 10 03）
            Log.Information($"等待链路/控制器就绪 {StackReadyDelayMs}ms 后切换扩展会话");
            await Task.Delay(StackReadyDelayMs);

            // 1) 切换扩展诊断会话（失败不终止流程，但把原因记录下来，供后续失败定位）
            SetStatus(T("Realtime_Status_Session"));
            var session = await EnsureExtendedSessionAsync();
            if (session.ok)
            {
                Log.Information("扩展诊断会话（0x10 0x03）已确认");
            }
            else
            {
                Log.Warning("切换扩展诊断会话未确认：" + session.detail);
            }

            // 2) 复位旧的周期/动态定义（结果不参与判定，与主工程一致）
            Log.Information("复位旧的周期上报(0x2A STOP)与动态 DID 定义(0x2C CLEAR)");
            await ResetPeriodDidAsync();

            await Task.Delay(StepDelayMs);

            // 3) 定义动态 DID
            SetStatus(T("Realtime_Status_Defining"));
            var define = await DefineDynamicDidAsync();
            if (define.rc != 0)
            {
                Log.Warning("定义动态 DID 失败：" + define.detail);
                SetStatus(T("Realtime_Error_Define2c"), define.detail, true);
                return -1;
            }

            await Task.Delay(StepDelayMs);
            Log.Information($"动态 DID 定义完成");

            // 4) 启动周期上报：FAST → MEDIUM → SLOW 依次尝试，并记录失败原因
            SetStatus(T("Realtime_Status_Start2a"));
            var start = await StartPeriodDidAsync();
            if (start.rc != 0)
            {
                Log.Warning("启动周期上报失败：" + start.detail);
                SetStatus(T("Realtime_Error_Start2a"), start.detail, true);
                return -1;
            }

            // 5) 接收 → 解析 → 界面刷新
            _cts = new CancellationTokenSource();
            _channel = Channel.CreateBounded<Pdu>(new BoundedChannelOptions(2000)
            {
                SingleReader = true,
                SingleWriter = true,
                FullMode = BoundedChannelFullMode.DropOldest
            });

            var token = _cts.Token;

            Log.Information("接收/解析/界面刷新三个后台任务已启动，等待 ECU 推送周期帧");

            // 接收循环：只负责把 ECU 主动推送的周期帧入队
            _rxTask = Task.Run(async () =>
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        var pdu = await _uds.ReceivePeriodicPduAsync(token);
                        if (pdu == null) continue;

                        if (!_firstFrameLogged)
                        {
                            _firstFrameLogged = true;
                            Log.Information("收到首帧周期上报：" + Hex(pdu.Data));
                        }

                        await _channel.Writer.WriteAsync(pdu, token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "接收周期 PDU 失败");
                    }
                }
            });

            // 解析循环：Service2A + 动态 DID 解析出各信号值
            _service2a = new Service2a();
            _service2a.Ids = new byte[] { (byte)(DYNAMIC_DID & 0xFF) };
            _service2a.ParsePayload = reader =>
            {
                var timestamp = (int)(_service2a?.Response?.Timestamp ?? 0);
                while (reader.BaseStream.Position < reader.BaseStream.Length)
                {
                    _dynamicDid.ParseResponse(timestamp, reader);
                }
                return 0;
            };

            var service2a = _service2a;
            _parseTask = Task.Run(async () =>
            {
                try
                {
                    await foreach (var pdu in _channel.Reader.ReadAllAsync(token))
                    {
                        try
                        {
                            service2a.ParseResponse(pdu);
                            lock (_sync)
                            {
                                ReportCount++;
                                _lastRxTick = Environment.TickCount64;

                                if (ReportCount == 1)
                                {
                                    Log.Information($"首帧解析结果：转速 {MotorSpeedText} RPM，母线电流 {BusCurrentText} A，" +
                                                    $"电机温度 {MotorTempText} ℃，电控温度 {McuTempText} ℃，" +
                                                    $"历史故障 {FaultHistory?.Text}，当前故障 {FaultCurrent?.Text}");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Log.Error(ex, "解析周期 PDU 失败");
                        }
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    Log.Error(ex, "周期 PDU 解析任务异常");
                }
            });

            // 界面刷新：节流后在 UI 线程通知绑定
            _uiTask = Task.Run(async () =>
            {
                using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(UiRefreshIntervalMs));
                try
                {
                    while (await timer.WaitForNextTickAsync(token))
                    {
                        var dispatcher = Application.Current?.Dispatcher;
                        if (dispatcher == null) continue;

                        _ = dispatcher.BeginInvoke(new Action(() =>
                        {
                            RaiseAllSignalTexts();
                            OnPropertyChanged(nameof(FrameText));
                            Updated?.Invoke(this, EventArgs.Empty);
                        }));
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    Log.Error(ex, "自动上报界面刷新任务异常");
                }
            });

            IsRunning = true;
            SetStatus(T("Realtime_Status_Running", start.modeText));
            OnPropertyChanged(nameof(IsRunning));

            return 0;
        }

        /// <summary>
        /// 停止自动上报（停 0x2A、清 0x2C、结束三个后台任务）。
        /// </summary>
        /// <param name="notify">是否更新界面状态文本。</param>
        public async Task StopAsync(bool notify = true)
        {
            var wasRunning = IsRunning || _cts != null;

            Log.Information($"停止自动上报（notify={notify}，wasRunning={wasRunning}）");

            try
            {
                _cts?.Cancel();
            }
            catch { }

            if (wasRunning && _uds.Running)
            {
                try
                {
                    // 先停周期上报，再清定义
                    var service2a = new Service2a();
                    service2a.Mode = Service2a.STOP;
                    service2a.Ids = new byte[] { (byte)(DYNAMIC_DID & 0xFF) };
                    await _uds.Request(service2a.BuildRequest());

                    var service2c = new Service2c();
                    service2c.Id = DYNAMIC_DID;
                    service2c.Subfunc = Service2c.CLEAR_DEFINITION;
                    service2c.SourceDataIds = new List<SourceDataId>() { new SourceDataId() { Id = DYNAMIC_DID } };
                    await _uds.Request(service2c.BuildRequest());
                    Log.Information("已发送 0x2A STOP 与 0x2C CLEAR，周期上报已复位");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "停止周期上报失败");
                }
            }

            foreach (var task in new[] { _rxTask, _parseTask, _uiTask })
            {
                if (task == null) continue;
                try
                {
                    await Task.WhenAny(task, Task.Delay(500));
                }
                catch { }
            }

            _rxTask = null;
            _parseTask = null;
            _uiTask = null;
            _service2a = null;
            _channel = null;
            _firstFrameLogged = false;
            _cts?.Dispose();
            _cts = null;

            lock (_sync)
            {
                ReportCount = 0;
            }

            IsRunning = false;
            OnPropertyChanged(nameof(IsRunning));
            OnPropertyChanged(nameof(FrameText));

            if (notify)
            {
                SetStatus(T("Realtime_Status_Stopped"));
            }

            Log.Information("自动上报已停止，后台任务与通道已释放");
        }

        // ===== 协议交互 =====

        /// <summary>
        /// 复位周期 DID 与动态 DID 定义（与主工程一致：结果不影响后续流程）。
        /// </summary>
        private async Task ResetPeriodDidAsync()
        {
            var count = 0;
            do
            {
                try
                {
                    var service2a = new Service2a();
                    service2a.Mode = Service2a.STOP;
                    service2a.Ids = new byte[] { (byte)(DYNAMIC_DID & 0xFF) };
                    var pdu = await _uds.Request(service2a.BuildRequest());
                    if (pdu != null && service2a.ParseResponse(pdu) == 0) break;
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "复位周期 DID 失败");
                }
                count++;
            } while (count < 3);

            count = 0;
            do
            {
                try
                {
                    var service2c = new Service2c();
                    service2c.Id = DYNAMIC_DID;
                    service2c.Subfunc = Service2c.CLEAR_DEFINITION;
                    service2c.SourceDataIds = new List<SourceDataId>() { new SourceDataId() { Id = DYNAMIC_DID } };
                    var pdu = await _uds.Request(service2c.BuildRequest());
                    if (pdu != null && service2c.ParseResponse(pdu) == 0) break;
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "清除动态 DID 定义失败");
                }
                count++;
            } while (count < 3);
        }

        /// <summary>
        /// 用 0x2C 把 6 个信号定义成一次上报（源 DID + 偏移 + 长度）。
        /// </summary>
        private async Task<(int rc, string detail)> DefineDynamicDidAsync()
        {
            _dynamicDid.Clear();

            foreach (var signal in new[] { MotorSpeed, BusCurrent, MotorTemp, McuTemp, FaultHistory, FaultCurrent })
            {
                if (signal == null) continue;
                _dynamicDid.AddSignal(signal);
            }

            string lastDetail = T("Realtime_Err_Timeout");

            for (var attempt = 1; attempt <= 3; attempt++)
            {
                var service2c = new Service2c();
                service2c.Id = DYNAMIC_DID;
                service2c.Subfunc = Service2c.DEFINE_BY_IDENTIFIER;
                service2c.BuildPayload = writer => _dynamicDid.BuildRequest(writer);

                var pdu = await RequestAsync(service2c, "0x2C");

                if (attempt == 1)
                {
                    Log.Information("0x2C 定义请求：" + Hex(service2c.BuildRequest().Data));
                }

                if (pdu?.Data != null && service2c.ParseResponse(pdu) == 0)
                {
                    return (0, string.Empty);
                }

                lastDetail = Describe("0x2C", pdu);
                Log.Warning($"0x2C 定义动态 DID 第 {attempt} 次未成功：{lastDetail}");

                if (attempt < 3)
                {
                    // 极可能被控制器切回了默认会话，重新进扩展会话再定义
                    await EnsureExtendedSessionAsync();
                    await Task.Delay(StepDelayMs);
                }
            }

            return (-1, lastDetail);
        }

        /// <summary>
        /// 用 0x2A 启动动态 DID 的周期上报。
        /// 先试 FAST_RATE，失败依次回退 MEDIUM_RATE / SLOW_RATE（部分控制器只支持固定档位）。
        /// </summary>
        private async Task<(int rc, byte mode, string modeText, string detail)> StartPeriodDidAsync()
        {
            (byte mode, string text)[] modes =
            {
                (Service2a.FAST_RATE, "FAST"),
                (Service2a.MEDIUM_RATE, "MEDIUM"),
                (Service2a.SLOW_RATE, "SLOW"),
            };

            string lastDetail = T("Realtime_Err_Timeout");

            foreach (var (mode, text) in modes)
            {
                for (var attempt = 1; attempt <= 2; attempt++)
                {
                    var service2a = new Service2a();
                    service2a.Mode = mode;
                    service2a.Ids = new byte[] { (byte)(DYNAMIC_DID & 0xFF) };

                    Log.Information($"0x2A 请求（{text}）：" + Hex(service2a.BuildRequest().Data));

                    var pdu = await RequestAsync(service2a, "0x2A");

                    if (pdu?.Data != null && service2a.ParseResponse(pdu) == 0)
                    {
                        Log.Information($"0x2A 周期上报已启动：{text}，响应 {BitConverter.ToString(pdu.Data).Replace('-', ' ')}");
                        return (0, mode, text, string.Empty);
                    }

                    lastDetail = Describe("0x2A", pdu);
                    Log.Warning($"0x2A({text}) 第 {attempt} 次未成功：{lastDetail}");

                    if (attempt < 2)
                    {
                        await EnsureExtendedSessionAsync();
                        await Task.Delay(StepDelayMs);
                    }
                }

                // 换档前确认会话，避免因会话掉线把“档位不支持”误当成失败
                await EnsureExtendedSessionAsync();
            }

            return (-1, 0, string.Empty, lastDetail);
        }

        /// <summary>
        /// 切换到扩展诊断会话（0x10 0x03），最多重试 3 次。
        /// </summary>
        private async Task<(bool ok, string detail)> EnsureExtendedSessionAsync()
        {
            string lastDetail = T("Realtime_Err_Timeout");

            for (var attempt = 1; attempt <= 3; attempt++)
            {
                var service10 = new Service10();
                service10.Subfunc = Service10.EXTENDED_DIAG_SESSION;

                var pdu = await RequestAsync(service10, "0x10");

                if (pdu?.Data != null && pdu.Data[0] == 0x50 && service10.ParseResponse(pdu) == 0)
                {
                    return (true, string.Empty);
                }

                lastDetail = Describe("0x10", pdu);
                Log.Warning($"切换扩展会话第 {attempt} 次未成功：{lastDetail}");

                if (attempt < 3) await Task.Delay(StepDelayMs);
            }

            return (false, lastDetail);
        }

        /// <summary>
        /// 发送一条诊断请求，异常一律吞掉并转成 null 响应。
        /// </summary>
        private async Task<Pdu?> RequestAsync(DiagService service, string tag)
        {
            try
            {
                var pdu = await _uds.Request(service.BuildRequest());

                if (pdu == null)
                {
                    Log.Warning($"{tag} 无响应（超时或链路未就绪，UDS.Running={_uds.Running}）");
                }

                return pdu;
            }
            catch (Exception ex)
            {
                Log.Error(ex, $"{tag} 请求发送异常");
                return null;
            }
        }

        /// <summary>
        /// 把报文转成便于阅读的十六进制串。
        /// </summary>
        private static string Hex(byte[]? data)
        {
            return data == null ? "<空>" : BitConverter.ToString(data).Replace('-', ' ');
        }

        /// <summary>
        /// 把一次交互结果翻译成可读的失败原因（负响应 NRC / 超时 / 异常响应）。
        /// </summary>
        private static string Describe(string tag, Pdu? pdu)
        {
            if (pdu?.Data == null || pdu.Data.Length == 0)
            {
                return T("Realtime_Err_NoResponse", tag);
            }

            var hex = Hex(pdu.Data);

            if (pdu.Data[0] == 0x7F && pdu.Data.Length >= 3)
            {
                return T("Realtime_Err_Rejected", tag, pdu.Data[2].ToString("X2"), NrcText(pdu.Data[2]), hex);
            }

            return T("Realtime_Err_BadResponse", tag, hex);
        }

        /// <summary>
        /// 常见负响应码的中文含义。
        /// </summary>
        private static string NrcText(byte nrc)
        {
            switch (nrc)
            {
                case 0x10: return T("Nrc_10");
                case 0x11: return T("Nrc_11");
                case 0x12: return T("Nrc_12");
                case 0x13: return T("Nrc_13");
                case 0x21: return T("Nrc_21");
                case 0x22: return T("Nrc_22");
                case 0x24: return T("Nrc_24");
                case 0x25: return T("Nrc_25");
                case 0x26: return T("Nrc_26");
                case 0x31: return T("Nrc_31");
                case 0x33: return T("Nrc_33");
                case 0x35: return T("Nrc_35");
                case 0x36: return T("Nrc_36");
                case 0x37: return T("Nrc_37");
                case 0x70: return T("Nrc_70");
                case 0x72: return T("Nrc_72");
                case 0x78: return T("Nrc_78");
                case 0x7E: return T("Nrc_7E");
                case 0x7F: return T("Nrc_7F");
                default: return T("Nrc_Unknown");
            }
        }

        // ===== 显示与通知 =====

        private static string FormatValue(SignalViewModel? signal)
        {
            var value = signal?.Value;
            if (value == null) return "--";

            switch (value)
            {
                case float f:
                    return f.ToString("0.##", CultureInfo.InvariantCulture);
                case double d:
                    return d.ToString("0.##", CultureInfo.InvariantCulture);
                case Int16 s:
                    return s.ToString(CultureInfo.InvariantCulture);
                case UInt16 u:
                    return u.ToString(CultureInfo.InvariantCulture);
                case byte b:
                    return b.ToString(CultureInfo.InvariantCulture);
                default:
                    return value.ToString() ?? "--";
            }
        }

        private void RaiseAllSignalTexts()
        {
            OnPropertyChanged(nameof(MotorSpeedText));
            OnPropertyChanged(nameof(BusCurrentText));
            OnPropertyChanged(nameof(MotorTempText));
            OnPropertyChanged(nameof(McuTempText));
        }

        /// <summary>
        /// 取本地化文案（跟随 CurrentUICulture，与界面 util:Lang 同一套资源）。
        /// </summary>
        private static string T(string key, params object[] args)
        {
            var text = Resources.Strings.ResourceManager.GetString(key) ?? key;
            return args == null || args.Length == 0 ? text : string.Format(text, args);
        }
        private void SetStatus(string text, string detail = "", bool isError = false)
        {
            StatusText = text;
            DetailText = detail ?? string.Empty;
            HasError = isError && !string.IsNullOrEmpty(DetailText);
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(DetailText));
            OnPropertyChanged(nameof(HasError));
        }

        /// <summary>
        /// 属性变更通知（后台线程调用时切回 UI 线程）。
        /// </summary>
        private void OnPropertyChanged(string propertyName)
        {
            var handler = PropertyChanged;
            if (handler == null) return;

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(new Action(() => handler(this, new PropertyChangedEventArgs(propertyName))));
            }
            else
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
