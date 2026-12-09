using David.CanBus;
using Serilog;
using Sumarte.Protocols;
using Sumarte.Protocols.Uart;
using System.Threading.Channels;
using System.Xml.Serialization;
using XaDemoByNoServer;

namespace Sumarte.Adapters.Models
{
    public class UserCanDevice : IUserCanDevice
    {
        public CanDevice? CanDevice { get; set; }
    }
    /// <summary>
    /// The XA163 adapter
    /// </summary>
    public class XaAdapter : Adapter
    {
        public static DeviceManager<UserCanDevice>? DeviceManager { get; set; } = null;

        [XmlIgnore]
        public XaDatalink xaDatalink { get; set; }

        private static readonly object lockObject = new object();
        // <summary>
        /// The baudrate of the uart
        /// </summary>
        public int Baudrate
        {
            get => _baudrate;
            set
            {
                _baudrate = value;
                Datalinks[0].SetParameter<int>(XaDatalink.BAUDRATE, value);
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
                Datalinks[0].SetParameter<uint>(XaDatalink.HIGH_SPEED_BAUDRATE, value);
            }
        }

        /// <summary>
        /// The received CAN datalink PDU buffered here.
        /// </summary>
        private int _baudrate = 500000;
        private uint _highSpeedBaudRate = 1000000;

        public XaAdapter() : base()
        {
            Name = "XA163 CAN Adapter 1.0";
            // Create the first channel.
            
            xaDatalink =new XaDatalink();
            Datalinks = new List<Datalink>() { xaDatalink };

        }

        public override async Task<int> StartAsync()
        {
            int result = -1;

            // Only start the device which is not running.
            if (!Running)
            {
                if (Datalinks.Count > 0)
                {
                    Datalinks.RemoveRange(1, Datalinks.Count - 1);
                }
                result = await Task<int>.Run(async () =>
                {
                    result = 0;
                    xaDatalink.init();
                    result = await xaDatalink.StartAsync();
                    if (result == 0) Running = true;
                    return result;
                });
            }

            return result;
        }

        public override async Task<int> StopAsync()
        {
            int result = -1;

            // Only stop the device which is running.
            if (Running)
            {
                // Walk through all datalink channel to cloase them.
                foreach (Datalink datalink in Datalinks)
                {
                    result = await datalink.StopAsync();
                }
            }
            Running = false;
            return result;
        }
    }
}
