using EasyModbus;
using Serilog;
using Sumarte.MotorStudio.Models;
using Sumarte.Ultilities; // 假设 HighResolutionTimer 来自此处
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.Services
{
    /// <summary>
    /// Modbus 寄存器地址定义（严格基于完整表格）
    /// MX 表示 Coil（线圈），地址从 MX0.0 开始计算位偏移（EasyModbus 中的 0-based 索引）
    /// MW 表示 Holding Register（保持寄存器）
    /// MD 表示 Holding Register 中的 Float 类型（EasyModbus 无单独 MD 区，统一使用 Holding Register）
    /// 新增：为每个 MX n.0 定义对应的 MW 地址和位偏移，用于通过 MW 读取/写入
    /// </summary>
    public static class ModbusRegisters
    {
        // 控制信号（写入 - 通过 MW 模拟 Coil）
        public const int MwMotorEnable = 0; // MX 1.0 -> MW 0 (n=1 奇数)
        public const int BitMotorEnable = 8; // 位偏移 8
        public const int MwMotorStop = 1; // MX 2.0 -> MW 1 (n=2 偶数)
        public const int BitMotorStop = 0; // 位偏移 0
        public const int MwMotorReset = 2; // MX 4.0 -> MW 2
        public const int BitMotorReset = 0;
        public const int MwMotorServoMode = 3; // MX 6.0 -> MW 3
        public const int BitMotorServoMode = 0;
        public const int MwRisingEdgeTrigger = 4; // MX 8.0 -> MW 4
        public const int BitRisingEdgeTrigger = 0;
        public const int MwMotorHome = 32; // MX 64.0 -> MW 32
        public const int BitMotorHome = 0;
        public const int MwStop = 37; // MX 74.0 -> MW 37
        public const int BitStop = 0;
        public const int MwSpeedTrigger = 10; // MX 20.0 -> MW 10
        public const int BitSpeedTrigger = 0;

        // 状态信号（读取 - 通过 MW 模拟 Coil）
        public const int MwMotorEnableStatus = 8; // MX 16.0 -> MW 8
        public const int BitMotorEnableStatus = 0;
        public const int MwMotorAxisError = 5; // MX 10.0 -> MW 5
        public const int BitMotorAxisError = 0;
        public const int MwMotorRunError = 6; // MX 12.0 -> MW 6
        public const int BitMotorRunError = 0;

        // 保持寄存器（Holding Register，未修改）
        public const int RegUpdateTime = 414; // MW 414 INT16 更新时间
        public const int RegTrigger = 560; // MW 560 INT16 触发（需翻转写入以产生边沿）
        public const int RegSetSpeed = 204; // MW 204 INT32 电机设定速度
        public const int RegActualSpeed = 401; // MW 401 INT16 读实际速度
        public const int RegServoPosition = 600; // MW 600 INT32 读电机位置

        public const int RegSetTorque = 90 * 2; // MD 90 Float 电机设定力矩
        public const int RegSetTargetTorque = 120 * 2; // MD 120 Float 电机设定转矩

        public const int RegSlope = 422; // MW 422 Float 设置斜率
        public const int RegIntercept = 460; // MW 460 Float 设置截距
        public const int RegActualTorque = 406; // MW 406 Float 读取实际转矩
    }

    /// <summary>
    /// Modbus TCP 服务类，封装与 PLC（192.168.0.117）的所有通信操作
    /// 使用 EasyModbus 库，支持周期读取、单点写入及触发操作
    /// </summary>
    public class ModbusService : IDisposable
    {
        public bool IsRunning { get; private set; } = false;
        private const string PlcIp = "192.168.1.88";
        private const int PlcPort = 502;
        private const byte SlaveId = 1;
        private readonly ModbusClient _modbusClient;
        private readonly BenchData _benchData;
        private CancellationTokenSource? _cancellationTokenSource;

        /// <summary>
        /// 数据更新事件，用于向上层通知最新的台架数据（速度、位置、转矩、使能状态）
        /// </summary>
        public event Action<BenchData>? BenchDataUpdated;

        public ModbusService()
        {
            _modbusClient = new ModbusClient(PlcIp, PlcPort) { UnitIdentifier = SlaveId };
            _benchData = new BenchData(0, 0, 0, false);
        }

        /// <summary>
        /// 建立与 PLC 的 Modbus TCP 连接
        /// </summary>
        public void Connect()
        {
            try
            {
                _modbusClient.Connect();
                IsRunning = true;
                Log.Information("Modbus 连接成功 (IP: {PlcIp})", PlcIp);
            }
            catch (Exception ex)
            {
                IsRunning = false;
                Log.Error(ex, "Modbus 连接失败");
            }
        }

        /// <summary>
        /// 断开与 PLC 的连接
        /// </summary>
        public void Disconnect()
        {
            try
            {
                _modbusClient.Disconnect();
                IsRunning = false;
                Log.Information("Modbus 断开连接成功");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Modbus 断开连接失败");
            }
        }

        /// <summary>
        /// 启动高精度 100ms 周期读取任务（需先连接成功）
        /// </summary>
        public void StartPeriodicReading()
        {
            if (!IsRunning)
            {
                Log.Warning("Modbus 未连接，无法启动周期读取");
                return;
            }
            if (_cancellationTokenSource != null) return;
            _cancellationTokenSource = new CancellationTokenSource();
            Task.Run(() => PeriodicReadingTask(_cancellationTokenSource.Token));
            Log.Information("周期读取任务已启动（100ms）");
        }

        /// <summary>
        /// 停止周期读取任务
        /// </summary>
        public void StopPeriodicReading()
        {
            _cancellationTokenSource?.Cancel();
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = null;
            Log.Information("周期读取任务已停止");
        }

        /// <summary>
        /// 高精度周期读取任务（使用 HighResolutionTimer 实现约 100ms 间隔）
        /// </summary>
        private async Task PeriodicReadingTask(CancellationToken token)
        {
            long timer = HighResolutionTimer.Milliseconds;
            while (!token.IsCancellationRequested)
            {
                if (HighResolutionTimer.Milliseconds - timer >= 100)
                {
                    timer = HighResolutionTimer.Milliseconds;
                    if (!IsRunning) break;
                    try
                    {
                        ReadMotorEnableStatus();
                        ReadActualSpeed();
                        ReadServoPosition();
                        ReadActualTorque();
                        // 新增：读取并打印所有写入变量的当前值（用于调试控制指令回读）
                        ReadAllWriteVariables();
                        BenchDataUpdated?.Invoke(new BenchData(
                            _benchData.Speed,
                            _benchData.ServoPosition,
                            _benchData.Torque,
                            _benchData.Enable));
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "周期读取过程中发生异常");
                    }
                }
                else
                {
                    await Task.Delay(10);
                }
            }
        }

        #region 公共读写基础方法（内部使用）
        /// <summary>
        /// 读取所有写入变量的当前值（控制输出寄存器），并使用 Log.Debug 打印
        /// 用于调试确认上位机写入的指令是否正确下发到 PLC
        /// </summary>
        private void ReadAllWriteVariables()
        {
            if (!IsRunning) return;
            try
            {
                Log.Debug("=== 当前写入变量回读值（控制指令状态，通过 MW 方式） ===");
                // 读取所有控制线圈（通过 MW）
                var enable = ReadCoil(ModbusRegisters.MwMotorEnable, ModbusRegisters.BitMotorEnable);
                var stop = ReadCoil(ModbusRegisters.MwMotorStop, ModbusRegisters.BitMotorStop);
                var reset = ReadCoil(ModbusRegisters.MwMotorReset, ModbusRegisters.BitMotorReset);
                var servoMode = ReadCoil(ModbusRegisters.MwMotorServoMode, ModbusRegisters.BitMotorServoMode);
                var risingEdge = ReadCoil(ModbusRegisters.MwRisingEdgeTrigger, ModbusRegisters.BitRisingEdgeTrigger);
                var home = ReadCoil(ModbusRegisters.MwMotorHome, ModbusRegisters.BitMotorHome);
                var extraStop = ReadCoil(ModbusRegisters.MwStop, ModbusRegisters.BitStop);
                var speedTrigger = ReadCoil(ModbusRegisters.MwSpeedTrigger, ModbusRegisters.BitSpeedTrigger);
                Log.Debug("电机使能 (MX 1.0, MW {Mw}, 位 {Bit}): {Value}", ModbusRegisters.MwMotorEnable, ModbusRegisters.BitMotorEnable, enable.HasValue ? enable.Value.ToString() : "读取失败");
                Log.Debug("电机停止 (MX 2.0, MW {Mw}, 位 {Bit}): {Value}", ModbusRegisters.MwMotorStop, ModbusRegisters.BitMotorStop, stop.HasValue ? stop.Value.ToString() : "读取失败");
                Log.Debug("电机复位 (MX 4.0, MW {Mw}, 位 {Bit}): {Value}", ModbusRegisters.MwMotorReset, ModbusRegisters.BitMotorReset, reset.HasValue ? reset.Value.ToString() : "读取失败");
                Log.Debug("电机伺服模式 (MX 6.0, MW {Mw}, 位 {Bit}): {Value}", ModbusRegisters.MwMotorServoMode, ModbusRegisters.BitMotorServoMode, servoMode.HasValue ? servoMode.Value.ToString() : "读取失败");
                Log.Debug("电机上升沿触发 (MX 8.0, MW {Mw}, 位 {Bit}): {Value}", ModbusRegisters.MwRisingEdgeTrigger, ModbusRegisters.BitRisingEdgeTrigger, risingEdge.HasValue ? risingEdge.Value.ToString() : "读取失败");
                Log.Debug("电机回原点 (MX 64.0, MW {Mw}, 位 {Bit}): {Value}", ModbusRegisters.MwMotorHome, ModbusRegisters.BitMotorHome, home.HasValue ? home.Value.ToString() : "读取失败");
                Log.Debug("停止 (MX 74.0, MW {Mw}, 位 {Bit}): {Value}", ModbusRegisters.MwStop, ModbusRegisters.BitStop, extraStop.HasValue ? extraStop.Value.ToString() : "读取失败");
                Log.Debug("速度触发 (MX 20.0, MW {Mw}, 位 {Bit}): {Value}", ModbusRegisters.MwSpeedTrigger, ModbusRegisters.BitSpeedTrigger, speedTrigger.HasValue ? speedTrigger.Value.ToString() : "读取失败");

                // 读取所有写入保持寄存器
                var updateTime = ReadInt16(ModbusRegisters.RegUpdateTime);
                var setSpeed = ReadInt32(ModbusRegisters.RegSetSpeed);
                var setTorque = ReadFloat(ModbusRegisters.RegSetTorque);
                var setTargetTorque = ReadFloat(ModbusRegisters.RegSetTargetTorque);
                var slope = ReadFloat(ModbusRegisters.RegSlope);
                var intercept = ReadFloat(ModbusRegisters.RegIntercept);
                Log.Debug("更新时间 (MW 414 INT16): {Value}", updateTime.HasValue ? updateTime.Value.ToString() : "读取失败");
                Log.Debug("电机设定速度 (MW 204 INT32): {Value}", setSpeed.HasValue ? setSpeed.Value.ToString() : "读取失败");
                Log.Debug("电机设定力矩 (MD 90 Float): {Value}", setTorque.HasValue ? setTorque.Value.ToString("F2") : "读取失败");
                Log.Debug("电机设定转矩 (MD 120 Float): {Value}", setTargetTorque.HasValue ? setTargetTorque.Value.ToString("F2") : "读取失败");
                Log.Debug("设置斜率 (MW 422 Float): {Value}", slope.HasValue ? slope.Value.ToString("F2") : "读取失败");
                Log.Debug("设置截距 (MW 460 Float): {Value}", intercept.HasValue ? intercept.Value.ToString("F2") : "读取失败");
                Log.Debug("=== 写入变量回读结束 ===\n");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "读取写入变量过程中发生异常");
            }
        }

        /// <summary>
        /// 写入单个位（通过 MW 模拟 Coil）：读取 MW，修改指定位，然后写回
        /// </summary>
        /// <param name="mwAddress">MW 地址</param>
        /// <param name="bitOffset">位偏移 (0-15)</param>
        /// <param name="value">要写入的布尔值</param>
        /// <returns>写入是否成功</returns>
        private bool WriteCoil(int mwAddress, int bitOffset, bool value)
        {
            if (!IsRunning) return false;
            try
            {
                int[] regs = _modbusClient.ReadHoldingRegisters(mwAddress, 1);
                ushort currentWord = (ushort)regs[0];
                if (value)
                {
                    currentWord |= (ushort)(1 << bitOffset); // 设置位为 1
                }
                else
                {
                    currentWord &= (ushort)~(1 << bitOffset); // 设置位为 0
                }
                _modbusClient.WriteSingleRegister(mwAddress, currentWord);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "通过 MW 写入位失败，MW 地址: {MwAddress}, 位偏移: {BitOffset}", mwAddress, bitOffset);
                return false;
            }
        }

        /// <summary>
        /// 读取单个位（通过 MW 模拟 Coil）：读取 MW，然后提取指定位
        /// </summary>
        /// <param name="mwAddress">MW 地址</param>
        /// <param name="bitOffset">位偏移 (0-15)</param>
        /// <returns>位值，或 null 如果失败</returns>
        private bool? ReadCoil(int mwAddress, int bitOffset)
        {
            if (!IsRunning) return null;
            try
            {
                int[] regs = _modbusClient.ReadHoldingRegisters(mwAddress, 1);
                ushort wordValue = (ushort)regs[0];
                return (wordValue & (1 << bitOffset)) != 0;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "通过 MW 读取位失败，MW 地址: {MwAddress}, 位偏移: {BitOffset}", mwAddress, bitOffset);
                return null;
            }
        }

        /// <summary>
        /// 写入 INT16（单个保持寄存器）
        /// </summary>
        private bool WriteInt16(int address, short value)
        {
            if (!IsRunning) return false;
            try
            {
                _modbusClient.WriteSingleRegister(address, value);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "写入 INT16 失败，地址: MW {Address}", address);
                return false;
            }
        }

        /// <summary>
        /// 写入 INT32（两个连续保持寄存器）
        /// </summary>
        private bool WriteInt32(int address, int value)
        {
            if (!IsRunning) return false;
            try
            {
                int[] regs = ModbusClient.ConvertIntToRegisters(value);
                _modbusClient.WriteMultipleRegisters(address, regs);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "写入 INT32 失败，地址: MW {Address}", address);
                return false;
            }
        }

        /// <summary>
        /// 写入 Float（两个连续保持寄存器）
        /// </summary>
        private bool WriteFloat(int address, float value)
        {
            if (!IsRunning) return false;
            try
            {
                int[] regs = ModbusClient.ConvertFloatToRegisters(value);
                _modbusClient.WriteMultipleRegisters(address, regs);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "写入 Float 失败，地址: MW/MD {Address}", address);
                return false;
            }
        }

        /// <summary>
        /// 读取 INT16
        /// </summary>
        private short? ReadInt16(int address)
        {
            if (!IsRunning) return null;
            try
            {
                int[] regs = _modbusClient.ReadHoldingRegisters(address, 1);
                return (short)regs[0];
            }
            catch (Exception ex)
            {
                Log.Error(ex, "读取 INT16 失败，地址: MW {Address}", address);
                return null;
            }
        }

        /// <summary>
        /// 读取 INT32
        /// </summary>
        private int? ReadInt32(int address)
        {
            if (!IsRunning) return null;
            try
            {
                int[] regs = _modbusClient.ReadHoldingRegisters(address, 2);
                return ModbusClient.ConvertRegistersToInt(regs);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "读取 INT32 失败，地址: MW {Address}", address);
                return null;
            }
        }

        /// <summary>
        /// 读取 Float
        /// </summary>
        private float? ReadFloat(int address)
        {
            if (!IsRunning) return null;
            try
            {
                int[] regs = _modbusClient.ReadHoldingRegisters(address, 2);
                return ModbusClient.ConvertRegistersToFloat(regs);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "读取 Float 失败，地址: MW/MD {Address}", address);
                return null;
            }
        }
        #endregion

        #region 公开写入接口（对应表格中的控制信号）
        /// <summary>
        /// 电机使能（MX 1.0 bool）
        /// </summary>
        public bool SetMotorEnable(bool value) => WriteCoil(ModbusRegisters.MwMotorEnable, ModbusRegisters.BitMotorEnable, value);

        /// <summary>
        /// 电机停止（MX 2.0 bool）
        /// </summary>
        public bool SetMotorStop(bool value) => WriteCoil(ModbusRegisters.MwMotorStop, ModbusRegisters.BitMotorStop, value);

        /// <summary>
        /// 电机复位（MX 4.0 bool）
        /// </summary>
        public bool SetMotorReset(bool value) => WriteCoil(ModbusRegisters.MwMotorReset, ModbusRegisters.BitMotorReset, value);

        /// <summary>
        /// 电机伺服模式（MX 6.0 bool）
        /// </summary>
        public bool SetMotorServoMode(bool value) => WriteCoil(ModbusRegisters.MwMotorServoMode, ModbusRegisters.BitMotorServoMode, value);

        /// <summary>
        /// 电机上升沿触发（MX 8.0 bool，通常只触发一次）
        /// </summary>
        public bool TriggerRisingEdge(bool value) => WriteCoil(ModbusRegisters.MwRisingEdgeTrigger, ModbusRegisters.BitRisingEdgeTrigger, value);

        /// <summary>
        /// 电机回原点（MX 64.0 bool）
        /// </summary>
        public bool SetMotorHome(bool value) => WriteCoil(ModbusRegisters.MwMotorHome, ModbusRegisters.BitMotorHome, value);

        /// <summary>
        /// 停止（MX 74.0 bool）
        /// </summary>
        public bool SetStop(bool value) => WriteCoil(ModbusRegisters.MwStop, ModbusRegisters.BitStop, value);

        /// <summary>
        /// 速度触发（MX 20.0 bool）
        /// </summary>
        public bool SetSpeedTrigger(bool value) => WriteCoil(ModbusRegisters.MwSpeedTrigger, ModbusRegisters.BitSpeedTrigger, value);

        /// <summary>
        /// 更新时间（MW 414 INT16）
        /// </summary>
        public bool SetUpdateTime(short value) => WriteInt16(ModbusRegisters.RegUpdateTime, value);

        /// <summary>
        /// 电机设定速度（MW 204 INT32）
        /// </summary>
        public bool SetMotorSpeed(int value) => WriteInt32(ModbusRegisters.RegSetSpeed, value);

        /// <summary>
        /// 电机设定力矩（MD 90 Float）
        /// </summary>
        public bool SetMotorTorque(float value) => WriteFloat(ModbusRegisters.RegSetTorque, value);

        /// <summary>
        /// 电机设定转矩（MD 120 Float）
        /// </summary>
        public bool SetTargetTorque(float value) => WriteFloat(ModbusRegisters.RegSetTargetTorque, value);

        /// <summary>
        /// 设置斜率（MW 422 Float）
        /// </summary>
        public bool SetSlope(float value) => WriteFloat(ModbusRegisters.RegSlope, value);

        /// <summary>
        /// 设置截距（MW 460 Float）
        /// </summary>
        public bool SetIntercept(float value) => WriteFloat(ModbusRegisters.RegIntercept, value);

        /// <summary>
        /// 触发信号（MW 560 INT16，通过取反产生边沿触发）
        /// </summary>
        public bool TriggerUpdate(Int16 val)
        {
            if (!IsRunning) return false;
            try
            {
                
                _modbusClient.WriteSingleRegister(ModbusRegisters.RegTrigger, val);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "触发更新失败（MW 560）");
                return false;
            }
        }
        #endregion

        #region 周期读取接口（状态与反馈信号）
        /// <summary>
        /// 读取电机使能状态反馈（MX 16.0 bool）
        /// </summary>
        private void ReadMotorEnableStatus()
        {
            var status = ReadCoil(ModbusRegisters.MwMotorEnableStatus, ModbusRegisters.BitMotorEnableStatus);
            if (status.HasValue) _benchData.Enable = status.Value;
        }

        /// <summary>
        /// 读取实际速度（MW 401 INT16）
        /// </summary>
        private void ReadActualSpeed()
        {
            var speed = ReadInt16(ModbusRegisters.RegActualSpeed);
            if (speed.HasValue) _benchData.Speed = speed.Value;
        }

        /// <summary>
        /// 读取电机位置（MW 600 INT32）
        /// </summary>
        private void ReadServoPosition()
        {
            var pos = ReadInt32(ModbusRegisters.RegServoPosition);
            if (pos.HasValue) _benchData.ServoPosition = pos.Value;
        }

        /// <summary>
        /// 读取实际转矩（MW 406 Float）
        /// </summary>
        private void ReadActualTorque()
        {
            var torque = ReadFloat(ModbusRegisters.RegActualTorque);
            if (torque.HasValue) _benchData.Torque = torque.Value;
        }
        #endregion

        /// <summary>
        /// 资源释放：停止周期任务并断开连接
        /// </summary>
        public void Dispose()
        {
            StopPeriodicReading();
            Disconnect();
        }
    }
}