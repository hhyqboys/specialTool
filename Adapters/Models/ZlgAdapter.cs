using Serilog;
using Sumarte.Protocols;
using Sumarte.Protocols.Transforms;
using Sumarte.Protocols.Zlg;
using System;
using System.ComponentModel;
using System.IO.Ports;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Xml.Serialization;

namespace Sumarte.Adapters.Models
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

    public struct ZCAN_DEVICE_INFO
    {
        public ushort hw_Version;        // 对应 USHORT
        public ushort fw_Version;        // 对应 USHORT
        public ushort dr_Version;        // 对应 USHORT
        public ushort in_Version;        // 对应 USHORT
        public ushort irq_Num;           // 对应 USHORT
        public byte can_Num;             // 对应 BYTE
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 20)]
        public string str_Serial_Num;    // 对应 UCHAR[20]
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 40)]
        public string str_hw_Type;       // 对应 UCHAR[40]
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public ushort[] reserved;        // 对应 USHORT[4]
    }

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

    public struct DeviceInfo
    {
        public uint device_type;  //设备类型
        public uint channel_count;//设备的通道个数
        public DeviceInfo(uint type, uint count)
        {
            device_type = type;
            channel_count = count;
        }
    };

    public class ZLGFlag
    {
        public const uint CANFD_FLAG = 0x1;              //1代表CANFD报文，0代表CAN报文
        public const uint TXDELAY_FLAG = 0x4;            //发送有效，队列发送标志位
        public const uint TRANSMIT_TYPE_FLAG = 0x0;      //正常发送
        public const uint TXECHOREQUEST_FLAG = 0x100;    //发送回显请求，发送有效
        public const uint TXECHOED_FLAG = 0x200;         //发送回显标志，接收有效
    }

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

    /// <summary>
    /// The virtual adapter device for UART interface. It used to be compatible with the framework.
    /// </summary>
    public class ZlgAdapter : Adapter
    {
        // 调用函数
        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern IntPtr ZCAN_OpenDevice(uint device_type, uint device_index, uint reserved);

        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern uint ZCAN_CloseDevice(IntPtr device_handle);

        [DllImport("zlgcan.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern uint ZCAN_GetDeviceInf(IntPtr device_handle, ref ZCAN_DEVICE_INFO pInfo);

        [XmlIgnore]
        public ZlgDatalink zlgDatalink;

        /// <summary>
        /// Get the device handle
        /// </summary>
        public static IntPtr device_handle = IntPtr.Zero;
        private int _baudrate = 500000;
        private uint _highSpeedBaudRate = 1000000;

        public uint devIndex { get; set; }
        // <summary>
        /// The baudrate of the uart
        /// </summary>
        public int Baudrate
        {
            get => _baudrate;
            set
            {
                _baudrate = value;
                zlgDatalink.SetParameter<int>(ZlgDatalink.BAUDRATE, value);
            }
        }

        /// <summary>
        /// Gets or sets the high-speed baud rate for CAN FD.
        /// </summary>
        public uint HighSpeedBaudRate
        {
            get => _highSpeedBaudRate;
            set
            {
                _highSpeedBaudRate = value;
                zlgDatalink.SetParameter<uint>(ZlgDatalink.HIGH_SPEED_BAUDRATE, value);
            }
        }
        public ZlgAdapter() : base()
        {
            Name = "ZLG CAN Adapter 1.0";
            devIndex = 0;
            
            // Create the first channel.
            zlgDatalink = new ZlgDatalink();
            Datalink datalink = (Datalink)zlgDatalink;
            //datalink.Adapter = this;
            Datalinks = new List<Datalink>() { datalink };
        }

        public void SetDeviceIndex(uint index)
        {
            devIndex = index;
        }

        /// <summary>
        /// open devices
        /// </summary>
        /// <returns></returns>
        public override async Task<int> StartAsync()
        {
            int result = 0;
            if (Datalinks.Count > 0)
            {
                Datalinks.RemoveRange(1, Datalinks.Count - 1);
            }
            // Only start the device which is not running.
            if (!Running)
            {
                result = await Task<int>.Run(async () =>
                {
                    int result = 0;
                    // Call native method to open the device.
                    try
                    {
                        device_handle = ZCAN_OpenDevice(Define.ZCAN_USBCANFD_200U, devIndex, (uint)0);

                        zlgDatalink.setDeviceHandle(device_handle);
                        zlgDatalink.setDeviceChannel(1);
                        zlgDatalink.setDeviceHandle(device_handle);
                        if (device_handle != IntPtr.Zero)
                        {
                            // Set the running flag.
                            Running = true;


                            Log.Information("Successed to open the CANFD");
                            result = 0;
                        }
                        else
                        {
                            Log.Error("Failed to open the CANFD Index=" + devIndex);
                            result = -1;
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Error("Device open failed:" + ex.Message);
                        Log.Error(ex.StackTrace ?? "exception stack is null");
                        result = -1;
                    }
                    return result;
                });
            }

            return result;
        }

        /// <summary>
        /// close devices
        /// </summary>
        /// <returns></returns>
        public override async Task<int> StopAsync()
        {
            int result = 0;

            // Only stop the device which is running.
            if (Running)
            {
                // Walk through all datalink channel to cloase them.
                foreach (Datalink datalink in Datalinks)
                {
                    result = await datalink.StopAsync();
                }

                Running = false;
            }

            result = (int)ZCAN_CloseDevice(device_handle);

            if (result != 1)
            {
                Log.Error("Failed to close the CANFD");
            }
            else
            {
                result = 0;
                Log.Information("Close the CANFD successfully");
            }

            return result;
        }

    }
}