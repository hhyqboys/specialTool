
using Serilog;
using Sumarte.Protocols;
using Sumarte.Protocols.Uart;
using System;
using System.ComponentModel;
using System.IO.Ports;
using System.Runtime.Serialization;

namespace Sumarte.Adapters.Models
{
    /// <summary>
    /// The virtual adapter device for UART interface. It used to be compatible with the framework.
    /// </summary>
    public class UartAdapter : Adapter
    {
        private string? _portName;
        private int _baudrate;
        private int _dataBits;
        private int _stopBits;

        /// <summary>
        /// The port name of the uart.
        /// </summary>
        public string? PortName
        {
            get => _portName;
            set
            {
                _portName = value;
                Datalinks[0].SetParameter<string>(UartDataLink.PORT_NAME, value ?? "COM1");
            }
        }

        /// <summary>
        /// The baudrate of the uart
        /// </summary>
        public int Baudrate
        {
            get => _baudrate;
            set
            {
                _baudrate = value;
                Datalinks[0].SetParameter<int>(UartDataLink.BAUDRATE, value);
            }
        }

        /// <summary>
        /// The data field bits length
        /// </summary>
        public int DataBits
        {
            get => Datalinks[0].GetParameter<int>(UartDataLink.DATA_BITS);
            set
            {
                _dataBits = value;
                Datalinks[0].SetParameter<int>(UartDataLink.DATA_BITS, value);
            }
        }

        /// <summary>
        /// The stop bits length.
        /// </summary>
        public int StopBits
        {
            get => Datalinks[0].GetParameter<int>(UartDataLink.STOP_BITS);
            set
            {
                _stopBits = value;
                Datalinks[0].SetParameter<int>(UartDataLink.STOP_BITS, value);
            }
        }

        /// <summary>
        /// Create a valid UART datalink for the adapter.
        /// </summary>
        public UartAdapter() => Datalinks = new List<Datalink>() { new UartDataLink() };

        /// <summary>
        /// Call  the method after the adapter be successful loaded.
        /// </summary>
        [OnDeserialized]
        public void OnDeserialize()
        {
            PortName = _portName;
            Baudrate = _baudrate;
            DataBits = _dataBits;
            StopBits = _stopBits;
        }

        /// <summary>
        /// The method is used to cloase the UART device and its all available channels.
        /// </summary>
        /// <returns></returns>
        public override async Task<int> StopAsync()
        {
            int result = 0;

            // Only stop the device which is running.
            if (Running)
            {
                // Close the all available channels.
                //foreach (var datalink in Datalinks)
                //{
                //    await datalink.StopAsync();
                //}
                await Datalinks[0].StopAsync();
                // Clear running flag.
                Running = false;
            }

            return result;
        }
        /// <summary>
        /// The method is used to open the adapter device. However, the uart does not required a 
        /// dedicated start operation at all.
        /// </summary>
        /// <returns>Always return 0</returns>
        public override async Task<int> StartAsync()
        {
            int result = 0;
            // The uart device does not require a dedicated open operation. 
            //await Task.Delay(1);

            // Close the all available channels.
            if(PortName != null)
            {
                if (Datalinks.Count > 0)
                {
                    Datalinks.RemoveRange(1, Datalinks.Count - 1);
                }
                Datalinks[0].SetParameter<string>(UartDataLink.PORT_NAME, PortName);
                result = await Datalinks[0].StartAsync();


            }
            else
            {
                Log.Error("The port name is not set.");
                result = -1;
            }
            // Set running flag.

            if (result == 0) Running = true;
            return result;
        }
    }
}