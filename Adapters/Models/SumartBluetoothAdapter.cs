using Serilog;
using Sumarte.Protocols;
using Sumarte.Protocols.Bluetoolth;
using Sumarte.Protocols.Uart;
using Sumarte.Protocols.Zlg;
using Sumarte.Ultilities;
using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Radios;
using Windows.Networking;
using Windows.Storage.Streams;

namespace Sumarte.Adapters.Models
{
    public class SumartBluetoothAdapter : Adapter
    {
        private BluetoothInfo _selectedSlaveDevInfo = new BluetoothInfo();


        [XmlIgnore]
        private readonly Guid serviceUuid = new Guid("80dc952b-012e-c017-ba1e-034cbd6e1938");
        [XmlIgnore]
        private readonly Guid rxUuid = new Guid("83110e64-3e8f-084a-e868-02f6e43665c9"); // 通知特征（外设 → 主机）
        [XmlIgnore]
        private readonly Guid txUuid = new Guid("366076ab-53c9-1baa-cd9d-380e749806dd"); // 写特征（主机 → 外设）

        [XmlIgnore]
        private readonly Guid newServiceUuid = new Guid("0000FFF0-0000-1000-8000-00805F9B34FB");
        [XmlIgnore]
        private readonly Guid newRxUuid = new Guid("0000FFF1-0000-1000-8000-00805F9B34FB"); // 通知特征（外设 → 主机）
        [XmlIgnore]
        private readonly Guid newTxUuid = new Guid("0000FFF2-0000-1000-8000-00805F9B34FB"); // 写特征（主机 → 外设）

        public SumartBluetoothAdapter()
        {
            Datalinks = new List<Datalink> { new BluetoothDataLink() };

        }
        [XmlIgnore]
        private BluetoothLEDevice? _device;
        [XmlIgnore]
        private GattSession? _session;
        [XmlIgnore]
        private GattDeviceService? _gattService;
        [XmlIgnore]
        public GattCharacteristic? _writeCharacteristic;
        [XmlIgnore]
        public GattCharacteristic? _notifyCharacteristic;
        /// <summary>
        /// BLE广播发布器（核心对象，需保留引用防止被GC回收）
        /// </summary>
        [XmlIgnore]
        private BluetoothLEAdvertisementPublisher? _advertisementPublisher;
        [XmlIgnore]
        private bool handshake = false;


        /// <summary>
        /// 当蓝牙连接意外断开（非通过 StopAsync 方法主动断开）时触发
        /// </summary>
        public static event EventHandler? OnUnexpectedDisconnect;
        public static event EventHandler? OnScanActionNoChange;

        // 用于区分是否为用户主动断开

        [XmlIgnore]
        private bool _isUserInitiatedDisconnect = false;
        private bool _isBroadcast;
        private string DeviceName = "F";

        public BluetoothInfo SelectedSlaveDevInfo
        {
            get => _selectedSlaveDevInfo;
            set
            {
                _selectedSlaveDevInfo = value;
            }
        }

        /// <summary>
        /// Gets or sets the broadcast state of the device.
        /// </summary>
        public bool IsBroadcast
        {
            get => _isBroadcast;
            set
            {
                _isBroadcast = value;
            }
        }
        public override async Task<int> StartAsync()
        {
            int result = 0;
            handshake = false;
            _isUserInitiatedDisconnect = false;

            // TODO: Implement Bluetooth start
            result = await IsBluetoothAdapterNormalAsync() ? 0 : -1;

            // 重连前必须先摘掉旧设备的回调再释放。被 Dispose 的 BluetoothLEDevice 仍可能
            // 补抛一次 ConnectionStatusChanged(Disconnected)，处理器会把这当成“被动断开”，
            // 顺手把刚刚连上的新设备一起清理掉 —— 现场日志里“连上 3.5 秒必断”就是这么来的。
            if (_device != null)
            {
                try { _device.ConnectionStatusChanged -= OnConnectionStatusChanged; } catch { }
                try { _device.Dispose(); } catch { }
                _device = null;
            }

            if (_gattService != null)
            {
                try { _gattService.Dispose(); } catch { }
                _gattService = null;
            }

            DisposeSession();
            _writeCharacteristic = null;
            _notifyCharacteristic = null;
            try
            {
                _device = await BluetoothLEDevice.FromBluetoothAddressAsync(SelectedSlaveDevInfo.BluetoothAddress);
                if (_device == null) return -1;

                // ★ 关键：在这里订阅连接状态变化事件
                _device.ConnectionStatusChanged += OnConnectionStatusChanged;

                // 明确要求系统维持这条连接：默认行为下，如果一段时间不做 GATT 操作，
                // Windows 会在 3~4 秒后自己把链路释放掉，看起来就是“连上就断”。
                try
                {
                    _session = await GattSession.FromDeviceIdAsync(_device.BluetoothDeviceId);
                    if (_session != null)
                    {
                        _session.MaintainConnection = true;
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning($"创建 GattSession 失败（不影响后续服务发现）：{ex.Message}");
                }

                /* Old BLE */
                var servicesResult = await DiscoverServiceAsync(serviceUuid);
                Log.Debug($"服务发现(旧协议 {serviceUuid})：{servicesResult.Status}，服务数 {servicesResult.Services.Count}");
                if (servicesResult.Status == GattCommunicationStatus.Success && servicesResult.Services.Count > 0)
                {
                    //Log.Debug("发现服务");
                    var service = servicesResult.Services[0];
                    _gattService = service;
                    // 发现特征
                    var characteristicsResult = await DiscoverCharacteristicsAsync(service);
                    if (characteristicsResult.Status != GattCommunicationStatus.Success)
                    {
                        return -1;
                    }
                    // Log.Debug("发现特征");
                    foreach (var characteristic in characteristicsResult.Characteristics)
                    {
                        Log.Debug($"{characteristic.Uuid} - {characteristic.CharacteristicProperties}");
                        if (characteristic.Uuid == txUuid && (characteristic.CharacteristicProperties & GattCharacteristicProperties.Write) != 0)
                        {
                            _writeCharacteristic = characteristic;
                            //  Log.Debug($"找到写方法{characteristic.CharacteristicProperties}");
                        }

                        if (characteristic.Uuid == rxUuid && (characteristic.CharacteristicProperties & GattCharacteristicProperties.Notify) != 0)
                        {
                            _notifyCharacteristic = characteristic;

                            // 先挂回调再开通知：反过来的话，设备打开通知后立刻发来的第一帧
                            // （握手种子）有概率落在 await 的空档里，直接被丢掉。
                            _notifyCharacteristic.ValueChanged += OnDataReceived;

                            var status = await _notifyCharacteristic.WriteClientCharacteristicConfigurationDescriptorAsync(
                                GattClientCharacteristicConfigurationDescriptorValue.Notify);

                            if (status != GattCommunicationStatus.Success)
                            {
                                Log.Warning($"打开通知失败（旧协议 {rxUuid}）：{status}");
                                _notifyCharacteristic.ValueChanged -= OnDataReceived;
                                _notifyCharacteristic = null;
                            }
                        }
                    }
                }
                else
                {
                    /* New BLE */
                    servicesResult = await DiscoverServiceAsync(newServiceUuid);
                    Log.Debug($"服务发现(新协议 {newServiceUuid})：{servicesResult.Status}，服务数 {servicesResult.Services.Count}");
                    if (servicesResult.Status != GattCommunicationStatus.Success || servicesResult.Services.Count == 0)
                    {
                        Log.Warning($"未发现任何升级用 BLE 服务，无法建立数据链路（旧协议 {serviceUuid} 与新协议 {newServiceUuid} 均为空）。" +
                                    $"常见原因：设备刚复位/固件异常，GATT 表不可用，需要给设备断电重启后再连。");
                        return -1;
                    }

                    //Log.Debug("发现服务");
                    var service = servicesResult.Services[0];
                    _gattService = service;
                    // 发现特征
                    var characteristicsResult = await DiscoverCharacteristicsAsync(service);
                    if (characteristicsResult.Status != GattCommunicationStatus.Success)
                    {
                        return -1;
                    }
                    // Log.Debug("发现特征");
                    foreach (var characteristic in characteristicsResult.Characteristics)
                    {
                        Log.Debug($"{characteristic.Uuid} - {characteristic.CharacteristicProperties}");
                        if (characteristic.Uuid == newTxUuid && (characteristic.CharacteristicProperties & GattCharacteristicProperties.Write) != 0)
                        {
                            _writeCharacteristic = characteristic;
                            //  Log.Debug($"找到写方法{characteristic.CharacteristicProperties}");
                        }

                        if (characteristic.Uuid == newRxUuid && (characteristic.CharacteristicProperties & GattCharacteristicProperties.Notify) != 0)
                        {
                            _notifyCharacteristic = characteristic;

                            // 同旧协议：先挂回调再开通知，避免漏掉设备打开通知后立即发来的第一帧。
                            _notifyCharacteristic.ValueChanged += OnDataReceived;

                            var status = await _notifyCharacteristic.WriteClientCharacteristicConfigurationDescriptorAsync(
                                GattClientCharacteristicConfigurationDescriptorValue.Notify);

                            if (status == GattCommunicationStatus.Success)
                            {
                                handshake = true;
                            }
                            else
                            {
                                Log.Warning($"打开通知失败（新协议 {newRxUuid}）：{status}");
                                _notifyCharacteristic.ValueChanged -= OnDataReceived;
                                _notifyCharacteristic = null;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                return -1;
            }


            if (SelectedSlaveDevInfo.Address != null)
            {
                if (Datalinks.Count > 0)
                {
                    Datalinks.RemoveRange(1, Datalinks.Count - 1);
                }
                if (_notifyCharacteristic != null && _writeCharacteristic != null)
                    ((BluetoothDataLink)Datalinks[0]).SetGattCharacteristic(_writeCharacteristic, _notifyCharacteristic);
            }

            await Task.Run(async () =>
            {
                var _start = HighResolutionTimer.Milliseconds;
                while (!handshake)
                {
                    await Task.Delay(500);
                    if (HighResolutionTimer.Milliseconds - _start > 5_000)
                    {
                        result = -1;
                        break;
                    }
                }
            });
            if (_notifyCharacteristic != null) _notifyCharacteristic.ValueChanged -= OnDataReceived;
            return result;
        }

        /// <summary>
        /// 按 UUID 发现服务：先强制“不走缓存”，失败再退回系统缓存。
        /// 固件升级/复位之后设备端的 GATT 表会变，Windows 里那份旧的缓存表
        /// 会让服务一个都查不到，表现出来就是“连上 3.5 秒自己断、连接返回 -1”。
        /// </summary>
        private async Task<GattDeviceServicesResult> DiscoverServiceAsync(Guid uuid)
        {
            if (_device == null) throw new InvalidOperationException("BluetoothLEDevice 尚未创建");

            GattDeviceServicesResult result;
            try
            {
                result = await _device.GetGattServicesForUuidAsync(uuid, BluetoothCacheMode.Uncached);
                if (result.Status == GattCommunicationStatus.Success && result.Services.Count > 0)
                {
                    return result;
                }
                Log.Debug($"无缓存发现服务 {uuid} 未命中（{result.Status}，{result.Services.Count} 个），改用缓存表再查一次");
            }
            catch (Exception ex)
            {
                Log.Warning($"无缓存发现服务 {uuid} 异常：{ex.Message}，改用缓存表再查一次");
            }

            return await _device.GetGattServicesForUuidAsync(uuid);
        }

        /// <summary>
        /// 读取服务下的特征，同样优先无缓存。
        /// </summary>
        private static async Task<GattCharacteristicsResult> DiscoverCharacteristicsAsync(GattDeviceService service)
        {
            try
            {
                var result = await service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
                if (result.Status == GattCommunicationStatus.Success)
                {
                    return result;
                }
                Log.Debug($"无缓存读取特征未命中（{result.Status}），改用缓存表再查一次");
            }
            catch (Exception ex)
            {
                Log.Warning($"无缓存读取特征异常：{ex.Message}，改用缓存表再查一次");
            }

            return await service.GetCharacteristicsAsync();
        }

        /// <summary>
        /// 释放“维持连接”会话。置 false 之后再 Dispose，蓝牙链路才会真正释放。
        /// </summary>
        private void DisposeSession()
        {
            if (_session == null) return;
            try
            {
                _session.MaintainConnection = false;
            }
            catch { }
            try
            {
                _session.Dispose();
            }
            catch { }
            _session = null;
        }

        private void OnDataReceived(GattCharacteristic sender, GattValueChangedEventArgs evt)
        {            byte[] data = evt.CharacteristicValue.ToArray();
            string formated = BitConverter.ToString(data);
            Log.Information($"BluetoothAdapter  Rx: Data:{formated}");
            if (!handshake && data.Length == 4)
            {
                var buffer = UdsSecurityAccess.GenerateKey(data, 0);
                IBuffer ibuffer = buffer.AsBuffer();

                GattCommunicationStatus status = Task.Run(async () =>
                {
                    if (_writeCharacteristic != null)
                    {
                        GattCommunicationStatus state = await _writeCharacteristic.WriteValueAsync(ibuffer, GattWriteOption.WriteWithResponse);
                        return state;
                    }
                    else
                    {
                        return GattCommunicationStatus.Unreachable;
                    }
                }).Result;
                if (status == GattCommunicationStatus.Success) handshake = true;
            }
        }

        //private void OnConnectionStatusChanged(BluetoothLEDevice sender, object args)
        //{
        //    var status = sender.ConnectionStatus;

        //    Log.Information($"蓝牙连接状态变更 → {status}");

        //    if (status == BluetoothConnectionStatus.Disconnected)
        //    {
        //        if (!_isUserInitiatedDisconnect)
        //        {
        //            Log.Warning("检测到蓝牙被动/异常断开（非主动调用 StopAsync）");

        //            OnUnexpectedDisconnect?.Invoke(this, EventArgs.Empty);
        //            // 无论是否用户主动，都清理资源
        //            CleanupDeviceResources();
        //        }
        //        else
        //        {
        //            // 无论是否用户主动，都清理资源
        //            CleanupDeviceResources();
        //        }


        //    }
        //}
        /// <summary>
        /// 蓝牙连接状态变化事件处理程序
        /// </summary>
        /// <param name="sender">蓝牙设备对象</param>
        /// <param name="args">事件参数（通常为 null 或 object）</param>
        private async void OnConnectionStatusChanged(BluetoothLEDevice sender, object args)
        {
            if (sender == null)
            {
                return;
            }

            // 只处理“当前正在用的这个设备对象”的状态，旧对象（已 Dispose）的残留回调直接丢掉。
            // 否则旧对象抛一次 Disconnected，就会把刚连上的新设备当成“被动断开”清理掉。
            if (!ReferenceEquals(sender, _device))
            {
                Log.Debug($"忽略旧蓝牙设备对象的状态变更：{sender.ConnectionStatus}");
                return;
            }

            var status = sender.ConnectionStatus;
            Log.Information($"蓝牙连接状态变更 → {status}");

            if (status == BluetoothConnectionStatus.Connected)
            {
                // 可选：连接成功时的额外处理（如果需要）
                Log.Debug("蓝牙已建立连接");
            }
            else if (status == BluetoothConnectionStatus.Disconnected)
            {
                if (!_isUserInitiatedDisconnect)
                {
                    Log.Warning("检测到蓝牙被动/异常断开（非主动调用 StopAsync）");
                    OnUnexpectedDisconnect?.Invoke(this, EventArgs.Empty);
                    OnScanActionNoChange?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    Log.Information("蓝牙连接已被用户主动断开");
                }

                // 执行资源清理（异步方式）
                await CleanupDeviceResourcesAsync();
            }
        }

        /// <summary>
        /// 异步清理蓝牙相关资源并取消事件订阅
        /// </summary>
        private async Task CleanupDeviceResourcesAsync()
        {
            // 防止重复清理
            if (_device == null && _gattService == null && _notifyCharacteristic == null)
            {
                return;
            }

            try
            {
                if (_notifyCharacteristic != null)
                {
                    try
                    {
                        // 关闭通知（优雅断开）
                        await _notifyCharacteristic.WriteClientCharacteristicConfigurationDescriptorAsync(
                            GattClientCharacteristicConfigurationDescriptorValue.None);

                        // 取消值变化事件订阅
                        _notifyCharacteristic.ValueChanged -= OnDataReceived;
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"关闭通知或取消订阅时发生异常: {ex.Message}");
                    }
                    finally
                    {
                        _notifyCharacteristic = null;
                    }
                }

                if (_device != null)
                {
                    try
                    {
                        // 取消连接状态变化事件订阅
                        _device.ConnectionStatusChanged -= OnConnectionStatusChanged;

                        // 释放设备对象
                        _device.Dispose();
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"释放 BluetoothLEDevice 时发生异常: {ex.Message}");
                    }
                    finally
                    {
                        _device = null;
                    }
                }

                if (_gattService != null)
                {
                    try
                    {
                        _gattService.Dispose();
                    }
                    catch { /* 忽略释放异常 */ }
                    finally
                    {
                        _gattService = null;
                    }
                }

                _writeCharacteristic = null;
                handshake = false;

                DisposeSession();

                Log.Information("蓝牙资源已清理完成");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "清理蓝牙资源过程中发生未预期的异常");
            }
        }
        ///// <summary>
        ///// 统一清理蓝牙相关资源并取消事件订阅
        ///// </summary>
        //private void CleanupDeviceResources()
        //{
        //    if (_notifyCharacteristic != null)
        //    {
        //        try
        //        {

        //            //_notifyCharacteristic.ValueChanged -= OnDataReceived;
        //            // 可选：尝试关闭通知（优雅断开）
        //            _ = _notifyCharacteristic.WriteClientCharacteristicConfigurationDescriptorAsync(
        //                GattClientCharacteristicConfigurationDescriptorValue.None);
        //            _notifyCharacteristic = null;
        //        }
        //        catch
        //        {

        //        }
        //    }

        //    if (_device != null)
        //    {
        //        _device.ConnectionStatusChanged -= OnConnectionStatusChanged;
        //        _device.Dispose();
        //        _device = null;
        //    }

        //    _gattService?.Dispose();
        //    _gattService = null;

        //    _writeCharacteristic = null;
        //    handshake = false;
        //}
        /// <summary>
        /// 
        /// </summary>
        /// <returns></returns>
        public override async Task<int> StopAsync()
        {

            _isUserInitiatedDisconnect = true;
            int result = 0;
            // TODO: Implement Bluetooth stop
            if (Running)
            {
                result = await Datalinks[0].StopAsync();
            }
            if (_device != null)
            {
                _device.ConnectionStatusChanged -= OnConnectionStatusChanged;
                try
                {
                    using (var session = await GattSession.FromDeviceIdAsync(_device.BluetoothDeviceId))
                    {
                        if (session != null)
                        {
                            session.MaintainConnection = false;  // 明确不允许维持连接
                        }
                    }
                }
                catch (Exception)
                {

                }
            }

            _gattService?.Dispose();
            _gattService = null;
            DisposeSession();
            _device?.Dispose();
            _device = null;
            
            await Task.Delay(1_000); // 等待蓝牙彻底断开


            return result;
        }
        public async Task<bool> IsBluetoothAdapterNormalAsync()
        {


            // 获取所有无线电设备
            var radios = await Radio.GetRadiosAsync();
            var bluetoothRadio = radios.FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);

            if (bluetoothRadio == null)
            {
                return false;
            }

            // 检查状态是否为 On（启用）
            return bluetoothRadio.State == RadioState.On;
        }
        private async Task<bool> CheckPeripheralSupportAsync()
        {
            try
            {
                // 获取默认蓝牙适配器
                BluetoothAdapter adapter = await BluetoothAdapter.GetDefaultAsync();
                if (adapter == null)
                {
                    Console.WriteLine("未找到蓝牙适配器");
                    return false;
                }

                // 检查是否支持 Low Energy Peripheral 角色（广播模式）
                if (!adapter.IsPeripheralRoleSupported)
                {
                    Console.WriteLine("当前蓝牙适配器不支持 BLE Peripheral 角色（广播模式）");
                    return false;
                }

                // 可选：检查是否支持 LE（通常与 Peripheral 相关）
                if (!adapter.IsLowEnergySupported)
                {
                    Console.WriteLine("当前适配器不支持 Bluetooth Low Energy");
                    return false;
                }

                Console.WriteLine("蓝牙适配器支持 BLE Peripheral 模式");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"检查蓝牙适配器时发生异常：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 广播状态改变事件
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="args"></param>
        private void Publisher_StatusChanged(BluetoothLEAdvertisementPublisher sender, BluetoothLEAdvertisementPublisherStatusChangedEventArgs args)
        {
            Log.Debug($"广播状态变化：{args.Status}");
            switch (args.Status)
            {
                case BluetoothLEAdvertisementPublisherStatus.Started:
                    Log.Debug("广播已成功启动");
                    break;

                case BluetoothLEAdvertisementPublisherStatus.Aborted:
                    Console.WriteLine($"广播被中止，错误：{args.Error}");
                    break;

                case BluetoothLEAdvertisementPublisherStatus.Stopped:
                    Log.Debug("广播已停止");
                    break;
            }
        }

        /// <summary>
        /// 手动停止广播
        /// </summary>
        public void StopBLEPeripheral()
        {
            if (_advertisementPublisher != null && _advertisementPublisher.Status == BluetoothLEAdvertisementPublisherStatus.Started)
            {
                _advertisementPublisher.Stop();
                _advertisementPublisher.StatusChanged -= Publisher_StatusChanged;
                _advertisementPublisher = null;
                _gattService?.Dispose();
                _gattService = null;
                Console.WriteLine("BLE 广播已停止");
            }
        }
    }
}
