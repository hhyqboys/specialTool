
using MotorStudio.Services;
using Sumarte.Adapters.Models;
using Sumarte.Adapters.ViewModels;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Properties;
using Sumarte.MotorStudio.Services;
using Sumarte.MotorStudio.Views;
using Sumarte.Mvvm.Commands;
using Sumarte.Mvvm.ViewModels;
using Sumarte.Protocols;
using Sumarte.Protocols.Diag;
using Sumarte.Ultilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Navigation;
using System.Xml.Linq;
using Windows.Devices.Bluetooth.Advertisement;

namespace Sumarte.MotorStudio.ViewModels
{
    /// <summary>
    /// The project view mode for motor studio application 
    /// </summary>
    public class MotorStudioViewModel : ProjectViewModel<MotorStudioModel>
    {

        public const UInt16 DID_MCU_FAULT = 0x0703;
        public const UInt16 DID_MCU_CURRENT_FAULT = 0x0722;

        public const UInt16 RID_ACK_FAULT = 0x0202;

        /// <summary>
        /// The singleton uds service.
        /// </summary>
        private UdsService _udsService;

        /// <summary>
        /// 蓝牙周期自动上报服务（实时数据板块 + 底部故障码的数据来源）。
        /// </summary>
        private readonly AutoReportService _autoReport;

        /// <summary>
        /// The monitor view model.
        /// </summary>
        public MonitorViewModel Monitor { get; set; }

        /// <summary>
        /// The firmware view model.
        /// </summary>
        public FirmwareViewModel Firmware { get; set; }
        public OfflineViewModel Offline { get; set; }
        public bool IsFirmware
        {
            get => _isFirmware;
            set
            {
                _isFirmware = value;
                OnPropertyChanged(nameof(IsFirmware));
            }
        }
        public bool IsConfiguration
        {
            get => _isConfiguration;
            set
            {
                _isConfiguration = value;
                OnPropertyChanged(nameof(IsConfiguration));
            }
        }
        public bool IsOffline
        {
            get => _isOffline;
            set
            {
                _isOffline = value;
                OnPropertyChanged(nameof(IsOffline));
            }
        }


        public ToolViewModel Tool { get; set; }
        /// <summary>
        /// The mcu view model.
        /// </summary>
        public McuViewModel Mcu { get; set; }


        /// <summary>
        /// The PID view model.
        /// </summary>
        public PidViewModel Pid { get; set; }

        /// <summary>
        /// The motor view model.
        /// </summary>
        public MotorViewModel Motor { get; set; }


        /// <summary>
        /// 
        /// </summary>
        private readonly McuSecurityService _securityService;

        /// <summary>
        /// The setting view model.
        /// </summary>
        public SettingsViewModel Setting { get; set; }
        #region Adapter variable
        /// <summary>
        /// The uart view model.
        /// </summary>
        public UartViewModel UartAdapter { get; set; }
        /// <summary>
        /// The xa view model.
        /// </summary>
        public XaViewModel XaAdapter { get; set; }

        /// <summary>
        /// The zlg view model.
        /// </summary>
        public ZlgViewModel ZlgAdapter { get; set; }
        /// <summary>
        /// The bluetooth view model.
        /// </summary>
        public BluetoothViewModel BluetoothViewAdapter { get; set; }
        /// <summary>
        /// Default device selection list
        /// </summary>
        public ObservableCollection<string> Items { get; } = new ObservableCollection<string>
        {
            "UART",
            "XA163",
            "Zlg 200U",
            "Bluetooth"
        };

        /// <summary>
        /// Default device selection list
        /// </summary>
        public ObservableCollection<string> SelectMode { get; } = new ObservableCollection<string>
        {
            "CAN",
            "CANFD"
        };

        private int _selectModeIndex = 0;
        public int SelectModeIndex
        {
            get => _selectModeIndex;
            set
            {
                if (_selectModeIndex != value)
                {
                    _selectModeIndex = value;

                    OnPropertyChanged(nameof(SelectModeIndex));
                }
            }
        }

        private int _selectedIndex = -1;
        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                if (_selectedIndex != value)
                {
                    _selectedIndex = value;
                    App.AdapterModel = value;
                    OnPropertyChanged(nameof(SelectedIndex));
                    OnPropertyChanged(nameof(ConnectAction));

                    // 设备类型不再由用户选择（固定走蓝牙扫码直连），
                    // 也不再启动周边设备扫描：连接只按扫码得到的 MAC 直接发起。
                }
                IsDeviceEditable = IsDeviceEditable;
            }
        }
        #endregion

        #region 扫码枪设备输入（MAC 直连）

        /// <summary>
        /// 扫码枪输入框内容。允许 12 位纯十六进制（扫码枪常规输出，不带冒号），
        /// 也容忍带冒号/短横线的写法，统一在连接前归一化。
        /// </summary>
        private string _scannerMacText = string.Empty;
        public string ScannerMacText
        {
            get => _scannerMacText;
            set
            {
                if (_scannerMacText == value) return;
                _scannerMacText = value ?? string.Empty;
                UpdateScannerMacValidation();
                OnPropertyChanged(nameof(ScannerMacText));
            }
        }

        /// <summary>
        /// MAC 校验不通过时的提示文案（为空表示输入合法或还没输入）。
        /// </summary>
        private string _scannerMacError = string.Empty;
        public string ScannerMacError
        {
            get => _scannerMacError;
            private set
            {
                if (_scannerMacError == value) return;
                _scannerMacError = value;
                OnPropertyChanged(nameof(ScannerMacError));
                OnPropertyChanged(nameof(HasScannerMacError));
            }
        }

        /// <summary>
        /// 输入框是否处于校验失败状态（红框 + 红字提示）。
        /// </summary>
        public bool HasScannerMacError => !string.IsNullOrEmpty(_scannerMacError);

        /// <summary>
        /// 输入是否为可直接连接的合法 MAC（12 位十六进制）。
        /// </summary>
        public bool IsScannerMacValid => BluetoothViewModel.NormalizeMac(_scannerMacText) != null;

        /// <summary>
        /// 实时校验 MAC 输入：字符集必须是 0-9 / A-F（允许冒号、短横线、空格作为分隔），
        /// 并且有效十六进制位必须正好 12 位。
        /// </summary>
        private void UpdateScannerMacValidation()
        {
            string error = string.Empty;

            if (!string.IsNullOrWhiteSpace(_scannerMacText))
            {
                int hexCount = 0;
                foreach (char c in _scannerMacText)
                {
                    if (Uri.IsHexDigit(c))
                    {
                        hexCount++;
                    }
                    else if (c != ':' && c != '-' && c != ' ' && c != '.' && !char.IsWhiteSpace(c))
                    {
                        error = "MAC 只能包含 0-9、A-F（允许冒号或短横线分隔）";
                        break;
                    }
                }

                if (error.Length == 0)
                {
                    if (hexCount < 12)
                    {
                        error = $"MAC 需 12 位十六进制，当前 {hexCount} 位";
                    }
                    else if (hexCount > 12)
                    {
                        error = $"MAC 超出 12 位（当前 {hexCount} 位），请删除多余字符";
                    }
                }
            }

            ScannerMacError = error;
            OnPropertyChanged(nameof(IsScannerMacValid));
        }

        /// <summary>
        /// 醒目状态提示的级别，决定提示条配色。
        /// </summary>
        public enum ScannerNoticeKind
        {
            /// <summary>待机 / 已断开，灰色</summary>
            Info,
            /// <summary>连接或升级进行中，橙色</summary>
            Busy,
            /// <summary>连接成功 / 升级完成，绿色</summary>
            Success,
            /// <summary>连接失败 / 升级失败，红色</summary>
            Error,
        }

        private string _scannerNotice = "未连接：请用扫码枪录入设备 MAC 地址";
        private ScannerNoticeKind _scannerNoticeKind = ScannerNoticeKind.Info;

        /// <summary>
        /// 顶栏醒目提示文字（18 号粗体），连接成功/失败/断开、升级完成/失败都写在这里。
        /// </summary>
        public string ScannerNotice
        {
            get => _scannerNotice;
            private set
            {
                if (_scannerNotice == value) return;
                _scannerNotice = value;
                OnPropertyChanged(nameof(ScannerNotice));
            }
        }

        public bool IsScannerNoticeSuccess => _scannerNoticeKind == ScannerNoticeKind.Success;
        public bool IsScannerNoticeError => _scannerNoticeKind == ScannerNoticeKind.Error;
        public bool IsScannerNoticeBusy => _scannerNoticeKind == ScannerNoticeKind.Busy;

        /// <summary>
        /// 更新醒目提示文字与配色。
        /// </summary>
        public void ShowScannerNotice(string text, ScannerNoticeKind kind)
        {
            _scannerNoticeKind = kind;
            OnPropertyChanged(nameof(IsScannerNoticeSuccess));
            OnPropertyChanged(nameof(IsScannerNoticeError));
            OnPropertyChanged(nameof(IsScannerNoticeBusy));
            ScannerNotice = text;
        }

        /// <summary>
        /// 升级完成清空 MAC 后，请求主窗口把输入框重新聚焦成可扫码状态。
        /// </summary>
        public event Action? ScannerInputRefocusRequested;

        /// <summary>
        /// 蓝牙被设备侧/系统被动断开时，请求主窗口停掉“每 2 秒自动重连”。
        /// 设备已经掉线的情况下继续重连只会每 3 秒连一次断一次，把日志和提示刷满。
        /// </summary>
        public event Action? ScannerAutoRetryStopRequested;

        /// <summary>
        /// 当前是否正确接到设备（蓝牙链路已建立）。
        /// </summary>
        public bool IsScannerConnected => BluetoothViewAdapter?.Model?.Running ?? false;

        /// <summary>
        /// 连接建立过程中或已连接时不接受新的扫码输入，避免重复连接。
        /// </summary>
        public bool IsScannerInputEnabled => !IsScannerConnected && (!_scannerBusy || _scannerRetrying);

        /// <summary>
        /// 自动重连进行中：此时不锁输入框，用户可以边重试边改/重扫 MAC。
        /// </summary>
        private bool _scannerRetrying;

        private bool _scannerBusy;

        /// <summary>
        /// 同一 MAC 的重复触发保护：输入框光标/绑定刷新可能让 TextChanged 反复触发，
        /// 1 秒内针对同一地址只真正连一次。
        /// </summary>
        private string? _lastScannerMac;
        private long _lastScannerMacTicks;
        private const int ScannerDuplicateGuardMs = 1000;

        /// <summary>
        /// 顶部不再提供车型下拉后，默认加载第一个可用车型配置，
        /// 让固件升级模块拿到可用的协议栈 / 数据链路配置。
        /// </summary>
        public void EnsureDefaultCarModel()
        {
            if (IsSelectedCarModel) return;
            if (CarModels == null || CarModels.Count == 0) return;

            SelectedCarModelIndex = 0;
        }

        /// <summary>
        /// 扫码枪连接：按 MAC 地址直接建立蓝牙链路，不依赖下拉框里的扫描列表。
        /// </summary>
        /// <param name="formattedMac">已归一化的 MAC（AA:BB:CC:DD:EE:FF）</param>
        /// <returns>true 表示链路已建立</returns>
        public async Task<bool> ConnectByScannerMacAsync(string formattedMac, int retryAttempt = 0)
        {
            // 双保险：入口处再校验一次，非法 MAC 直接拒绝，不会发起连接
            var normalized = BluetoothViewModel.NormalizeMac(formattedMac);
            if (normalized == null)
            {
                ShowScannerNotice("MAC 无效：请重新扫码录入 12 位十六进制地址", ScannerNoticeKind.Error);
                return false;
            }
            formattedMac = normalized;

            if (_scannerBusy)
            {
                return false;
            }

            // 同一地址 1 秒内只连一次，避免输入框 TextChanged 抖动导致的重复连接
            long now = Environment.TickCount64;
            if (_lastScannerMac != null &&
                string.Equals(_lastScannerMac, formattedMac, StringComparison.OrdinalIgnoreCase) &&
                now - _lastScannerMacTicks < ScannerDuplicateGuardMs)
            {
                return false;
            }

            _lastScannerMac = formattedMac;
            _lastScannerMacTicks = now;

            _scannerBusy = true;
            _scannerRetrying = retryAttempt > 0;
            OnPropertyChanged(nameof(IsScannerInputEnabled));

            try
            {
                ShowScannerNotice(retryAttempt > 0
                    ? $"正在重试连接 {formattedMac}（第 {retryAttempt} 次）…"
                    : $"正在连接 {formattedMac} …", ScannerNoticeKind.Busy);

                // 默认设备就是蓝牙（顶部已不再提供设备类型下拉）
                EnsureDefaultCarModel();
                if (SelectedIndex != 3)
                {
                    SelectedIndex = 3;
                }

                // 等待车型配置加载完成（异步加载 XML，通常在 1s 内完成）
                int waited = 0;
                while ((Project == null || Project.BluetoothAdapter == null) && waited < 5000)
                {
                    await Task.Delay(200);
                    waited += 200;
                }

                if (Project == null || Project.BluetoothAdapter == null)
                {
                    ShowScannerNotice("连接失败：车型配置未加载，请重启软件后重试", ScannerNoticeKind.Error);
                    Serilog.Log.Error($"扫码连接失败：车型配置未加载（{formattedMac}）");
                    return false;
                }

                // 已有连接时先断开旧设备，再连新设备
                if (BluetoothViewAdapter?.Model?.Running ?? false)
                {
                    await Monitor.StopAsync();
                    await DisconnectAsync();

                    BluetoothViewAdapter!.Running = false;
                    ConnectionLabel = "Open";
                    IsConnectButtonEnabled = false;
                    IsDeviceEditable = true;
                    OnPropertyChanged(nameof(ConnectionLabel));
                    OnPropertyChanged(nameof(IsScannerConnected));
                }

                // 按 MAC 生成/复用设备信息，StartAsync 内部用 BluetoothLEDevice.FromBluetoothAddressAsync 直连
                var info = BluetoothViewAdapter!.ResolveDevice(formattedMac);
                BluetoothViewAdapter.SelectedSlaveDevInfo = info;

                var result = await ConnectAsync();
                if (result != 0)
                {
                    ShowScannerNotice($"连接失败（返回 {result}）：{formattedMac}，每 2 秒自动重试中，可重新扫码或清空输入框停止", ScannerNoticeKind.Error);
                    IsDeviceEditable = true;
                    OnPropertyChanged(nameof(IsScannerConnected));
                    Serilog.Log.Warning($"扫码连接失败：{formattedMac}，返回 {result}");
                    return false;
                }

                BluetoothViewAdapter.Running = true;
                ConnectionLabel = "Close";
                IsConnectButtonEnabled = true;
                IsDeviceEditable = false;
                SetEditMode(false);

                ShowScannerNotice($"已连接：{formattedMac}", ScannerNoticeKind.Success);
                OnPropertyChanged(nameof(ConnectionLabel));
                OnPropertyChanged(nameof(IsScannerConnected));
                Serilog.Log.Information($"扫码连接成功：{formattedMac}");
                return true;
            }
            catch (Exception ex)
            {
                ShowScannerNotice($"连接异常：{ex.Message}", ScannerNoticeKind.Error);
                Serilog.Log.Error(ex, $"扫码连接异常：{formattedMac}");
                return false;
            }
            finally
            {
                _scannerBusy = false;
                _scannerRetrying = false;
                OnPropertyChanged(nameof(IsScannerInputEnabled));
                OnPropertyChanged(nameof(IsScannerConnected));
            }
        }

        #endregion

        /// <summary>
        /// The label on connection command
        /// </summary>
        public string ConnectionLabel { get; set; } = "Open";

        private int _selectedTabIndex = 0;
        public int SelectedTabIndex
        {
            get => _selectedTabIndex;
            set
            {
                _selectedTabIndex = value;
                Monitor.SelectedTabIndex = value;
                App.isAnalysis = value == 0;
                OnPropertyChanged(nameof(SelectedTabIndex));
            }
        }

        public bool IsDeviceEditable
        {
            get => _isDeviceEditable;
            set
            {
                _isDeviceEditable = value;
                Monitor.IsDeviceEditable = value;
                UartAdapter.IsDeviceEditable = value;
                XaAdapter.IsDeviceEditable = value;
                ZlgAdapter.IsDeviceEditable = value;
                BluetoothViewAdapter.IsDeviceEditable = value;
                OnPropertyChanged(nameof(IsDeviceEditable));
            }
        }

        public bool IsLinkControl
        {
            get => _isLinkControl;
            set
            {
                _isLinkControl = value;
                OnPropertyChanged(nameof(IsLinkControl));
            }
        }
        /// <summary>
        ///  The label on model command
        /// </summary>
        public string ModelLabel { get; set; } = "Control";

        /// <summary>
        /// 
        /// </summary>
#if DEBUG
        private bool _isEditable = true;
#else
        private bool _isEditable = false;
#endif
        private bool _isDeviceEditable = true;

        /// <summary>
        /// 
        /// </summary>
        public bool IsEditable
        {
            get => _isEditable;
            set
            {

                _isEditable = value;
                Monitor.IsEditable = value;
                OnPropertyChanged(nameof(IsEditable));
                OnPropertyChanged(nameof(Monitor.IsEditable));
            }
        }

        /// <summary>
        /// Stores connect button enabled state (default: false)
        /// </summary>
        private bool _isConnectButtonEnabled = false;
        private bool _isLinkControl = false;
        private bool _isStart = false;
        private SignalViewModel _currentFault = new SignalViewModel(new SignalModel() { Id = DID_MCU_CURRENT_FAULT, Name = "MCU CURRENT FAULT", Type = 3, Length = 2, Offset = 1 });
        private SignalViewModel _fault = new SignalViewModel(new SignalModel() { Id = DID_MCU_FAULT, Name = "MCU HISTORICAL FAULT", Type = 3, Length = 2, Offset = 1 });


        /// <summary>
        /// Controls connect button enabled/disabled state, triggers property change
        /// </summary>
        public bool IsConnectButtonEnabled
        {
            get => _isConnectButtonEnabled;
            set
            {
                _isConnectButtonEnabled = value;
                OnPropertyChanged(nameof(IsConnectButtonEnabled));

            }
        }

        public bool isStart
        {
            get => _isStart;
            set
            {
                _isStart = value;
                OnPropertyChanged(nameof(isStart));
                OnPropertyChanged(nameof(ModelAction));
            }
        }
        /// <summary>
        /// Command to switch between control and monitor modes.
        /// - Monitor.IsEditable = true: Control mode
        /// - Monitor.IsEditable = false: Monitor mode
        /// </summary>
        public ICommand ModelAction => new SyncCommand(async p =>
        {
            if (!Monitor.IsControl)
            {
                // Sets edit mode and updates related properties
                SetEditMode(true);
                _ = Task.Run(async () =>
                {
                    if (_udsService.Running)
                    {
                        var _securityService = new McuSecurityService(_udsService);
                        await _securityService.UnlockMCUAsync();
                        var startTime = HighResolutionTimer.Milliseconds;
                        while (Monitor.IsControl && _udsService.Running)
                        {
                            if (HighResolutionTimer.Milliseconds - startTime > 3000)
                            {
                                startTime = HighResolutionTimer.Milliseconds;
                                Service3e service3e = new Service3e();
                                service3e.SubFunction = service3e.SUPPRESS_RESPONSE;
                                Pdu? pdu = service3e.BuildRequest();
                                await _udsService.Request(pdu);
                            }
                            else
                            {
                                await Task.Delay(100);
                            }
                        }
                    }

                });
            }
            else
            {
                // Sets edit mode and updates related properties
                SetEditMode(false);
                if (Monitor.IsEditable)
                {
                    Monitor.IsEditable = false;
                }
                bool isrun = false;
                if (!_udsService.Running)
                {
                    await _udsService.StartAsync();
                    isrun = true;
                }
                Service10 service10 = new Service10();
                service10.Subfunc = Service10.EXTENDED_DIAG_SESSION;
                var request = service10.BuildRequest();
                var response = await _udsService.Request(request);
                if (response == null || service10.ParseResponse(response) != 0)
                {
                    MessageBoxResult megresult = MessageBox.Show("Extended Diagnostic Session failed!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                if (isrun)
                {
                    await _udsService.StopAsync();
                }
            }

            OnPropertyChanged(nameof(ModelLabel));
        }, sender => isStart);


        /// <summary>
        /// Sets edit mode and updates related properties
        /// </summary>
        /// <param name="isControlMode">True for control mode, false for monitoring mode</param>
        private void SetEditMode(bool isControlMode)
        {
            if (_udsService.Running && isControlMode)
            {
                Monitor.IsEditable = isControlMode;
            }
            Monitor.IsControl = isControlMode;
            IsEditable = isControlMode;
            ModelLabel = isControlMode ? "Monitoring" : "Control";
        }



        /// <summary>
        /// TODO:
        /// </summary>
        public ICommand ConnectAction => new AsyncCommand(async p =>
        {
            //if (FileName == "untitled.xml")
            //{
            //    MessageBoxResult megresult = MessageBox.Show("Configuration file not loaded!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            //    return;
            //}
            if (SelectedIndex == -1)
            {
                MessageBoxResult megresult = MessageBox.Show("Please select a device!", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            int result = 0;
            int baudrate;
            int canMode = -1;

            switch (SelectedIndex)
            {
                case 0:
                    if (UartAdapter.Model?.Running ?? false)
                    {
                        // Close the monitor if it already has been started
                        await Monitor.StopAsync();

                        // TODO: Close the firmware if it already has been started.

                        // Disconnect the uart after closing all modules which dependent on the uart.
                        result = await DisconnectAsync();
                        if (result == 0)
                        {
                            // Sets edit mode and updates related properties
                            SetEditMode(false);

                            UartAdapter.Running = false;
                            ConnectionLabel = "Open";
                            IsConnectButtonEnabled = false;
                            IsDeviceEditable = true;
                        }
                    }
                    else
                    {
                        result = await ConnectAsync();
                        if (result == 0)
                        {
                            UartAdapter.Running = true;
                            ConnectionLabel = "Close";
                            IsDeviceEditable = false;
                            IsConnectButtonEnabled = true;
                        }
                    }
                    break;
                case 1:
                    if (XaAdapter.Model?.Running ?? false)
                    {
                        // Close the monitor if it already has been started
                        await Monitor.StopAsync();

                        // TODO: Close the firmware if it already has been started.

                        // Disconnect the uart after closing all modules which dependent on the uart.
                        result = await DisconnectAsync();
                        if (result == 0)
                        {
                            // Sets edit mode and updates related properties
                            SetEditMode(false);

                            XaAdapter.Running = false;
                            ConnectionLabel = "Open";
                            IsConnectButtonEnabled = false;
                            IsDeviceEditable = true;
                        }
                    }
                    else
                    {
                        result = await ConnectAsync();
                        if (result == 0)
                        {
                            XaAdapter.Running = true;
                            ConnectionLabel = "Close";
                            IsDeviceEditable = false;
                            IsConnectButtonEnabled = true;
                        }

                    }
                    break;
                case 2:
                    if (ZlgAdapter.Model?.Running ?? false)
                    {
                        // Close the monitor if it already has been started
                        await Monitor.StopAsync();

                        // TODO: Close the firmware if it already has been started.

                        // Disconnect the uart after closing all modules which dependent on the uart.
                        result = await DisconnectAsync();
                        if (result == 0)
                        {
                            // Sets edit mode and updates related properties
                            SetEditMode(false);

                            ZlgAdapter.Running = false;
                            ConnectionLabel = "Open";
                            IsConnectButtonEnabled = false;
                            IsDeviceEditable = true;
                        }

                    }
                    else
                    {
                        result = await ConnectAsync();
                        if (result == 0)
                        {
                            ZlgAdapter.Running = true;
                            ConnectionLabel = "Close";
                            IsDeviceEditable = false;
                            IsConnectButtonEnabled = true;
                        }

                    }
                    break;
                case 3:
                    if (BluetoothViewAdapter.Model?.Running ?? false)
                    {
                        // Close the monitor if it already has been started
                        await Monitor.StopAsync();

                        // TODO: Close the firmware if it already has been started.

                        // Disconnect the uart after closing all modules which dependent on the uart.
                        result = await DisconnectAsync();
                        if (result == 0)
                        {
                            // Sets edit mode and updates related properties
                            SetEditMode(false);

                            BluetoothViewAdapter.Running = false;
                            ConnectionLabel = "Open";
                            IsConnectButtonEnabled = false;
                            IsDeviceEditable = true;
                        }

                    }
                    else
                    {
                        result = await ConnectAsync();
                        if (result == 0)
                        {
                            BluetoothViewAdapter.Running = true;
                            ConnectionLabel = "Close";
                            IsDeviceEditable = false;
                            IsConnectButtonEnabled = true;
                        }

                    }
                    break;
            }
            if (result != 0)
            {
                result = await DisconnectAsync();
                MessageBox.Show($"Device operation failed", "error", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            if (result == 0 && Properties.Settings.Default.IsLinkControl && IsConnectButtonEnabled && (SelectedIndex > 0 && SelectedIndex < 3))
            {
                await _udsService.StartAsync();
                await Task.Delay(50);
                do
                {
                    if (result == 0 && ConnectionLabel == "Close")
                    {

                        // Attempt to unlock the MCU using UDS Security Access (Service 0x27).
                        // Returns true if unlock was successful, false otherwise.
                        var success = await _securityService.UnlockMCUAsync();
                        if (!success)
                        {
                            break;
                        }

                        byte[] reqData = new byte[4];

                        Service87 service87 = new Service87();
                        service87.Subfunc = Service87.REQUEST;
                        reqData[0] = ChlToCode();
                        canMode = Properties.Settings.Default.CanMode == false ? 0 : 1;
                        reqData[1] = SelectedIndex == 0 ? (byte)0xFF : (byte)canMode;
                        reqData[2] = BaudrateToCode(1);
                        reqData[3] = HighsppedBaudrateToCode();
                        service87.ReqData = reqData;
                        Pdu request = service87.BuildRequest();
                        Pdu? response = await _udsService.Request(request);
                        if (response == null || (result = service87.ParseResponse(response)) != 0) break;

                        service87.Subfunc = (Service87.EXECUTE | 0x80);
                        request = service87.BuildRequest();
                        response = await _udsService.Request(request);

                        await _udsService.StopAsync();
                        switch (SelectedIndex)
                        {
                            case 1:
                                //isCan = SelectModeIndex == 0 ? true : false;
                                //XaAdapter.Model?.xaDatalink.setIsCan(isCan);
                                _udsService.BuildStackFromDatalink(Project.XaAdapter.Datalinks[0], canMode);
                                await XaAdapter.Model!.xaDatalink.StopAsync();
                                baudrate = Properties.Settings.Default.CanMode == false ? Properties.Settings.Default.CanBaudrate : Properties.Settings.Default.CanFDBaudRate;
                                XaAdapter.Model?.xaDatalink.SetParameter<Int32>("baudrate", baudrate, true);
                                XaAdapter.Model?.xaDatalink.SetParameter<UInt32>("CANFD_HIGH_SPEED_BAUDRATE", (UInt32)Properties.Settings.Default.CanFDHighSpeedBaudRate, true);
                                //result = await _uds.StartAsync();
                                result = await XaAdapter.Model!.xaDatalink.StartAsync();
                                if (result == 0)
                                {
                                    XaAdapter.Running = true;
                                    ConnectionLabel = "Close";
                                }

                                break;
                            case 2:
                                //isCan = SelectModeIndex == 0 ? true : false;
                                //ZlgAdapter.Model?.zlgDatalink.setIsCan(isCan);
                                _udsService.BuildStackFromDatalink(Project.ZlgAdapter.Datalinks[0], canMode);
                                //await ZlgAdapter.Model!.zlgDatalink.StopAsync();
                                baudrate = Properties.Settings.Default.CanMode == false ? Properties.Settings.Default.CanBaudrate : Properties.Settings.Default.CanFDBaudRate;
                                ZlgAdapter.Model?.zlgDatalink.SetParameter<Int32>("baudrate", baudrate, true);
                                ZlgAdapter.Model?.zlgDatalink.SetParameter<UInt32>("CANFD_HIGH_SPEED_BAUDRATE", (UInt32)Properties.Settings.Default.CanFDHighSpeedBaudRate, true);
                                //result = await _uds.StartAsync();
                                //await Task.Delay(1000);
                                //result = await ZlgAdapter.Model!.zlgDatalink.StartAsync();
                                if (result == 0)
                                {
                                    ZlgAdapter.Running = true;
                                    ConnectionLabel = "Close";
                                }

                                break;
                        }
                    }
                } while (false);
                await _udsService.StopAsync();
            }
            OnPropertyChanged(nameof(ConnectionLabel));
        }, sender => SelectedIndex != -1);



        #region MonitorViewModel content
        public ICommand RecordLog => new SyncCommand(sender =>
        {
            Monitor.RecordLog.Execute(sender);
            OnPropertyChanged(nameof(Recordstr));
            OnPropertyChanged(nameof(isStore));
        });

        public bool isStore => App.isStore;
        public bool isPause => App.isPause;
        public ICommand ContinueOrPause => new SyncCommand(sender =>
        {
            Monitor.ContinueOrPause.Execute(sender);
            OnPropertyChanged(nameof(ContinueOrPausestr));
            OnPropertyChanged(nameof(isPause));
        }, p =>
        {
            return ((UartAdapter.Running || XaAdapter.Running || ZlgAdapter.Running || BluetoothViewAdapter.Running) && _udsService.Running);
        });
        public string Recordstr => Monitor.Recordstr;
        public string StartOrStopMonitorActionstr
        {
            get
            {
                return !_udsService.Running ? "Start Monitor" : "Stop Monitor";
            }
        }
        public string ContinueOrPausestr => Monitor.ContinueOrPausestr;

        public ICommand StartOrStopMonitorAction => new SyncCommand(sender =>
        {
            if (!_udsService.Running)
            {
                Monitor.StartMonitorAction.Execute(sender);
            }
            else
            {
                Monitor.StopMonitorAction.Execute(sender);
            }
            Monitor._isPause = false;
            SetEditMode(false);
            App.isPause = false;
            OnPropertyChanged(nameof(isPause));
        });

        public bool isRunning => _udsService.Running;
        #endregion
        /// <summary>
        /// Transform the channel to code.
        /// </summary>
        /// <returns></returns>
        private byte ChlToCode()
        {
            byte code = 0;

            switch (SelectedIndex)
            {
                case 0:
                    code = 0x00;
                    break;
                case 1:
                case 2:
                    code = 0x02;
                    break;
            }

            return code;
        }

        /// <summary>
        /// Transform the baudrate to code.
        /// </summary>
        /// <returns></returns>
        private byte BaudrateToCode(byte step)
        {
            byte code = 0;
            int baudrate;

            switch (SelectedIndex)
            {
                case 0:
                    //baudrate = step == 1 ? 115200 : (uint)UartAdapter.Baudrate;
                    switch (Properties.Settings.Default.SerialBaudrate)
                    {
                        case 9600:
                            code = 0x00;
                            break;
                        case 115200:
                            code = 0x03;
                            break;
                        case 921600:
                            code = 0x04;
                            break;
                        default:
                            code = 0xFF;
                            break;
                    }
                    break;
                case 1:
                case 2:
                    baudrate = Properties.Settings.Default.CanMode == false ? Properties.Settings.Default.CanBaudrate : Properties.Settings.Default.CanFDBaudRate;
                    //baudrate = step == 1 ? 500000 : (uint)ZlgAdapter.BaudRate;
                    switch (baudrate)
                    {
                        case 250000:
                            code = 0x11;
                            break;
                        case 500000:
                            code = 0x12;
                            break;
                        default:
                            code = 0xFF;
                            break;
                    }
                    break;
            }

            return code;
        }

        /// <summary>
        /// Transform the highspedd baudrate to code.
        /// </summary>
        /// <returns></returns>
        private byte HighsppedBaudrateToCode()
        {
            byte code = 0;

            switch (SelectedIndex)
            {
                case 0:
                    break;
                case 1:
                case 2:
                    //baudrate = (uint)ZlgAdapter.HighSpeedBaudRate;
                    switch (Properties.Settings.Default.CanFDHighSpeedBaudRate)
                    {
                        case 1000000:
                            code = 0x20;
                            break;
                        case 2000000:
                            code = 0x21;
                            break;
                        default:
                            code = 0xFF;
                            break;
                    }
                    break;
            }

            return code;
        }

        /// <summary>
        /// The default constructor.
        /// </summary>
        public MotorStudioViewModel(
            UdsService udsService,
            AutoReportService autoReport,
            UartViewModel uartAdapter,
            ZlgViewModel zlgAdapter,
            XaViewModel xaAdapter,
            BluetoothViewModel bluetoothAdapter,
            MonitorViewModel monitor,
            MotorViewModel motor,
            McuViewModel mcu,
            FirmwareViewModel firmware,
            OfflineViewModel offline,
            PidViewModel pid,
            ToolViewModel tool,
            SettingsViewModel setting)
        {
            _udsService = udsService;
            _autoReport = autoReport;

            // 底部故障码改用 XML 里定义的信号（0x0703 历史故障 / 0x0722 当前故障），
            // 由周期上报直接刷新，不再依赖“读取故障”按钮。
            if (_autoReport.IsLoaded)
            {
                if (_autoReport.FaultHistory != null) MFault = _autoReport.FaultHistory;
                if (_autoReport.FaultCurrent != null) MCurrentFault = _autoReport.FaultCurrent;
            }
            _autoReport.Updated += (s, e) =>
            {
                OnPropertyChanged(nameof(MFault));
                OnPropertyChanged(nameof(MCurrentFault));
            };

            UartAdapter = uartAdapter;
            ZlgAdapter = zlgAdapter;
            XaAdapter = xaAdapter;
            BluetoothViewAdapter = bluetoothAdapter;
            _securityService = new McuSecurityService(_udsService);
            UartAdapter.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(UartViewModel.Running))
                {
                    OnPropertyChanged(nameof(ContinueOrPause));

                }
            };
            ZlgAdapter.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(ZlgViewModel.Running))
                {
                    OnPropertyChanged(nameof(ContinueOrPause));

                }
            };
            XaAdapter.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(XaViewModel.Running))
                {
                    OnPropertyChanged(nameof(ContinueOrPause));
                }
            };
            BluetoothViewAdapter.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(BluetoothViewAdapter.Running))
                {
                    OnPropertyChanged(nameof(ContinueOrPause));
                }
            };
            if (BluetoothViewAdapter.Model != null)
            {
                SumartBluetoothAdapter.OnUnexpectedDisconnect += async (s, e) =>
                {
                    await DisconnectAsync();
                    var _ = Task.Run(async () =>
                    {

                        await Application.Current.Dispatcher.InvokeAsync(async () =>
                        {
                            App.isPause = false;
                            BluetoothViewAdapter.Running = false;
                            ConnectionLabel = "Open";
                            IsConnectButtonEnabled = false;
                            IsDeviceEditable = true;
                            SetEditMode(false);
                            if (Monitor != null)
                            {
                                await Monitor.StopNoReadAsync();
                                Monitor._isPause = false;
                            }


                        });

                    });
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        // 现场反馈：链路每断一次就弹一个 MessageBox，几秒一个，很快堆满一屏挡住界面。
                        // 改成顶部醒目红条提示，并让主窗口停掉自动重连（设备已掉线，再连也是白连）。
                        ShowScannerNotice("蓝牙已被动断开：请检查设备电源/配对状态后重新扫码连接", ScannerNoticeKind.Error);
                        ScannerAutoRetryStopRequested?.Invoke();
                    });
                    OnPropertyChanged(nameof(ConnectAction));
                };
            }

            _udsService.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(UdsService.Running))
                {
                    OnPropertyChanged(nameof(ContinueOrPause));
                    OnPropertyChanged(nameof(StartOrStopMonitorActionstr));
                    OnPropertyChanged(nameof(isRunning));
                }
            };

            Monitor = monitor;
            Monitor.OnTaskCompleted += async () =>
            {
                await Application.Current.Dispatcher.InvokeAsync(async () =>
                {
                    OnPropertyChanged(nameof(MCurrentFault));
                    OnPropertyChanged(nameof(MFault));
                });
            };
            Monitor.ResetCommandAction += () =>
            {
                Monitor.StopMonitorAction.Execute(null);
                SetEditMode(false);
                if (Monitor.IsEditable)
                {
                    ModelAction.Execute(null);
                }
            };
            Monitor.Startupstatus += (state, isStartup) =>
            {
                isStart = isStartup;
            };
            Firmware = firmware;
            Offline = offline;
            // 升级结束：成功 -> 断开链路 + 清空 MAC + 重新聚焦输入框；失败 -> 只做醒目提示，链路保留方便直接重试
            Firmware.UpgradeFinished += async (success, message) =>
            {
                if (!success)
                {
                    ShowScannerNotice($"升级失败：{message}", ScannerNoticeKind.Error);
                    Serilog.Log.Warning($"固件升级失败：{message}");
                    return;
                }

                await DisconnectAsync();

                App.isPause = false;
                BluetoothViewAdapter.Running = false;
                ConnectionLabel = "Open";
                IsConnectButtonEnabled = false;
                IsDeviceEditable = true;
                SetEditMode(false);
                if (Monitor != null)
                {
                    await Monitor.StopNoReadAsync();
                    Monitor._isPause = false;
                }
                OnPropertyChanged(nameof(ConnectAction));

                // 升级完成：断开链路 -> 清空链接地址 -> 输入框重新进入可扫码状态
                ScannerMacText = string.Empty;
                ShowScannerNotice($"{message.TrimEnd('！')}，已断开连接，请扫描下一台设备 MAC", ScannerNoticeKind.Success);
                OnPropertyChanged(nameof(IsScannerConnected));
                OnPropertyChanged(nameof(IsScannerInputEnabled));
                ScannerInputRefocusRequested?.Invoke();
            };

            Tool = tool;
            Mcu = mcu;
            Motor = motor;
            Setting = setting;
            Pid = pid;
            Pid.ReadAllSignalsCompleted += ReadFaultCommandExecute;
            SelectedIndex = -1;
            SelectModeIndex = 0;
            Setting.RSHUNTChanged += (value) =>
            {
                if (Monitor.Model != null)
                {
                    Monitor.RShunt = (float)value;
                    Tool.RSHUNT = Monitor.RShunt;
                }
            };

            if (Settings.Default.RecentProjects != null)
            {
                // Load the recent project.
                foreach (var project in Settings.Default.RecentProjects)
                {
                    if (project != null)
                    {
                        RecentProjects.Add(project);
                    }
                }

                // Open the newest one.
                if (RecentProjects.Count > 0)
                {
                    OpenRecentAction.Execute(RecentProjects[0]);
                }
                else
                {
                    OpenRecentAction.Execute(null);
                }
            }
            else
            {
                OpenRecentAction.Execute(null);
            }

            OnFileLoadStart += MotorStudioViewModel_OnFileLoadStart;


            // 放在构造函数末尾（Languages 已初始化完成之后）
            CultureInfo target;

            string saved = Settings.Default.Language;          // 已有 using Sumarte.MotorStudio.Properties
            if (!string.IsNullOrEmpty(saved))
            {
                try
                {
                    target = CultureInfo.GetCultureInfo(saved);
                }
                catch (CultureNotFoundException)
                {
                    target = CultureInfo.CurrentUICulture;      // 保存值失效 → 回退系统语言
                }
            }
            else
            {
                target = CultureInfo.CurrentUICulture;          // 从未设置过 → 跟随系统
            }

            for (int i = 0; i < Languages.Count; i++)
            {
                if (Languages[i].TwoLetterISOLanguageName == target.TwoLetterISOLanguageName)
                {
                    _selectedLanguageIndex = i;                  // ⚠ 直接赋字段，别用属性 setter
                    OnPropertyChanged(nameof(SelectedLanguageIndex));
                    break;
                }
            }
        }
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
                    Pdu? repsonse = await (_udsService?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                    if (repsonse != null)
                    {
                        result = service31.ParseResponse(repsonse);
                        if (result == 0)
                        {
                            ReadFaultCommand.Execute(null);
                        }
                    }
                }
            }
            OnPropertyChanged(nameof(MCurrentFault));
            OnPropertyChanged(nameof(MFault));
        });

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
                if (!_udsService.Running)
                {
                    result = -1;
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


            return result;
        }

        public void ReadFaultCommandExecute()
        {
            ReadFaultCommand.Execute(null);
        }
        public ICommand ReadFaultCommand => new AsyncCommand(async sender =>
        {
            int result = 0;

            if (!_udsService.Running)
            {
                await _udsService.StartAsync();
            }

            var service22 = new Service22();
            service22.Id = MFault.Id;
            service22.ParsePayload = (writer) =>
            {
                result = (int)MFault.Parse(0, writer);

                return result;
            };
            Pdu? pdu = await _udsService.Request(service22.BuildRequest());

            if (pdu != null && pdu.Data != null)
            {
                result = service22.ParseResponse(pdu);
                if (result == 0)
                {
                    byte high = pdu.Data[pdu.Data.Length - 2];
                    byte low = pdu.Data[pdu.Data.Length - 1];
                    ushort val = (ushort)((high << 8) | low);
                    MFault.Value = val;
                }
            }
            service22.ParsePayload = null;
            service22.Id = MCurrentFault.Id;
            service22.ParsePayload = (writer) =>
            {
                result = (int)MCurrentFault.Parse(0, writer);
                return result;
            };
            pdu = await _udsService.Request(service22.BuildRequest());
            if (pdu != null && pdu.Data != null)
            {
                result = service22.ParseResponse(pdu);
                if (result == 0)
                {
                    byte high = pdu.Data[pdu.Data.Length - 2];
                    byte low = pdu.Data[pdu.Data.Length - 1];
                    ushort val = (ushort)((high << 8) | low);
                    MCurrentFault.Value = val;
                }
            }
            service22.ParsePayload = null;
            OnPropertyChanged(nameof(MCurrentFault));
            OnPropertyChanged(nameof(MFault));
        });
        public SignalViewModel MFault
        {
            get
            {
                return _fault;
            }
            set
            {
                _fault = value;
                OnPropertyChanged(nameof(MFault));
            }
        }
        public SignalViewModel MCurrentFault
        {
            get
            {
                return _currentFault;
            }
            set
            {
                _currentFault = value;
                OnPropertyChanged(nameof(MCurrentFault));
            }
        }

        /// <summary>
        /// 实时数据（蓝牙周期上报）：电机转速、母线电流、电机温度、电控温度。
        /// 界面上左侧板块直接绑定该服务的文本属性。
        /// </summary>
        public AutoReportService Realtime => _autoReport;


        /// <summary>
        /// This event is triggered when the file load start.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void MotorStudioViewModel_OnFileLoadStart(object? sender, EventArgs e)
        {
            int result = 0;
            switch (SelectedIndex)
            {
                case 0:
                    if (UartAdapter.Model?.Running ?? false)
                    {
                        // Close the monitor if it already has been started
                        await Monitor.StopAsync();

                        // TODO: Close the firmware if it already has been started.

                        // Disconnect the uart after closing all modules which dependent on the uart.
                        result = await DisconnectAsync();
                        if (result == 0)
                        {
                            // Sets edit mode and updates related properties
                            SetEditMode(false);

                            UartAdapter.Running = false;
                            ConnectionLabel = "Open";
                            IsConnectButtonEnabled = false;
                            IsDeviceEditable = true;
                        }
                    }
                    break;
                case 1:
                    if (XaAdapter.Model?.Running ?? false)
                    {
                        // Close the monitor if it already has been started
                        await Monitor.StopAsync();

                        // TODO: Close the firmware if it already has been started.

                        // Disconnect the uart after closing all modules which dependent on the uart.
                        result = await DisconnectAsync();
                        if (result == 0)
                        {
                            // Sets edit mode and updates related properties
                            SetEditMode(false);

                            XaAdapter.Running = false;
                            ConnectionLabel = "Open";
                            IsConnectButtonEnabled = false;
                            IsDeviceEditable = true;
                        }
                    }
                    break;
                case 2:
                    if (ZlgAdapter.Model?.Running ?? false)
                    {
                        // Close the monitor if it already has been started
                        await Monitor.StopAsync();

                        // TODO: Close the firmware if it already has been started.

                        // Disconnect the uart after closing all modules which dependent on the uart.
                        result = await DisconnectAsync();
                        if (result == 0)
                        {
                            // Sets edit mode and updates related properties
                            SetEditMode(false);

                            ZlgAdapter.Running = false;
                            ConnectionLabel = "Open";
                            IsConnectButtonEnabled = false;
                            IsDeviceEditable = true;
                        }
                    }
                    break;
                case 3:
                    if (BluetoothViewAdapter.Model?.Running ?? false)
                    {
                        // Close the monitor if it already has been started
                        await Monitor.StopAsync();

                        // TODO: Close the firmware if it already has been started.

                        // Disconnect the uart after closing all modules which dependent on the uart.
                        result = await DisconnectAsync();
                        if (result == 0)
                        {
                            BluetoothViewAdapter.Running = false;
                            ConnectionLabel = "Open";
                            IsConnectButtonEnabled = false;
                            IsDeviceEditable = true;
                            // Sets edit mode and updates related properties
                            SetEditMode(false);
                        }
                    }
                    break;
            }
            OnPropertyChanged(nameof(ConnectionLabel));
        }



        /// <summary>
        /// The method is used to save the recent projects.
        /// </summary>
        public override void SaveRecentProject()
        {
            Settings.Default.RecentProjects = new StringCollection();
            foreach (var project in RecentProjects)
            {
                Settings.Default.RecentProjects.Add(project);
            }

            Settings.Default.Save();
        }


        public override void openSettingWindows()
        {
            // 创建新窗口并设置 TabControl 为内容
            Window newWindow = new Window
            {
                Title = "Setting",
                Width = 800,
                Height = 600,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.CanResize
            };
            newWindow.DataContext = Setting;
            newWindow.Content = new Views.SettingsVierw();
            newWindow.Show();
        }

        /// <summary>
        /// The method is used to save the projects.
        /// </summary>
        public override void SaveProject()
        {
            string conversion = $"""
                /**
                 * Copyright (c) 2025 Sumarte Technology Co.,Ltd. All right reserved.
                 *
                 * @file	mc_conversion.h
                 * @author	edcer@sumarte.com
                 * @date	4/15/2025
                 * @brief	The file includes the proper parameter conversion on the base of stdlib
                 *			for the first driver.
                 */

                #ifndef __MC_CONVERSION_H__
                #define __MC_CONVERSION_H__

                //#include "mc_math.h"
                #include "mc_motor.h"
                #include "mc_driver.h"
                #include "mc_power_stage.h"

                /**
                 * CPU and ADC peripheral clock config
                 */
                #define SYSCLK_FREQ                     {Mcu?.Model?.SYSCLK_FREQ}L
                #define	TIM_CLOCK_DIVIDER               {Mcu?.Model?.TIM_CLOCK_DIVIDER}
                #define ADV_TIM_CLK_MHZ                 {Mcu?.Model?.ADV_TIM_CLK_MHZ} /**< Advance timer clock Actual TIM clock including timer clock divider. */
                #define ADC_CLK_MHZ                     {Mcu?.Model?.ADC_CLK_MHZ}
                #define VBUS_SW_FILTER_BW_FACTOR        {Mcu?.Model?.VBUS_SW_FILTER_BW_FACTOR}
                #define ADC_TRIG_CONV_LATENCY_CYCLES    {Mcu?.Model?.ADC_TRIG_CONV_LATENCY_CYCLES:F1}
                #define ADC_SAR_CYCLES                  {Mcu?.Model?.ADC_SAR_CYCLES:F1}

                /**
                 * Current conversion from Ampere unit to 16 bit digit. 
                 */
                #define	ADC_REFERENCE_VOLTAGE           {Mcu?.Model?.ADC_REFERENCE_VOLTAGE:F1}
                #define CURRENT_CONV_FACTOR             (uint16_t)((65536.0*RSHUNT*AMPLIFICATION_GAIN)/ADC_REFERENCE_VOLTAGE)
                #define CURRENT_CONV_FACTOR_INV         (1.0/((65536.0*RSHUNT*AMPLIFICATION_GAIN)/ADC_REFERENCE_VOLTAGE))
                #define NOMINAL_CURRENT                 (NOMINAL_CURRENT_A * CURRENT_CONV_FACTOR)
                #define MAX_READABLE_CURRENT            (ADC_REFERNCE_VOLTAGE/(2*RSHUNT*AMPLIFICATION_GAIN))

                /**
                 * Control frequencies and delaies
                 */
                #define TF_REGULATION_RATE              (uint32_t)((uint32_t)(PWM_FREQUENCY)/(REGULATION_EXECUTION_RATE)) /* TF: torque and flux */
                #define TF_REGULATION_RATE_SCALED       (uint16_t)((uint32_t)(PWM_FREQUENCY)/(REGULATION_EXECUTION_RATE*PWM_FREQ_SCALING))

                /* DPP_CONV_FACTOR is introduce to compute the righ DPP with TF_REGULARTOR_SCALED */
                #define DPP_CONV_FACTOR                 (65536/PWM_FREQ_SCALING)

                /* Current conversion from Ampere unit to 16bit digit */
                #define ID_DEMAG                        (ID_DEMAG_A*CURRENT_CONV_FACTOR)
                #define IQMAX                           (IQMAX_A*CURRENT_CONV_FACTOR)
                #define REP_COUNTER                     (uint16_t)((REGULATION_EXECUTION_RATE * 2u) - 1u)
                #define DEFAULT_TORQUE_COMPONENT        (DEFAULT_TORQUE_COMPONENT_A * CURRENT_CONV_FACTOR)
                #define DEFAULT_FLUX_COMPONENT          (DEFAULT_FLUX_COMPONENT_A * CURRENT_CONV_FACTOR)				
                #define SYS_TICK_FREQUENCY              (uint16_t){Mcu?.Model?.SYS_TICK_FREQUENCY} /**< 0.5ms */
                #define MEDIUM_FREQUENCY_TASK_RATE      (uint16_t)POSITION_LOOP_FREQUENCY_HZ

                /**
                 * Voltage conversions. Th suffix D means digital
                 */
                #define OVERVOLTAGE_THRESHOLD_D         (uint16_t)(OV_VOLTAGE_THRESHOLD_V*65535/(ADC_REFERENCE_VOLTAGE / VBUS_PARTITIONING_FACTOR))
                #define OVERVOLTAGE_THRESHOLD_LOW_D     (uint16_t)(OV_VOLTAGE_THRESHOLD_V*65535/(ADC_REFERENCE_VOLTAGE / VBUS_PARTITIONING_FACTOR))
                #define UNDERVOLTAGE_THRESHOLD_D        (uint16_t)(UD_VOLTAGE_THRESHOLD_V*65535/(ADC_REFERENCE_VOLTAGE / VBUS_PARTITIONING_FACTOR))
                #define OV_TEMPERATURE_THRESHOLD_D      0 /* TODO */
                #define OV_TEMPERATURE_HYSTERESIS_D     0 /* TODO */

                #define ALIGNMENT_ANGLE_S16             (int16_t)(ALIGNMENT_ANGLE_DEG * 65536u / 360)
                #define FINAL_I_ALIGNMENT               (uint16_t)(FINAL_I_ALIGNMENT_A * CURRENT_CONV_FACTOR)

                /**
                 * Timer for PWM generation and current sensing parameters
                 */
                #define PWM_PERIOD_CYCLES               (uint16_t)(((uint32_t)ADV_TIM_CLK_MHZ*(uint32_t)1000000u/((uint32_t)(PWM_FREQUENCY)))&(uint16_t)0xFFFE)
                #define DEADTIME_NS                     HW_DEAD_TIME_NS

                /**
                 * Motor ADC timing.
                 */
                #define TW_AFTER                        ((uint16_t)(((DEADTIME_NS+MAX_TNTR_NS)*ADV_TIM_CLK_MHZ)/1000UL))
                                                        /**< The hardware dead time expressed with timer clock. */
                #define TW_BEFORE                       ((uint16_t)((ADC_TRIG_CONV_LATENCY_CYCLES + ADC_SAMPLING_CYCLES)\
                                                            *ADV_TIM_CLK_MHZ) / ADC_CLK_MHZ  + 1u)
                #define HTMIN                           {Mcu?.Model?.HTMIN} /* Required for main.c compilation only, CCR4 is overwritten at runtime */
                #define TEMP_SW_FILTER_BW_FACTOR        {Mcu?.Model?.TEMP_SW_FILTER_BW_FACTOR} /* TODO */

                #define PQD_CONVERSION_FACTOR           (float)(((1.732*ADC_REFERENCE_VOLTAGE)/(RSHUNT*AMPLIFICATION_GAIN))/65536.0f)

                #define SAMPLING_CYCLE_CORRECTION       {Mcu?.Model?.SAMPLING_CYCLE_CORRECTION:F1} /* Add half cycle required by STM32G431RBTx ADC */

                /**
                 * Encoder timer motor
                 */
                #define PUSLE_NBR                       ((4 * (ENCODER_PPR)) - 1)
                #define ENC_IC_FILTER                   {Mcu?.Model?.ENC_IC_FILTER}

                /**
                 * MMI Table Motor 1 MAX_MODULATION_86_PERCENT
                 */
                #define MAX_MODULE                      (uint16_t)((20 * 32768)/100)

                #endif /* __MC_CONVERSION_H__ */

                /************************ Copyright (c) 2025 Sumarte Technology *****END OF FILE****/

                """;

            string motor = $"""
                /**
                 * Copyright (c) 2025 Sumarte Technology Co.,Ltd. All right reserved.
                 *
                 * @file	mc_motor.h
                 * @author	edcer@sumarte.com
                 * @date	4/15/2025
                 * @brief	The file contains the parameters need for the motor control sdk in
                 *			order to configure the motor to driver
                 */

                #ifndef __MC_MOTOR_H__
                #define __MC_MOTOR_H__

                /************************* Motor Electrical Parameters ***********************/
                #define POLE_PAIR_NUM			{Motor?.Model?.POLE_PAIR_NUM} 			/**< Number of motor pole pairs. */
                #define RS						{Motor?.Model?.RS:F1}		/**< Stator resistance, 0hm. */
                #define LS						{Motor?.Model?.LS:F6}	/**< Stator inductance, H. For I-PMSM (internal) it is equal to Lq. */

                /* When using Id = 0, NOMINAL_CURRENT is utilized to saturate the output of the
                   PID for speed regulation (i.e. reference torque).
                   Transformation of real currents (A) into int16_t format must be done accordingly with
                   formula:
                   Phase current (int16_t 0-to-peak) = (Phase current (A 0-to-peak)* 32767 * Rshunt *
                                                       *Amplifying network gain)/(MCU supply voltage/2)
                */

                #define MOTOR_MAX_SPEED_RPM		{Motor?.Model?.MOTOR_MAX_SPEED_RPM}		/**< Maximum rated speed. */
                #define MOTOR_VOLTAGE_CONST		{Motor?.Model?.MOTOR_VOLTAGE_CONST:F1}			/**< Voltages RMS ph-ph/kRPM. It is used to calculate the back electrical force with formula E = Kv * n */
                #define NOMINAL_CURRENT_A		{Motor?.Model?.NOMINAL_CURRENT_A:F1}
                #define ID_DEMAG_A				{Motor?.Model?.ID_DEMAG_A:F1}		/**< Demagnetization current. */

                /*************************** Motor Sensor Parameters *************************/
                #define ENCODER_PPR				{Motor?.Model?.ENCODER_PPR}			/**< Number of pulses per revolution. */

                #endif /* __MC_MOTOR_H__ */

                /************************ Copyright (c) 2025 Sumarte Technology *****END OF FILE****/
                
                """;

            string power_Stage = $"""
                /**
                 * Copyright (c) 2025 Sumarte Technology Co.,Ltd. All right reserved.
                 *
                 * @file	power_stage.h
                 * @author	edcer@sumarte.com
                 * @date	4/15/2025
                 * @brief	
                 */

                #ifndef __POWER_STAGE_H__
                #define __POWER_STAGE_H__

                /**
                 * PWM drivering signal section.
                 */
                #define HW_DEAD_TIME_NS					{Mcu?.Model?.HW_DEAD_TIME_NS} /**< Dead-time inserted by HW if low side signals are not used. */

                /**
                 * Bus voltage sensing section.
                 */
                #define VBUS_PARTITIONING_FACTOR		{Mcu?.Model?.VBUS_PARTITIONING_FACTOR:F2}
                #define NOMINAL_BUS_VOLTAGE_V			{Motor?.Model?.NOMINAL_BUS_VOLTAGE_V}

                /**
                 * Current reading parameters section. 
                 */
                #define THREE_SHUNT
                #define RSHUNT							{Mcu?.Model?.RSHUNT:F2} /*10m ohm*/
                #define AMPLIFICATION_GAIN				({Mcu?.Model?.AMPLIFICATION_GAIN:F1}) /*33/2*/

                /**
                 * Nosie parameters
                 */
                #define TNOIS_NS						{Mcu?.Model?.TNOIS_NS}
                #define TRISE_NS						{Mcu?.Model?.TRISE_NS}
                #define	MAX_TNTR_NS						TRISE_NS

                /**
                 * Temperature sensing section.
                 * V[V]=V0+dV/DT[V/Celsius]*(T-T0)[Celsius]
                 */
                #define V0_V							{Motor?.Model?.V0_V:F3}	/**< In voltage. */
                #define T0_C							{Motor?.Model?.T0_C}		/**< In Celsius degress. */
                #define dV_dT							{Motor?.Model?.dV_dT:F3}	/**< V/Celsius degress. */
                #define T_MAX							{Motor?.Model?.T_MAX}		/**< Sensor measured temperature at maximum power stage working temperature, Celsius degress. */

                #endif /* __POWER_STAGE_H__ */

                /************************ Copyright (c) 2025 Sumarte Technology *****END OF FILE****/
                
                """;

            string driver = $"""
                /**
                 * Copyright (c) 2025 Sumarte Technology Co.,. All right reserved.
                 *
                 * @file	mc_driver.h
                 * @author	edcer@sumarte.com
                 * @date	4/15/2025
                 * @brief	The file contains the parameters needed for the motor control sdk in
                 *			order to configure a motor driver.
                 */

                #ifndef __MC_DRIVER_H__
                #define __MC_DRIVER_H__

                #include "mc_type.h"

                /*****************************Driver Setting Section**************************/

                /**
                 * Speed measurement setting.
                 */
                #define MAX_APPLICATION_SPEED_RPM			{Motor?.Model?.MAX_APPLICATION_SPEED_RPM} /*!< rpm, mechanical */
                #define MIN_APPLICATION_SPEED_RPM			{Motor?.Model?.MIN_APPLICATION_SPEED_RPM} /*!< rpm, mechanical, absolute value */
                #define SS_MEAS_ERRORS_BEFORE_FAULTS		{Mcu?.Model?.SS_MEAS_ERRORS_BEFORE_FAULTS} /*!< Number of speed measurement errors before main sensor goes in fault */
                #define POSITION_LOOP_FREQUENCY_HZ			(uint16_t){Mcu?.Model?.POSITION_LOOP_FREQUENCY_HZ} /*!< Execution rate of position control regulation loop (Hz) */

                /**
                 * Encoder
                 */
                #define ENC_AVRG_FIFO_DEPTH					{Mcu?.Model?.ENC_AVRG_FIFO_DEPTH} /*!< depth of the FIFO used to average mechanical speed in 0.1Hz resolution */

                /* PWM generation and current reading. */
                #define PWM_FREQUENCY						{Mcu?.Model?.PWM_FREQUENCY}
                #define PWM_FREQ_SCALING					{Mcu?.Model?.PWM_FREQ_SCALING}
                #define LOW_SIDE_SIGNALS_ENABLING

                /* Torque and flux regulation loops. */
                #define REGULATION_EXECUTION_RATE			{Mcu?.Model?.REGULATION_EXECUTION_RATE} /**< FOC execution rate in number of PWM cycles. */
                #define ISR_FREQUENCY_HZ					(PWM_FREQUENCY/REGULATION_EXECUTION_RATE)

                #define IQMAX_A								{Motor?.Model?.IQMAX_A:F1}
                #define DEFAULT_CONTROL_MODE				{Mcu?.Model?.DEFAULT_CONTROL_MODE}
                #define DEFAULT_TARGET_SPEED_RPM			{Motor?.Model?.DEFAULT_TARGET_SPEED_RPM}
                #define DEFAULT_TARGET_SPEED_UNIT           (DEFAULT_TARGET_SPEED_RPM*SPEED_UNIT/U_RPM)
                #define DEFAULT_TORQUE_COMPONENT_A			{Motor?.Model?.DEFAULT_TORQUE_COMPONENT_A}	
                #define DEFAULT_FLUX_COMPONENT_A			{Motor?.Model?.DEFAULT_FLUX_COMPONENT_A}

                /* Gains value for torque and flux control loops. */
                #define PID_TORQUE_KP_DEFAULT				{Mcu?.Model?.PID_TORQUE_KP_DEFAULT}
                #define PID_TORQUE_KI_DEFAULT				{Mcu?.Model?.PID_TORQUE_KI_DEFAULT}
                #define PID_TORQUE_KD_DEFAULT				{Mcu?.Model?.PID_TORQUE_KD_DEFAULT}
                #define PID_FLUX_KP_DEFAULT					{Mcu?.Model?.PID_FLUX_KP_DEFAULT}
                #define PID_FLUX_KI_DEFAULT					{Mcu?.Model?.PID_FLUX_KI_DEFAULT}
                #define PID_FLUX_KD_DEFAULT					{Mcu?.Model?.PID_FLUX_KD_DEFAULT}

                /* Torque and flux control loop gains dividers. */
                #define PID_TORQUE_KP_DIV					{Mcu?.Model?.PID_TORQUE_KP_DIV}
                #define PID_TORQUE_KI_DIV					{Mcu?.Model?.PID_TORQUE_KI_DIV}
                #define PID_TORQUE_KD_DIV					{Mcu?.Model?.PID_TORQUE_KD_DIV}
                #define PID_FLUX_KP_DIV						{Mcu?.Model?.PID_FLUX_KP_DIV}
                #define PID_FLUX_KI_DIV						{Mcu?.Model?.PID_FLUX_KI_DIV}
                #define PID_FLUX_KD_DIV						{Mcu?.Model?.PID_FLUX_KD_DIV}
                #define PID_TORQUE_KP_DIV_LOG				{Mcu?.Model?.PID_TORQUE_KP_DIV_LOG}
                #define PID_TORQUE_KI_DIV_LOG				{Mcu?.Model?.PID_TORQUE_KI_DIV_LOG}
                #define PID_TORQUE_KD_DIV_LOG				{Mcu?.Model?.PID_TORQUE_KD_DIV_LOG}
                #define PID_FLUX_KP_DIV_LOG					{Mcu?.Model?.PID_FLUX_KP_DIV_LOG}
                #define PID_FLUX_KI_DIV_LOG					{Mcu?.Model?.PID_FLUX_KI_DIV_LOG}
                #define PID_FLUX_KD_DIV_LOG					{Mcu?.Model?.PID_FLUX_KD_DIV_LOG}
                #define PID_TORQUE_DIFF_TERM_ENABLING		{Mcu?.Model?.PID_TORQUE_DIFF_TERM_ENABLING}
                #define PID_FLUX_DIFF_TERM_ENABLING			{Mcu?.Model?.PID_FLUX_DIFF_TERM_ENABLING}

                /* Gains value for speed control loops. */
                #define PID_SPEED_KP_DEFAULT				({Mcu?.Model?.PID_SPEED_KP_DEFAULT}/(SPEED_UNIT/10))	/**< for 01Hz unit. */
                #define PID_SPEED_KI_DEFAULT				({Mcu?.Model?.PID_SPEED_KI_DEFAULT}/(SPEED_UNIT/10))	/**< for 01Hz unit. */
                #define PID_SPEED_KD_DEFAULT				({Mcu?.Model?.PID_SPEED_KD_DEFAULT}/(SPEED_UNIT/10)) 	/**< for 01Hz unit. */

                /* Dividers value for speed control loops. */
                #define PID_SPEED_KP_DIV					{Mcu?.Model?.PID_SPEED_KP_DIV}
                #define PID_SPEED_KI_DIV					{Mcu?.Model?.PID_SPEED_KI_DIV}
                #define PID_SPEED_KD_DIV					{Mcu?.Model?.PID_SPEED_KD_DIV}
                #define PID_SPEED_KP_DIV_LOG				{Mcu?.Model?.PID_SPEED_KP_DIV_LOG}
                #define PID_SPEED_KI_DIV_LOG				{Mcu?.Model?.PID_SPEED_KI_DIV_LOG}
                #define PID_SPEED_KD_DIV_LOG				{Mcu?.Model?.PID_SPEED_KD_DIV_LOG}
                #define PID_SPEED_DIFF_TERM_ENABLING		{Mcu?.Model?.PID_SPEED_DIFF_TERM_ENABLING}

                /* Gains value for position control loops. */
                #define PID_POS_KP_DEFAULT					{Mcu?.Model?.PID_POS_KP_DEFAULT}
                #define PID_POS_KI_DEFAULT					{Mcu?.Model?.PID_POS_KI_DEFAULT}
                #define PID_POS_KD_DEFAULT					{Mcu?.Model?.PID_POS_KD_DEFAULT}

                /* Dividers value fore position control loops. */
                #define PID_POS_KP_DIV						{Mcu?.Model?.PID_POS_KP_DIV}
                #define PID_POS_KI_DIV						{Mcu?.Model?.PID_POS_KI_DIV}
                #define PID_POS_KD_DIV						{Mcu?.Model?.PID_POS_KD_DIV}

                /* Divider value for position control loops. */
                #define PID_POS_KP_DIV_LOG					{Mcu?.Model?.PID_POS_KP_DIV_LOG}
                #define PID_POS_KI_DIV_LOG					{Mcu?.Model?.PID_POS_KI_DIV_LOG}
                #define PID_POS_KD_DIV_LOG					{Mcu?.Model?.PID_POS_KD_DIV_LOG}
                #define PID_POS_ANGLE_STEP					{Mcu?.Model?.PID_POS_ANGLE_STEP:F1}
                #define PID_POS_MOV_DURATION				{Mcu?.Model?.PID_POS_MOV_DURATION:F1}
                #define POS_LOOP_FREQ_HZ


                /* Dividers value fore flux weak control loops. */
                #define PID_FWC_KP_DIV						{Mcu?.Model?.PID_FWC_KP_DIV}
                #define PID_FWC_KI_DIV						{Mcu?.Model?.PID_FWC_KI_DIV}
                #define PID_FWC_KD_DIV						{Mcu?.Model?.PID_FWC_KD_DIV}
                
                /* Divider value for flux weak control loops. */
                #define PID_FWC_KP_DIV_LOG					{Mcu?.Model?.PID_FWC_KP_DIV_LOG}
                #define PID_FWC_KI_DIV_LOG					{Mcu?.Model?.PID_FWC_KI_DIV_LOG}
                #define PID_FWC_KD_DIV_LOG					{Mcu?.Model?.PID_FWC_KD_DIV_LOG}

                /****************************** Protection Section **************************/
                #define OV_VOLTAGE_THRESHOLD_V				{Mcu?.Model?.OV_VOLTAGE_THRESHOLD_V}	/**< Over-voltage threshold */
                #define UD_VOLTAGE_THRESHOLD_V				{Mcu?.Model?.UD_VOLTAGE_THRESHOLD_V}
                #define OV_TEMPERATURE_THRESHOULD
                #define OV_TEMPERATURE_HYSTERESIS

                /****************************** Start-up Parameters **************************/
                /* Encode alignment. */
                #define ALIGNMENT_DURATION					{Mcu?.Model?.ALIGNMENT_DURATION} /**< milliseconds */
                #define ALIGNMENT_ANGLE_DEG					{Motor?.Model?.ALIGNMENT_ANGLE_DEG}	/**< degress [0...359] */
                #define FINAL_I_ALIGNMENT_A					{Motor?.Model?.FINAL_I_ALIGNMENT_A:F1}	/**< s16A */
                #define TRANSITION_DURATION					{Mcu?.Model?.TRANSITION_DURATION} 	/**< Switch over duration, ms. */

                /**
                 * Current sensing
                 */
                #define VBUS_SAMPLING_TIME					ADC_SAMPLETIME_47CYCLES_5
                #define ADC_SAMPLING_CYCLES					(6 + SAMPLING_CYCLE_CORRECTION)

                #endif /* __MC_DRIVER_H__ */

                /************************ Copyright (c) 2025 Sumarte Technology *****END OF FILE****/
                
                """;

            string path = Path.GetDirectoryName(FileName) ?? "";

            File.WriteAllText(path + "\\mc_conversion.h", conversion);
            File.WriteAllText(path + "\\mc_motor.h", motor);
            File.WriteAllText(path + "\\mc_power_stage.h", power_Stage);
            File.WriteAllText(path + "\\mc_driver.h", driver);
        }


        public ObservableCollection<CultureInfo> Languages { get; } = new()
        {
            new CultureInfo("zh-CN"),
            new CultureInfo("en-US"),

        };
        private int _selectedLanguageIndex;
        private bool _isOffline;
        private bool _isConfiguration;
        private bool _isFirmware;

        public int SelectedLanguageIndex
        {
            get => _selectedLanguageIndex;
            set
            {
                if (_selectedLanguageIndex == value) return;
                _selectedLanguageIndex = value;
                OnPropertyChanged(nameof(SelectedLanguageIndex));
                if (value >= 0 && value < Languages.Count)
                    ApplyLanguage(Languages[value]);
            }
        }
        /// <summary>切换语言：改线程文化并刷新界面</summary>
        private void ApplyLanguage(CultureInfo culture)
        {
            // 1. 保存到用户设置
            Sumarte.MotorStudio.Properties.Settings.Default.Language = culture.Name;
            Sumarte.MotorStudio.Properties.Settings.Default.Save();

            // 2. 重启程序使语言生效（先启动新实例，再退出当前实例，避免窗口闪断）
            System.Windows.Forms.Application.Restart();
            Application.Current.Shutdown();
        }


        /// <summary>
        /// The project has been updated.
        /// </summary>
        public override void OnProjectUpdated()
        {
            // Update the adapter view with adapter model
            UartAdapter.Model = Project.UartAdapter;
            ZlgAdapter.Model = Project.ZlgAdapter;
            XaAdapter.Model = Project.XaAdapter;
            BluetoothViewAdapter.Model = Project.BluetoothAdapter;
            // Update the monitor view with monitor model
            Monitor.Model = Project.Monitor;
            OnPropertyChanged(nameof(Monitor));

            // Update the firmware view with firmware model
            Firmware.Model = Project.Firmware;
            IsFirmware = Project.IsFirmware;
            Offline.Model = Project.Offline;
            IsConfiguration = Project.IsConfiguration;
            IsOffline = Project.IsOffline;
            Offline.IsHallSelfLearning = Project.Offline.IsHallSelfLearning;
            Offline.IsMotorAlignment = Project.Offline.IsMotorAlignment;
            Offline.IsTurnCalibration = Project.Offline.IsTurnCalibration;
            OnPropertyChanged(nameof(Firmware));
            OnPropertyChanged(nameof(Offline));

            // Update the mcu view with mcu model
            Mcu.Model = Project.Mcu;
            OnPropertyChanged(nameof(Mcu));


            // Update the pid view with mcu model
            Pid.ReadAllSignalsCompleted -= ReadFaultCommandExecute;
            Pid.Model = Project.Mcu;
            Pid.ReadAllSignalsCompleted += ReadFaultCommandExecute;
            OnPropertyChanged(nameof(Pid));
           

            // Update the motor view with motor model
            Motor.Model = Project.Motor;
            OnPropertyChanged(nameof(Motor));

            // Update the adapter view with adapter model.
            UartAdapter.Model = Project.UartAdapter;
            ZlgAdapter.Model = Project.ZlgAdapter;
            XaAdapter.Model = Project.XaAdapter;
            BluetoothViewAdapter.Model = Project.BluetoothAdapter;
            UartAdapter.ScanAction.Execute(null);

            // 扫码直连模式下不做周边设备扫描，连接只按录入的 MAC 发起
            BluetoothViewAdapter.StopAutoScan();
            //BluetoothAdapter.ScanAction.Execute(null);
            OnPropertyChanged(nameof(UartAdapter));
            OnPropertyChanged(nameof(ZlgAdapter));
            OnPropertyChanged(nameof(XaAdapter));
            OnPropertyChanged(nameof(BluetoothViewAdapter));
            if (Monitor.Model != null)
            {
                Setting.RSHUNT = Monitor.RShunt;
            }
        }

        /// <summary>
        /// The method is used to start the protocol stack and listen on it.
        /// </summary>
        /// <returns></returns>
        public async Task<int> ConnectAsync()
        {

            int result = -1;


            switch (SelectedIndex)
            {
                case 0:
                    _udsService.BuildStackFromDatalink(Project.UartAdapter.Datalinks[0]);
                    if (UartAdapter.PortName != null && UartAdapter._devInfos.ContainsValue(UartAdapter.PortName))
                    {
                        result = await (UartAdapter.Model?.StartAsync() ?? Task.FromResult(-1));
                    }

                    break;
                case 1:
                    _udsService.BuildStackFromDatalink(Project.XaAdapter.Datalinks[0], SelectModeIndex);
                    result = await (XaAdapter.Model?.StartAsync() ?? Task.FromResult(-1));
                    break;
                case 2:
                    _udsService.BuildStackFromDatalink(Project.ZlgAdapter.Datalinks[0], SelectModeIndex);

                    if (ZlgAdapter.Model != null)
                    {
                        result = await ZlgAdapter.Model.StartAsync();
                    }
                    else
                    {
                        result = -1;
                    }
                    break;
                case 3:
                    _udsService.BuildStackFromDatalink(Project.BluetoothAdapter.Datalinks[0], SelectModeIndex);

                    if (BluetoothViewAdapter.Model != null)
                    {
                        result = await BluetoothViewAdapter.Model.StartAsync();
                    }
                    else
                    {
                        result = -1;
                    }

                    // 蓝牙链路建立成功后，立即启动周期上报（0x2C 定义动态 DID + 0x2A FAST_RATE），
                    // 之后界面上的实时数据完全由 ECU 主动上报刷新，无需再点“读取”。
                    // 本分支是“升级工具”：连上设备后只保持一条干净的 UDS 链路用于刷写，
                    // 不再启动周期自动上报（0x2C 定义动态 DID + 0x2A FAST_RATE）。
                    // 那些 0x2A/0x2C 会和编程会话抢链路、把 ECU 从正常模式带偏，
                    // 现场升级后“复位完就再也连不上”就是这么被搅乱的。
                    if (result == 0)
                    {
                        Serilog.Log.Information("蓝牙链路已建立（升级工具模式）：跳过周期自动上报，链路只用于固件升级");
                    }
                    else
                    {
                        Serilog.Log.Warning($"蓝牙链路启动失败（返回 {result}）");
                    }
                    break;
            }

            return result;
            //return await (UartAdapter.Model?.StartAsync() ?? Task.FromResult(-1));
        }

        /// <summary>
        /// The method is used to stop the protocol stack and listening.
        /// </summary>
        /// <returns></returns>
        public async Task<int> DisconnectAsync()
        {
            int result = -1;
            bool wasConnected = IsScannerConnected;

            // 断开前先停掉周期自动上报，避免 ECU 继续推送、以及 0x2A/0x2C 落在已关闭的链路上
            await _autoReport.StopAsync();

            switch (SelectedIndex)
            {
                case 0:
                    result = await (UartAdapter.Model?.StopAsync() ?? Task.FromResult(-1));
                    break;
                case 1:
                    result = await (XaAdapter.Model?.StopAsync() ?? Task.FromResult(-1));
                    break;
                case 2:
                    result = await (ZlgAdapter.Model?.StopAsync() ?? Task.FromResult(-1));
                    break;
                case 3:
                    result = await (BluetoothViewAdapter.Model?.StopAsync() ?? Task.FromResult(-1));
                    break;
            }
            //await(UartAdapter.Model?.StopAsync() ?? Task.FromResult(-1))

            if (wasConnected)
            {
                ShowScannerNotice("已断开连接：请重新扫码连接设备", ScannerNoticeKind.Info);
                OnPropertyChanged(nameof(IsScannerConnected));
                OnPropertyChanged(nameof(IsScannerInputEnabled));
            }

            return result;
        }


    }
}