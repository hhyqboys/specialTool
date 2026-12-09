using David.CanBus;
using Serilog;
using Sumarte.Ultilities;
using XaDemoByNoServer;
namespace Sumarte.Protocols
{
    public class XaDatalink : CanfdDatalink
    {
        public static DeviceManager<UserCanDevice>? DeviceManager { get; set; } = null;
        private static readonly object lockObject = new object();

        public static  bool isinit = false;
        private static CanDevice? CanDevice
        {
            get
            {
                try
                {
                    lock (lockObject)
                    {
                        if (DeviceManager == null || DeviceManager.NetworkCanDeviceInfos.Count == 0)
                        {
                            DeviceManager = new DeviceManager<UserCanDevice>();
                        }
                    }

                    if (DeviceManager.NetworkCanDeviceInfos.Count == 0)
                    {
                        return null;
                    }
                    var keys = DeviceManager.NetworkCanDeviceInfos.Keys.ToArray();
                    var ud = DeviceManager.NetworkCanDeviceInfos[keys[0]];
                    return ud.CanDevice;
                }
                catch (Exception ex)
                {
                    Log.Error("Xa can device error: " + ex.Message);
                    return null;
                }
            }
        }

        public bool IsCan { get; set; }

        public void setIsCan(bool value)
        {
            IsCan = value;
        }

        /// <summary>
        /// The Xa163 CAN channel start from 0.
        /// </summary>
        private int _channel { get; set; }

        private long _startTime = 0;

        public void init()
        {
            if(CanDevice !=null)
            {

            }
            if (null != DeviceManager && isinit !=true)
            {
                isinit = true;
                DeviceManager.DeviceEventNotify += XaDeviceManager_DeviceEventNotify;
            }
        }
        public XaDatalink() : base()
        {
            _channel = 0;
        }

        public override bool Available()
        {
            throw new NotImplementedException();
        }

        public override async Task<int> StartAsync()
        {
            int result = 0;

            //// Only start the protocol if is not running.
            if (!Running)
            {
                //// Only start the protocol if the dapter is running.
                //if (Adapter?.Running ?? false)
                {
                    try
                    {
                        //set baud rate
                        var baudRate = GetParameter<Int32>(BAUDRATE);
                        var highSpeedBaudRate = GetParameter<uint>(HIGH_SPEED_BAUDRATE);

                        if (CanDevice != null)
                        {
                            result = XaOpen(baudRate, highSpeedBaudRate);

                            if (result == 0)
                            {
                                Running = true;
                            }
                        }
                        else
                        {
                            result = -1;
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex.Message);
                        Log.Error(ex.StackTrace ?? "exception stack is null");
                        result = -1;
                    }
                }
            }
            // Call the base class to start receiving and transmitting tasks.
            if (result != -1) result = await base.StartAsync();
            init();

            // Save the start time.
            _startTime = HighResolutionTimer.Milliseconds;
            return result;
        }
        public int XaOpen(Int32 baudRate, uint highSpeedBaudRate)
        {
            int result = -1;
            UInt32 prescaler = 0;

            switch (baudRate)
            {
                case 125000:
                    prescaler = 8;
                    break;
                case 250000:
                    prescaler = 4;
                    break;
                case 500000:
                    prescaler = 2;
                    break;
            }
            if (CanDevice == null)
            {
                return result;
            }
            CanDevice.Configure(0, new CanDeviceConfig_t()
            {
                //
                BaudRateConfig = new BusRate_t() { Prescaler = prescaler, Rate = (UInt32)baudRate, Sjw = 16, Ts1 = 63, Ts2 = 16 },
                //
                FdDataRateConfig = new BusRate_t() { Prescaler = 2, Rate = highSpeedBaudRate, Sjw = 11, Ts1 = 29, Ts2 = 10 },
                FdMode = FdMode_t.BOSCH,
                FrameId = 0,
                FrameIdMask = 0,
                FrameFormat = FrameFormat_t.FdBrs,
                IsEnableChannel = true,
                IsEnableFilter = false,
                RunMode = RunMode_t.Normal
            });
            CanDevice.SetCanDeviceRunState(true);
            Running = true;

            result = 0;

            return result;
        }
        public override async Task<int> StopAsync()
        {
            // Call the base class to stop transmitting and receiving.
            int result = await base.StopAsync();

            if (CanDevice != null)
            {
                result = XaClose();
            }
            Running = false;
            isinit = false;
            return result;
        }
        public int XaClose()
        {
            int result = -1;
            if (CanDevice == null)
            {
                return result;
            }
            CanDevice.Configure(0, new CanDeviceConfig_t()
            {
                IsEnableChannel = false,
            });
            if(DeviceManager != null) DeviceManager.DeviceEventNotify -= XaDeviceManager_DeviceEventNotify;
            CanDevice.SetCanDeviceRunState(false);
            Running = false;
            result = 0;
            return result;
        }
        protected override int Transmit(Pdu pdu)
        {
            int result = -1;

            if (CanDevice != null)
            {
                result = XaTransmit(pdu);

                if (result != 0)
                {
                    //Console.WriteLine("Xa transmit failed ");
                }
                else
                {

                }
            }

            return 0;
        }
        public int XaTransmit(Pdu pdu)
        {
            int result = -1;
            if (CanDevice == null)
            {
                return result;
            }
            CANX_Packet_t canMsg = new CANX_Packet_t();

            if (pdu is CanfdDatalinkPdu)
            {
                var fdPdu = (CanfdDatalinkPdu)pdu;

                canMsg.Identifier = fdPdu.Id;
                canMsg.DataLen = (byte)CanfdDatalink.GetLengthFromDLC((int)fdPdu.DLC);
                canMsg.Flags = CANX_Packet_Flags.Data | CANX_Packet_Flags.CanFd | CANX_Packet_Flags.Std;
                canMsg.Data = new byte[canMsg.DataLen];
                canMsg.TimeStamp = 0;
                canMsg.Key = 0;

                if (null != fdPdu.Data)
                {
                    SplitData(fdPdu.Data, ref canMsg.Data, canMsg.DataLen);
                }
            }
            else if (pdu is CanDatalinkPdu)
            {

                var stPdu = (CanDatalinkPdu)pdu;

                canMsg.Identifier = stPdu.Id;
                canMsg.DataLen = stPdu.DLC;
                canMsg.Flags = CANX_Packet_Flags.Data | CANX_Packet_Flags.Std;
                canMsg.Data = new byte[canMsg.DataLen];
                canMsg.TimeStamp = 0;
                canMsg.Key = 0;

                if (null != stPdu.Data)
                {
                    SplitData(stPdu.Data, ref canMsg.Data, canMsg.DataLen);
                }
            }

            result = (int)CanDevice.SendCanXFrame(canMsg);
            if (result == 0)
            {
                result = 0;
            }

            return result;
        }
        private int SplitData(byte[] data, ref byte[] transData, int maxLen)
        {
            for (int i = 0; (i < maxLen) && (i < data.Length); i++)
            {
                transData[i] = Convert.ToByte(data[i]);
            }
            return data.Length;
        }

        protected override async Task<Pdu[]?> RecieveAsync()
        {
            List<Pdu> pdus = new List<Pdu>();

            try
            {

                if (CanDevice != null)
                {
                    var result = await XaReceive();

                    if (result != null)
                    {
                        pdus.AddRange(result);
                    }
                }

            }
            catch (Exception)
            {
                //Log.Error("Receives:" + ex.Message);
            }

            return pdus.ToArray();
        }

        protected override Pdu[] Receives()
        {
            List<Pdu> pdus = new List<Pdu>();

            try
            {

                if (CanDevice != null)
                {
                    var result = Task.Run(XaReceive).Result;
                    if (result != null && result.Count > 0)
                    {
                        pdus.AddRange(result);
                    }
                }

            }
            catch (Exception)
            {
                //Log.Error("Receives:" + ex.Message);
            }

            return pdus.ToArray();
        }
        public async Task<List<Pdu>> XaReceive()
        {
            List<Pdu> pdus = new List<Pdu>();

            try
            {
                for (int i = 0; i < 15; i++)
                {
                    if (null != _rxChannel.Reader)
                    {
                        using (CancellationTokenSource cts = new CancellationTokenSource(50))
                        {
                            var pdu = await _rxChannel.Reader.ReadAsync(cts.Token);


                            if (pdu == null)
                            {
                                break;
                            }
                            pdus.Add(pdu);
                        }
                    }
                }
            }
            catch (Exception)
            {
                //Log.Error("Receives:" + ex.Message);
                //Log.Error(ex.StackTrace ?? "exception stack is null");
            }

            return pdus;
        }
        private async void XaDeviceManager_DeviceEventNotify(UserCanDevice canDevice, uint len, DeviceEvent_t[] events)
        {
            for (int i = 0; i < len; i++)
            {
                var deviceEvent = events[i];

                if (deviceEvent.EventTag == DeviceEventTagType_t.CanXRxOk)
                {
                    if ((deviceEvent.CanXRx.Flags & CANX_Packet_Flags.CanFd) == 0)
                    {
                        if ((deviceEvent.CanXRx.Identifier & 0x700) != 0x700) continue;
                        CanDatalinkPdu pdu = new CanDatalinkPdu()
                        {
                            DLC = deviceEvent.CanXRx.DataLen,
                            Data = new byte[8],
                            Id = deviceEvent.CanXRx.Identifier,
                            Timestamp = HighResolutionTimer.Milliseconds - _startTime,
                        };

                        Array.Copy(deviceEvent.CanXRx.Data, pdu.Data, deviceEvent.CanXRx.DataLen);
                        await _rxChannel.Writer.WriteAsync(pdu);
                       // Console.WriteLine("can data: " + BitConverter.ToString(deviceEvent.CanXRx.Data).Replace("-", " "));
                    }
                    else if ((deviceEvent.CanXRx.Flags & CANX_Packet_Flags.CanFd) != 0)
                    {
                        if ((deviceEvent.CanXRx.Identifier & 0x700) != 0x700) continue;
                        CanfdDatalinkPdu pdu = new CanfdDatalinkPdu()
                        {
                            DLC = deviceEvent.CanXRx.DataLen,
                            Data = new byte[deviceEvent.CanXRx.DataLen],
                            Id = deviceEvent.CanXRx.Identifier,
                            Timestamp = HighResolutionTimer.Milliseconds - _startTime,
                        };

                        Array.Copy(deviceEvent.CanXRx.Data, pdu.Data, deviceEvent.CanXRx.DataLen);

                        await _rxChannel.Writer.WriteAsync(pdu);
                       // Console.WriteLine("canfd data: " + BitConverter.ToString(deviceEvent.CanXRx.Data).Replace("-", " "));
                    }
                }
                else if (deviceEvent.EventTag == DeviceEventTagType_t.CanXTxReport && deviceEvent.CanXTxReport.ErrorCode == 0)
                {
                    if ((deviceEvent.CanXTxReport.Packet.Flags & CANX_Packet_Flags.CanFd) == 0)
                    {
                        CanDatalinkPdu pdu = new CanDatalinkPdu()
                        {
                            DLC = deviceEvent.CanXTxReport.Packet.DataLen,
                            Data = new byte[8],
                            Id = deviceEvent.CanXTxReport.Packet.Identifier,
                        };

                        Array.Copy(deviceEvent.CanXTxReport.Packet.Data, pdu.Data, deviceEvent.CanXTxReport.Packet.DataLen);
                        //Log.Information("TXId: " + pdu.Id.ToString("x") + "data: " + pdu.Data[0].ToString("x") + "dir:" + pdu.Dir);

                       // await _rxChannel.Writer.WriteAsync(pdu);

                       // Console.WriteLine("tx data: " + BitConverter.ToString(deviceEvent.CanXTxReport.Packet.Data).Replace("-", " "));
                    }
                    else if ((deviceEvent.CanXTxReport.Packet.Flags & CANX_Packet_Flags.CanFd) != 0)
                    {
                        CanfdDatalinkPdu pdu = new CanfdDatalinkPdu()
                        {
                            DLC = deviceEvent.CanXTxReport.Packet.DataLen,
                            Data = new byte[deviceEvent.CanXTxReport.Packet.DataLen],
                            Id = deviceEvent.CanXTxReport.Packet.Identifier,
                        };

                        Array.Copy(deviceEvent.CanXTxReport.Packet.Data, pdu.Data, deviceEvent.CanXTxReport.Packet.DataLen);

                        // await _rxChannel.Writer.WriteAsync(pdu);

                       // Console.WriteLine("txfd data: " + BitConverter.ToString(deviceEvent.CanXTxReport.Packet.Data).Replace("-", " "));
                    }
                }
            }
        }
    }
}
