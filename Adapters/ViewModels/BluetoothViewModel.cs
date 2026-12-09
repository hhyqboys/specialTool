using Serilog;
using Sumarte.Adapters.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.Mvvm.Commands;
using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using System.Windows.Input;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;

namespace Sumarte.Adapters.ViewModels
{

    public class BluetoothViewModel : ViewModel<Models.SumartBluetoothAdapter>
    {

        /// <summary>
        /// Gets or sets the running state of the device.
        /// </summary>
        public bool Running
        {
            get => Model?.Running ?? false;
            set
            {
                if (Model != null) Model.Running = value;
                OnPropertyChanged(nameof(Running));
            }
        }

        /// <summary>
        /// Gets or sets the list of Bluetooth addresses.
        /// </summary>
        public List<BluetoothInfo> BluetoothAddresses
        {
            get => _bluetoothAddresses;
            set
            {
                _bluetoothAddresses = value;
                OnPropertyChanged(nameof(BluetoothAddresses));
            }
        }

        // ===== 扫码枪 / MAC 直连 =====

        /// <summary>
        /// 把扫码枪读到的 MAC 归一化成 AA:BB:CC:DD:EE:FF。
        /// 支持 12 位纯十六进制（扫码枪常规输出，不带冒号），也容忍带冒号、短横线或空格的写法。
        /// 位数不足或含非十六进制字符时返回 null。
        /// </summary>
        public static string? NormalizeMac(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;

            var hex = new StringBuilder(12);
            foreach (char c in text)
            {
                if (Uri.IsHexDigit(c))
                {
                    hex.Append(char.ToUpperInvariant(c));
                }
                else if (c == ':' || c == '-' || c == ' ' || c == '.' || char.IsWhiteSpace(c))
                {
                    continue;
                }
                else
                {
                    return null;
                }
            }

            if (hex.Length != 12) return null;

            return string.Join(":", Enumerable.Range(0, 6).Select(i => hex.ToString(i * 2, 2)));
        }

        /// <summary>
        /// 由归一化的 MAC 计算 BLE 原始地址（ulong）。
        /// </summary>
        public static ulong ParseMac(string formattedMac)
        {
            return Convert.ToUInt64(formattedMac.Replace(":", string.Empty), 16);
        }

        /// <summary>
        /// 按 MAC 找到已扫描到的设备信息；没扫到就按地址新建一条，
        /// 供 SumartBluetoothAdapter.StartAsync 里的 FromBluetoothAddressAsync 直连使用。
        /// </summary>
        public BluetoothInfo ResolveDevice(string formattedMac)
        {
            ulong address = ParseMac(formattedMac);

            var existing = _slaveDevices.FirstOrDefault(d => d.BluetoothAddress == address);
            if (existing != null)
            {
                return existing;
            }

            var info = new BluetoothInfo
            {
                Name = "扫码设备",
                Address = formattedMac,
                BluetoothAddress = address,
            };

            Log.Information($"扫码直连设备：{info}");
            return info;
        }

        /// <summary>
        /// 扫描到的从机设备列表。用 ObservableCollection，扫描到新设备时界面立即出现。
        /// </summary>
        public ObservableCollection<BluetoothInfo> SlaveDevices => _slaveDevices;

        public BluetoothInfo SelectedSlaveDevInfo
        {
            get => Model?.SelectedSlaveDevInfo ?? _selectedSlaveDevInfo;
            set
            {
                _selectedSlaveDevInfo = value;
                if (Model != null && value != null)
                {
                    Model.SelectedSlaveDevInfo = value;
                    BluetoothInfo.macAddress = value.Address;
                }
                else
                {
                    BluetoothInfo.macAddress = string.Empty;
                }
                OnPropertyChanged(nameof(SelectedSlaveDevInfo));
            }
        }

        /// <summary>
        /// 扫描状态（true 表示当前没有在扫描；沿用原有语义，供下拉框可用性绑定）。
        /// </summary>
        public bool IsScanning
        {
            get => _isScanning;
            set
            {
                _isScanning = value;
                OnPropertyChanged(nameof(IsScanning));
            }
        }

        public bool IsDeviceEditable
        {
            get => _isEditable;
            set
            {
                _isEditable = value;
                OnPropertyChanged(nameof(IsDeviceEditable));
            }
        }

        /// <summary>
        /// Gets or sets the broadcast state of the device.
        /// </summary>
        public bool IsBroadcast
        {
            get => Model?.IsBroadcast ?? false;
            set
            {
                if (Model != null) Model.IsBroadcast = value;
            }
        }

        /// <summary>
        /// 设备在列表中保留的时间：超过该时间没有再次扫描到就自动移除（已连接设备除外）。
        /// </summary>
        private const int DeviceKeepAliveMs = 30000;

        /// <summary>
        /// 清理过期设备的轮询间隔。
        /// </summary>
        private const int SweepIntervalMs = 1000;

        /// <summary>
        /// 手动扫描（点扫描按钮）的持续时间。
        /// </summary>
        private const int ManualScanDurationMs = 3000;

        private bool _isEditable = false;
        private List<BluetoothInfo> _bluetoothAddresses = new List<BluetoothInfo>();
        private readonly ObservableCollection<BluetoothInfo> _slaveDevices = new ObservableCollection<BluetoothInfo>();
        private BluetoothInfo _selectedSlaveDevInfo = new BluetoothInfo();

        /// <summary>
        /// 各设备最后一次被扫描到的时间戳（毫秒），用于 30 秒超时清理。
        /// </summary>
        private readonly Dictionary<ulong, long> _lastSeenTicks = new Dictionary<ulong, long>();
        private readonly object _seenLock = new object();

        private BluetoothLEAdvertisementWatcher? _watcher;
        private bool _isScanning = true;
        private bool _noChangeScan;
        private bool _isBroadcast;

        /// <summary>
        /// 是否处于“选中蓝牙适配器后自动持续扫描”状态。
        /// </summary>
        private bool _autoScan;

        public BluetoothViewModel() : base()
        {
            if (Model == null)
            {
                Model = new Models.SumartBluetoothAdapter();
            }
            Models.SumartBluetoothAdapter.OnScanActionNoChange += async (s, e) =>
            {
                await Task.Delay(3000);
                ScanActionNoChange();
            };
        }

        // ===== 自动扫描（选中蓝牙适配器时启动，切走时停止） =====

        /// <summary>
        /// 选中蓝牙适配器后开始自动扫描：持续扫描、扫描到的设备实时加入列表、
        /// 30 秒内没有再次广播的设备自动移除（已连接的设备保留）。
        /// </summary>
        public void StartAutoScan()
        {
            if (_autoScan) return;

            _autoScan = true;
            Log.Information("已选中蓝牙适配器，开始自动扫描周围设备");

            StartWatcher();

            _ = Task.Run(SweepLoopAsync);
        }

        /// <summary>
        /// 离开蓝牙适配器（切换到其它适配器）时停止自动扫描，并清掉未连接设备。
        /// </summary>
        public void StopAutoScan()
        {
            if (!_autoScan) return;

            _autoScan = false;
            Log.Information("已离开蓝牙适配器，停止自动扫描");

            StopWatcher();

            // 保留当前已连接的设备，其余清空
            OnUiThread(() =>
            {
                var keep = _slaveDevices.Where(IsConnectedDevice).ToList();
                var removed = _slaveDevices.Count - keep.Count;

                lock (_seenLock)
                {
                    _lastSeenTicks.Clear();
                }

                _slaveDevices.Clear();
                foreach (var info in keep)
                {
                    _slaveDevices.Add(info);
                }

                if (removed > 0)
                {
                    Log.Information($"停止扫描，已清空 {removed} 个未连接设备");
                }
            });
        }

        /// <summary>
        /// 周期清理：把 30 秒内没有再次被扫描到的设备从列表移除（已连接的除外）。
        /// </summary>
        private async Task SweepLoopAsync()
        {
            while (_autoScan)
            {
                await Task.Delay(SweepIntervalMs);

                if (!_autoScan) break;

                try
                {
                    var dispatcher = Application.Current?.Dispatcher;
                    if (dispatcher == null) continue;

                    long now = Environment.TickCount64;

                    await dispatcher.InvokeAsync(() =>
                    {
                        if (!_autoScan) return;

                        var expired = new List<BluetoothInfo>();

                        lock (_seenLock)
                        {
                            foreach (var device in _slaveDevices)
                            {
                                if (IsConnectedDevice(device)) continue;

                                if (!_lastSeenTicks.TryGetValue(device.BluetoothAddress, out var last) ||
                                    now - last > DeviceKeepAliveMs)
                                {
                                    expired.Add(device);
                                }
                            }

                            foreach (var device in expired)
                            {
                                _lastSeenTicks.Remove(device.BluetoothAddress);
                            }
                        }

                        foreach (var device in expired)
                        {
                            _slaveDevices.Remove(device);
                        }

                        if (expired.Count > 0)
                        {
                            Log.Debug($"移除 {expired.Count} 个超过 {DeviceKeepAliveMs / 1000}s 未再扫描到的蓝牙设备");
                        }
                    });
                }
                catch (Exception ex)
                {
                    Log.Warning("蓝牙列表自动清理异常：" + ex.Message);
                }
            }
        }

        /// <summary>
        /// 判断设备是否为当前已连接设备（已连接设备不会被 30 秒清理规则移除）。
        /// </summary>
        private bool IsConnectedDevice(BluetoothInfo device)
        {
            if (device == null) return false;
            if (!(Model?.Running ?? false)) return false;

            var selected = SelectedSlaveDevInfo;
            if (selected != null && selected.BluetoothAddress == device.BluetoothAddress) return true;

            return !string.IsNullOrEmpty(BluetoothInfo.macAddress) &&
                   BluetoothInfo.macAddress == device.Address;
        }

        private void StartWatcher()
        {
            try
            {
                try
                {
                    _watcher?.Stop();
                }
                catch { }

                _noChangeScan = false;
                _watcher = new BluetoothLEAdvertisementWatcher
                {
                    ScanningMode = BluetoothLEScanningMode.Active  // Active 模式可获取更多数据，包括名称
                };

                _watcher.Received += OnAdvertisementReceived;
                _watcher.Stopped += OnAdvertisementWatcherStopped;

                _watcher.Start();
                IsScanning = false;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "启动蓝牙扫描失败");
                IsScanning = true;
            }
        }

        private void StopWatcher()
        {
            _noChangeScan = false;

            try
            {
                _watcher?.Stop();
            }
            catch (Exception ex)
            {
                Log.Warning("停止蓝牙扫描异常：" + ex.Message);
            }

            if (_watcher != null)
            {
                try
                {
                    _watcher.Received -= OnAdvertisementReceived;
                    _watcher.Stopped -= OnAdvertisementWatcherStopped;
                }
                catch { }
            }

            _watcher = null;
            IsScanning = true;
        }

        private void OnUiThread(Action action)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                _ = dispatcher.BeginInvoke(action);
            }
        }

        private async void OnAdvertisementReceivedNoCHange(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args) { }

        private void OnAdvertisementReceived(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args)
        {
            string deviceName = args.Advertisement.LocalName;

            if (string.IsNullOrWhiteSpace(deviceName))
            {
                return;
            }

            // 只保留以 sm 开头，忽略大小写
            if (!deviceName.StartsWith("sm", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ulong btAddress = args.BluetoothAddress;
            long now = Environment.TickCount64;

            string addressStr = string.Join(":", BitConverter.GetBytes(btAddress)
                .Reverse()
                .Take(8)
                .Select(b => b.ToString("X2")));

            // 记录本次扫描时间，供 30 秒清理使用
            lock (_seenLock)
            {
                _lastSeenTicks[btAddress] = now;
            }

            var info = new BluetoothInfo
            {
                Name = deviceName,
                Address = addressStr,
                BluetoothAddress = btAddress,
            };

            OnUiThread(() =>
            {
                var existing = _slaveDevices.FirstOrDefault(d => d.BluetoothAddress == btAddress);

                if (existing == null)
                {
                    _slaveDevices.Add(info);
                    Log.Debug($"扫描到蓝牙设备：{info}");

                    if (info.BluetoothAddress == SelectedSlaveDevInfo?.BluetoothAddress)
                    {
                        SelectedSlaveDevInfo = info;
                    }
                }
                else if (!string.Equals(existing.Name, deviceName, StringComparison.Ordinal))
                {
                    // 名称广播有延迟，后续拿到完整名称就更新显示
                    existing.Name = deviceName;
                }
            });
        }

        private void OnAdvertisementWatcherStopped(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementWatcherStoppedEventArgs args)
        {
            if (_watcher == null) return;

            if (!_noChangeScan)
            {
                _watcher.Received -= OnAdvertisementReceived;
            }
            else
            {
                _watcher.Received -= OnAdvertisementReceivedNoCHange;
            }

            _watcher.Stopped -= OnAdvertisementWatcherStopped;
            _watcher = null;
            IsScanning = true;

            if (_autoScan)
            {
                Log.Warning("蓝牙扫描被系统停止（自动扫描状态仍保留）");
            }
        }

        /// <summary>
        /// 手动扫描按钮：在自动扫描状态下点一下即停止扫描，再点一下重新开始。
        /// </summary>
        public ICommand ScanAction => new SyncCommand(sender =>
        {
            _ = Task.Run(async () =>
            {
                if (_autoScan || !IsScanning)
                {
                    _autoScan = false;
                    StopWatcher();
                    return;
                }

                StartWatcher();

                await Task.Delay(ManualScanDurationMs);  // 手动扫描固定时长

                if (!_autoScan && !IsScanning)  // 若用户未手动停止，则自动停止
                {
                    StopWatcher();
                }
            });
        });

        /// <summary>
        /// 静默扫描（不刷新列表），供机型切换后维持连接使用。
        /// </summary>
        public void ScanActionNoChange()
        {
            // 自动扫描已经在持续扫描，不需要再起一个静默扫描覆盖 watcher
            if (_autoScan) return;

            _ = Task.Run(async () =>
            {
                if (!IsScanning)
                {
                    StopWatcher();
                    return;
                }

                try
                {
                    _noChangeScan = true;

                    _watcher = new BluetoothLEAdvertisementWatcher
                    {
                        ScanningMode = BluetoothLEScanningMode.Active
                    };

                    _watcher.Received += OnAdvertisementReceivedNoCHange;
                    _watcher.Stopped += OnAdvertisementWatcherStopped;

                    IsScanning = false;

                    _watcher.Start();
                    await Task.Delay(ManualScanDurationMs);

                    if (!IsScanning)
                    {
                        _watcher?.Stop();
                    }
                }
                catch (Exception ex)
                {
                    Log.Debug($"扫描失败：{ex.Message}");
                    IsScanning = true;
                }
            });
        }
    }
}
