using Serilog;
using Sumarte.Protocols.Transforms;
using Sumarte.Ultilities;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows;
using Sumarte.Protocols;

namespace Sumarte.Protocols.Zlg
{
    [StructLayout(LayoutKind.Sequential)]
    public struct ZCAN
    {
        public uint acc_code;
        public uint acc_mask;
        public uint reserved;
        public byte filter;
        public byte timing0;
        public byte timing1;
        public byte mode;
    };

    [StructLayout(LayoutKind.Sequential)]
    public struct CANFD
    {
        public uint acc_code;
        public uint acc_mask;
        public uint abit_timing;
        public uint dbit_timing;
        public uint brp;
        public byte filter;
        public byte mode;
        public UInt16 pad;
        public uint reserved;

    };

    [StructLayout(LayoutKind.Explicit)]
    public struct ZCAN_CHANNEL_INIT_CONFIG
    {
        [FieldOffset(0)]
        public uint can_type; //type:TYPE_CAN TYPE_CANFD

        [FieldOffset(4)]
        public ZCAN can;

        [FieldOffset(4)]
        public CANFD canfd;
    };

    public class Define
    {
        public const int TYPE_CAN = 0;
        public const int TYPE_CANFD = 1;

        public const int ZCAN_USBCANFD_100U = 42;
        public const int ZCAN_USBCANFD_200U = 41;
        public const int ZCAN_USBCANFD_400U = 76;
        public const int ZCAN_USBCANFD_800U = 59;
        public const int ZCAN_USBCANFD_MINI = 43;

        public const int STATUS_ERR = 0;
        public const int STATUS_OK = 1;
    };

    [StructLayout(LayoutKind.Sequential)]
    public struct canfd_frame
    {
        public uint can_id;  /* 32 bit MAKE_CAN_ID + EFF/RTR/ERR flags */
        public byte len;     /* frame payload length in byte */
        public byte flags;   /* additional flags for CAN FD,i.e error code */
        public byte __res0;  /* reserved / padding */
        public byte __res1;  /* reserved / padding */
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
        public byte[] data/* __attribute__((aligned(8)))*/;
    };

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ZCANCANFDData
    {
        public UInt64 timeStamp;
        public UInt32 flag;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public byte[] extraData;                                    //未使用  
        public canfd_frame frame;                                   //实际报文结构体
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ZCANDataObj
    {
        public byte dataType;                                       //1-can/canfd数据。
        public byte chnl;                                           //数据通道 
        public UInt16 flag;                                         //未使用
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public byte[] extraData;                                    //未使用  
        public ZCANCANFDData zcanCANFDData;                         //报文结构体
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public byte[] reserve;                                      //用于字节对齐 
    }

    public class ZLGFlag
    {
        public const uint CANFD_FLAG = 0x1;              //1代表CANFD报文，0代表CAN报文
        public const uint TXDELAY_FLAG = 0x4;            //发送有效，队列发送标志位
        public const uint TRANSMIT_TYPE_FLAG = 0x0;      //正常发送
        public const uint TXECHOREQUEST_FLAG = 0x100;    //发送回显请求，发送有效
        public const uint TXECHOED_FLAG = 0x200;         //发送回显标志，接收有效
    }

    /// <summary>
    /// The datalink which implements the serial port (UART) transmtting and receiving.
    /// </summary>
    public class ZlgDatalink : CanfdDatalink
    {
        // Call function
        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern IntPtr ZCAN_InitCAN(IntPtr device_handle, uint can_index, IntPtr pInitConfig);

        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern uint ZCAN_SetValue(IntPtr device_handle, string path, byte[] value);

        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern uint ZCAN_StartCAN(IntPtr channel_handle);

        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern uint ZCAN_ResetCAN(IntPtr channel_handle);

        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        // pTransmit -> ZCAN_TransmitFD_Data
        public static extern uint ZCAN_TransmitData(IntPtr device_handle, IntPtr pTransmit, uint len);

        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern uint ZCAN_GetReceiveNum(IntPtr channel_handle, byte type);

        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern uint ZCAN_ReceiveData(IntPtr device_handle, IntPtr data, uint len, int wait_time = -1);
        // 调用函数
        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern IntPtr ZCAN_OpenDevice(uint device_type, uint device_index, uint reserved);

        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern uint ZCAN_IsDeviceOnLine(IntPtr device_handle);

        private const int CANFD_BRS = 0x01; /* bit rate switch (second bitrate for payload data) */
        private long _startTime = 0;

        private IntPtr DeviceHandle { get; set; }
        private IntPtr channelHandle { get; set; }
        private int DeviceChannel { get; set; }
        private bool Resistance { get; set; }

        public bool IsCan { get; set; }

        public void setIsCan(bool value)
        { 
            IsCan = value;
        }

        /// <summary>
        /// The received CAN datalink PDU buffered here.
        /// </summary>

        public ZlgDatalink() : base()
        {
        }
        public void setDeviceHandle(IntPtr ptr)
        {
            DeviceHandle = ptr;
        }
        public void setDeviceChannel(int channel)
        {
            DeviceChannel = channel - 1;
        }

        public void setResistance(bool resistance)
        {
            Resistance = resistance;
        }
        public override bool Available()
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// The method is used to open the channel and start transmitting and receiving messages.
        /// </summary>
        /// <returns>0 if successful</returns>
        public override async Task<int> StartAsync()
        {

            int result = 0;
            uint ret = 0;
            // Only start the protocol if is not running.
            if (!Running)
            {
                // Only start the protocol if the dapter is running.
                //if (Adapter?.Running ?? false)
                {
                    // Configure the channel.
                    ZCAN_CHANNEL_INIT_CONFIG config_ = new ZCAN_CHANNEL_INIT_CONFIG
                    {
                        can_type = Define.TYPE_CANFD,  // 1
                        canfd = new CANFD
                        {
                            mode = 0,                  // 正常工作模式
                            filter = 0,
                            acc_code = 0,
                            acc_mask = 0xFFFFFFFF
                        }
                    };
                  
                    //Log.Debug("Open ZLG device 0 index 0 channel, type 0152");
                    try
                    {
                        //设置 CANFD 标准（0=ISO 11898-1:2015，1=Non-ISO）
                        ret = ZCAN_SetValue(DeviceHandle, $"{DeviceChannel}/canfd_standard", Encoding.ASCII.GetBytes("0"));
                        //Set merge acceptance
                        //ret = ZCAN_SetValue(DeviceHandle, $"{DeviceChannel}/set_device_recv_merge", Encoding.ASCII.GetBytes("0"));
                        //set baud rate
                        var baudRate = GetParameter<Int32>(BAUDRATE);
                        var highSpeedBaudRate = GetParameter<UInt32>(HIGH_SPEED_BAUDRATE);
                        //设置 CANFD 仲裁段和数据段波特率
                        ret = ZCAN_SetValue(DeviceHandle, $"{DeviceChannel}/canfd_abit_baud_rate", Encoding.ASCII.GetBytes(baudRate.ToString() ?? ""));
                        ret = ZCAN_SetValue(DeviceHandle, $"{DeviceChannel}/canfd_dbit_baud_rate", Encoding.ASCII.GetBytes(highSpeedBaudRate.ToString() ?? ""));
                        //开启合并接收
                        ret = ZCAN_SetValue(DeviceHandle, $"{DeviceChannel}/set_device_recv_merge", Encoding.ASCII.GetBytes("1"));

                        //使能终端电阻
                        ret = ZCAN_SetValue(DeviceHandle, $"{DeviceChannel}/initenal_resistance", Encoding.ASCII.GetBytes( "1" ));

                        ret = ZCAN_SetValue(DeviceHandle, $"{DeviceChannel}/tx_timeout", Encoding.ASCII.GetBytes("50"));

                        IntPtr pConfig = Marshal.AllocHGlobal(Marshal.SizeOf(config_));
                        Marshal.StructureToPtr(config_, pConfig, true);

                        channelHandle = ZCAN_InitCAN(DeviceHandle, (uint)DeviceChannel, pConfig);
                        

                       if (ZCAN_StartCAN(channelHandle) != Define.STATUS_OK)
                        {
                            result = -1;
                        }

                        Marshal.FreeHGlobal(pConfig);

                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex.Message);
                        Log.Error(ex.StackTrace ?? "exception stack is null");
                        result = -1;
                        //ZCAN_CloseDevice(DeviceHandle);
                    }
                }
            }
            // Call the base class to start receiving and transmitting tasks.
            //if (result != -1) result = await base.StartAsync();
           await base.StartAsync();
            // Save the start time.
            _startTime = HighResolutionTimer.Milliseconds;
            return result;
        }

        public override async Task<int> StopAsync()
        {
            // Call the base class to stop transmitting and receiving.
            int result = await base.StopAsync();
            string path = 0 + "/clear_auto_send";
            string value = "0";
            uint res = ZCAN_SetValue(DeviceHandle, path, Encoding.ASCII.GetBytes(value));
            if (ZCAN_ResetCAN(DeviceHandle) != Define.STATUS_OK)
            {
                result = -1;
            }

            Running = false;
            return result;
        }
        /// <summary>
        /// 1:extend frame 0:standard frame
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        public bool IsEFF(uint id)//1:extend frame 0:standard frame
        {
            return !!Convert.ToBoolean((id & 0x80000000U));
        }
        /// <summary>
        /// Call the method to transmit the given PDU to the channel.
        /// </summary>
        /// <param name="pdu">The CAN datalink PDU</param>
        /// <returns>0 if successful</returns>
        /// 

        protected override int Transmit(Pdu pdu)
        {
            IntPtr ptr = IntPtr.Zero;
            if (DeviceHandle == IntPtr.Zero)
            {
                return -1;
            }
            try
            {
                int result = 0;
                if (pdu == null || pdu?.Data == null)
                {
                    return -1;
                }
                //Default disable canFD acceleration
                int canfd_exp_index = 0;
                //The echo needs to enable the merge and send mode. Below, we will use Zhou Ligong to merge and send
                byte length = 0;
                if (pdu is CanfdDatalinkPdu)
                {
                    var pdu1 = (CanfdDatalinkPdu)pdu;
                    length = pdu1.DLC;
                }
                else
                {
                    var pdu1 = (CanDatalinkPdu)pdu;
                    length = pdu1.DLC;
                }

                ZCANDataObj data_ = new ZCANDataObj();
                //Physical data channel
                data_.chnl = (byte)DeviceChannel;
                //Can/canfd message
                data_.dataType = 1;
                //If CANFD type is selected, press or mark the CANFD flag bit
                if (pdu is CanfdDatalinkPdu) data_.zcanCANFDData.flag = data_.zcanCANFDData.flag | ZLGFlag.CANFD_FLAG;
                data_.zcanCANFDData.flag = data_.zcanCANFDData.flag | ZLGFlag.TRANSMIT_TYPE_FLAG;
                //CANFD acceleration flag
                data_.zcanCANFDData.frame.flags = (byte)((canfd_exp_index != 0) ? CANFD_BRS : 0);
                data_.zcanCANFDData.frame.can_id = MakeCanId(pdu);
                data_.zcanCANFDData.frame.data = new byte[64];
                //data_.zcanCANFDData.frame.len = (byte)SplitData(pdu.Data, ref data_.zcanCANFDData.frame.data, length);
                SplitData(pdu.Data, ref data_.zcanCANFDData.frame.data, length);
                int len = GetLengthFromDLC(length);

                data_.zcanCANFDData.frame.len = (byte)len;

                ptr = Marshal.AllocHGlobal(Marshal.SizeOf(data_));
                Marshal.StructureToPtr(data_, ptr, true);
                result = (int)ZCAN_TransmitData(DeviceHandle, ptr, 1);

                if (result != 1)
                {
                    Log.Information("fail in send");
                }

                return result;
            }
            catch (Exception ex)
            {
                Log.Error(ex.Message);
                Log.Error(ex.StackTrace ?? "exception stack is null");
                return -1;
            }
            finally
            {
                if (ptr != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
        }
        //拆分text到发送data数组
        private int SplitData(byte[] data, ref byte[] transData, int maxLen)
        {
            for (int i = 0; (i < maxLen) && (i < data.Length); i++)
            {
                transData[i] = Convert.ToByte(data[i]);
            }
            return data.Length;
        }

        private uint MakeCanId(Pdu pdu)
        {
            uint result = 0;
            if (pdu is CanfdDatalinkPdu)
            {
                result = ((CanfdDatalinkPdu)pdu).Id;
            }
            else if (pdu is CanDatalinkPdu)
            {
                result = ((CanDatalinkPdu)pdu).Id;
            }
            return result;
        }


        /// <summary>
        /// Call the method to try receive a new PDU from the channel.
        /// </summary>
        /// <returns>A new CAN datalink Pdu</returns>
        protected override Pdu? Receive()
        {
            if (DeviceHandle == IntPtr.Zero)
            {
                return null;
            }
            Pdu? pdu = null;
            lock (this)
            {
                try
                {

                    uint len = ZCAN_GetReceiveNum(DeviceHandle, 2); //Merge receive type 2
                    if (len > 0)
                    {
                        //The maximum number of messages that can be read at once is 10000
                        len = len > 10000 ? 10000 : len;
                        ZCANDataObj[] data_obj = new ZCANDataObj[len];
                        int size = Marshal.SizeOf(typeof(ZCANDataObj));
                        IntPtr ptr = Marshal.AllocHGlobal((int)len * size);
                        //Transfer the handle of the device
                        len = ZCAN_ReceiveData(DeviceHandle, ptr, 1, 50);
                        for (int i = 0; i < len; ++i)
                        {
                            //data_obj[i] = (ZCANDataObj)Marshal.PtrToStructure(
                            //    (IntPtr)((Int64)ptr + i * size), typeof(ZCANDataObj));
                            IntPtr currentPtr = (IntPtr)((Int64)ptr + i * size);
                            ZCANDataObj? structure = (ZCANDataObj?)Marshal.PtrToStructure(currentPtr, typeof(ZCANDataObj));

                            if (structure != null)
                            {
                                data_obj[i] = (ZCANDataObj)structure; // 这里进行装箱操作
                            }
                            else
                            {
                                // 处理 null 的情况，例如抛出异常或记录日志
                            }

                        }
                        //ZCANDataObj data = (ZCANDataObj)Marshal.PtrToStructure(
                        //       (IntPtr)((Int64)ptr + 1 * size), typeof(ZCANDataObj));
                        //Analyze whether it is a CAN or CANFD message
                        for (int i = 0; i < len; ++i)
                        {
                            ZCANDataObj data = data_obj[i];
                            if (data.dataType != 1)
                            {
                                if (data.dataType == 2)
                                {
                                    // Received error frame. If it is not a CAN/CANFD message, ignore it directly
                                    continue;
                                }
                                if (data.dataType == 5)
                                {
                                    // Received bus utilization packet
                                    continue;

                                }
                            }
                            else
                            {
                                bool IsFd = Convert.ToBoolean(data.zcanCANFDData.flag & ZLGFlag.CANFD_FLAG);
                                bool IsSend = Convert.ToBoolean(data.zcanCANFDData.flag & ZLGFlag.TXECHOED_FLAG);
                                if (IsFd)
                                {
                                    pdu = new CanfdDatalinkPdu
                                    {
                                        Id = data.zcanCANFDData.frame.can_id,
                                        DLC = GetDLCFromLength(data.zcanCANFDData.frame.len),
                                        Data = data.zcanCANFDData.frame.data,
                                        Flags = data.zcanCANFDData.frame.flags,
                                        Timestamp = HighResolutionTimer.Milliseconds - _startTime,
                                    };
                                }
                                else
                                {
                                    pdu = new CanDatalinkPdu
                                    {
                                        Id = data.zcanCANFDData.frame.can_id,
                                        DLC = GetDLCFromLength(data.zcanCANFDData.frame.len),
                                        Data = data.zcanCANFDData.frame.data,
                                        Timestamp = HighResolutionTimer.Milliseconds - _startTime,
                                    };

                                }
                            }
                        }
                        Marshal.FreeHGlobal(ptr);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex.Message);
                    Log.Error(ex.StackTrace ?? "exception stack is null");
                }
            }
            return pdu;
        }


        /// <summary>
        /// Call the method to try receive a new PDU from the channel.
        /// </summary>
        /// <returns>A new CAN datalink Pdu</returns>
        protected override Pdu[] Receives()
        {
            IntPtr ptr = IntPtr.Zero;
            List<Pdu> pdus = new List<Pdu>();

            if (DeviceHandle == IntPtr.Zero)
            {
                return pdus.ToArray();
            }

            lock (this)
            {
                try
                {
                    uint len = ZCAN_GetReceiveNum(DeviceHandle, 0); //Merge receive type 2
                    if (len > 0)
                    {
                        //The maximum number of messages that can be read at once is 10000

                        int size = Marshal.SizeOf(typeof(ZCANDataObj));
                        ptr = Marshal.AllocHGlobal((int)len * size);

                        ////Abnormal lag solution requires high-load lab testing
                        //if (ptr != IntPtr.Zero)
                        //{
                        //Transfer the handle of the device
                        len = ZCAN_ReceiveData(DeviceHandle, ptr, len, 50);
                        for (int i = 0; i < len; ++i)
                        {
                            //ZCANDataObj data = (ZCANDataObj)Marshal.PtrToStructure(
                            //    (IntPtr)((Int64)ptr + i * size), typeof(ZCANDataObj));
                            IntPtr currentPtr = (IntPtr)((Int64)ptr + i * size);
                            object? result = Marshal.PtrToStructure(currentPtr, typeof(ZCANDataObj));

                            if (result is ZCANDataObj data)
                            {
                                if ((data.zcanCANFDData.frame.can_id & 0x700) != 0x700) continue;
                                if (data.dataType != 1)
                                {
                                    if (data.dataType == 2)
                                    {
                                        // Received error frame. If it is not a CAN/CANFD message, ignore it directly
                                        continue;
                                    }
                                    if (data.dataType == 5)
                                    {
                                        // Received bus utilization packet
                                        continue;

                                    }
                                }
                                else
                                {
                                    bool IsFd = Convert.ToBoolean(data.zcanCANFDData.flag & ZLGFlag.CANFD_FLAG);
                                    bool IsSend = Convert.ToBoolean(data.zcanCANFDData.flag & ZLGFlag.TXECHOED_FLAG);

                                    if (IsFd)
                                    {
                                        var pdu = new CanfdDatalinkPdu
                                        {
                                            Id = data.zcanCANFDData.frame.can_id,
                                            DLC = GetDLCFromLength(data.zcanCANFDData.frame.len),
                                            Data = data.zcanCANFDData.frame.data,
                                            Flags = data.zcanCANFDData.frame.flags,
                                            Timestamp = HighResolutionTimer.Milliseconds - _startTime,
                                            Tx= IsSend,
                                        };
                                        string formated = BitConverter.ToString(pdu.Data);
                                        //Log.Information($"Zlg fd Rx: DLC: {pdu.DLC} Data:{formated}");
                                        pdus.Add(pdu);
                                    }
                                    else
                                    {
                                        var pdu = new CanDatalinkPdu
                                        {
                                            Id = data.zcanCANFDData.frame.can_id,
                                            DLC = GetDLCFromLength(data.zcanCANFDData.frame.len),
                                            Data = data.zcanCANFDData.frame.data,
                                            Flags = data.zcanCANFDData.frame.flags,
                                            Timestamp = HighResolutionTimer.Milliseconds - _startTime,
                                            Tx = IsSend,
                                        };
                                        string formated = BitConverter.ToString(pdu.Data);
                                        //Log.Information($"Zlg Rx: DLC: {pdu.DLC} Data:{formated}");
                                        pdus.Add(pdu);
                                    }
                                }
                            }
                        }

                        //}
                        //else
                        //{
                        // Log.Error("Memory distribution error.")
                        //}
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex.Message);
                    Log.Error(ex.StackTrace ?? "exception stack is null");
                }
            }
            // Make sure to release memory
            if (ptr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(ptr);
            }
            return pdus.ToArray();
        }
    }
}
