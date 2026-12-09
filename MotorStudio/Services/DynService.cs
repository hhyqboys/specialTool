using Serilog;
using Sumarte.Protocols;
using Sumarte.Protocols.Diag;
using Sumarte.Ultilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO.Ports;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace MotorStudio.Services
{
    /// <summary>
    /// 
    /// </summary>
    public class DynService : INotifyPropertyChanged
    {
        /// <summary>
        /// The final update time
        /// </summary>
        public Int64 Timestamp { get; set; }

        /// <summary>
        /// The speed
        /// </summary>
        public uint Speed { get; set; }

        /// <summary>
        /// The torque
        /// </summary>
        public int Torque { get; set; }

        /// <summary>
        /// 
        /// </summary>
        protected Int64 _startTime = 0;
        /// <summary>
        /// Override the base no-virtual property to add a property changed notification
        /// </summary>
        //public bool Running
        //{
        //get => base.Running;
        //set
        //{
        //    base.Running = value;
        //    OnPropertyChanged();
        //}
        //}

        /// <summary>
        /// 
        /// </summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>
        /// The method is called by sub-class to notify the view that its view model 
        /// property has been changed.
        /// </summary>
        /// <param name="propertyName"></param>
        protected void OnPropertyChanged([CallerMemberName] String? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        /// <summary>
        /// The maximum size for receive buffer.
        /// </summary>
        public const int RX_BUF_SIZE = 32 * 1024;

        /// <summary>
        /// The name of the property port name.
        /// </summary>
        public string PortName = "COM1";

        /// <summary>
        /// The default seril port.
        /// </summary>
        private SerialPort? _port;

        /// <summary>
        /// The receive buffer.
        /// </summary>
        protected byte[] _rxBuffer = new byte[RX_BUF_SIZE];

        /// <summary>
        /// The receive buffer.
        /// </summary>
        protected byte[] _buffer = new byte[4096];

        /// <summary>
        /// The current buffer length.
        /// </summary>
        protected int _rxBufferLength = 0;

        /// <summary>
        /// 
        /// </summary>
        private Int64 PreTimestamp = 0;




        /// <summary>
        /// Swap byte order the given value
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static UInt32 Swap32(UInt32 value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Array.Reverse(bytes);
            return BitConverter.ToUInt32(bytes, 0);
        }

        /// <summary>
        /// Calculate the given data checksum.
        /// </summary>
        /// <param name=""></param>
        /// <param name="offset"></param>
        /// <param name="length"></param>
        /// <returns></returns>
        public static UInt16 CalcChecksum(byte[] data, int offset, int length)
        {
            byte aux = 0;

            // Verify the length.
            if (offset + length < data.Length)
            {
                // Acculate the bytes.
                for (int i = offset; i < (offset + length); i++)
                {
                    aux += data[i];
                }
            }

            // Fix the checksum.
            UInt16 checksum = (UInt16)((aux << 8) | (byte)(~aux));

            return checksum;
        }


        public void setStarttime(Int64 time)
        {
            _startTime = time;
        }
        /// <summary>
        /// Set the default parameter for UART datalink.
        /// </summary>
        public DynService()
        {

        }

        /// <summary>
        /// The method is used to open a serial port and start receiving data.
        /// </summary>
        /// <returns></returns>
        public async Task<int> Open(string portName)
        {
            int result;

            _rxBufferLength = 0;
            PortName = portName;

            // Save the start time.
            Timestamp = HighResolutionTimer.Milliseconds;

            // Open the serial port here.
            result = await Task<int>.Run(() =>
            {
                try
                {
                    // Set the seril port with the parameters.
                    _port = new SerialPort()
                    {
                        PortName = PortName,
                        BaudRate = 19200,
                        DataBits = 8,
                        StopBits = (StopBits)1
                    };
                    _port.DataReceived += OnDataReceived;
                    _port.Open();
                    return 0; // Serial port opened successfully
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to open serial port");
                    return -1;
                }
            });

            return result;
        }

        /// <summary>
        /// Stop the service.
        /// </summary>
        /// <returns></returns>
        public async Task<int> Close()
        {
            _port?.Close();

            return await Task.FromResult(0);
        }

        /// <summary>
        /// The method will be called when data received from UART.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                if (_port != null)
                {
                    // Create a buffer to save the received data.
                    int bytesToRead = _port.BytesToRead < _buffer.Length ? _port.BytesToRead : _buffer.Length;

                    // Read the data
                    _port.Read(_buffer, 0, bytesToRead);

                    // Add the data into the receiving buffer
                    lock (_rxBuffer)
                    {
                        //bytesToRead = _rxBufferLength + bytesToRead > RX_BUF_SIZE ? RX_BUF_SIZE - _rxBufferLength : bytesToRead;
                        if (_rxBufferLength + bytesToRead <= RX_BUF_SIZE)
                        {
                            Array.Copy(_buffer, 0, _rxBuffer, _rxBufferLength, bytesToRead);
                            _rxBufferLength += bytesToRead;
                        }
                        else
                        {
                            Log.Error("UART receive buffer overflow");
                        }
                    }

                    // Parse the pdus in thread pool.
                    ThreadPool.QueueUserWorkItem(state =>
                    {
                        try
                        {
                            while (true)
                            {
                                int length;

                                lock (_rxBuffer)
                                {
                                    // Try to parse out the data from the receiving buffer.
                                    length = Parse(_rxBuffer, _rxBufferLength);

                                    if (length <= 0)
                                        break;

                                    // Remove
                                    Array.Copy(_rxBuffer, length, _rxBuffer, 0, _rxBufferLength - length);
                                    _rxBufferLength -= length;
                                }

                                // Dispatch the received data.
                                if (PreTimestamp != Timestamp)
                                {
                                    PreTimestamp = Timestamp;
                                    OnPropertyChanged("Update");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Log.Error(ex, "Failed to parse the data from the UART receive buffer");
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to receive data from the UART");
            }
        }

        /// <summary>
        /// Try to parse the data from the given buffer.
        /// </summary>
        /// <param name="buffer"></param>
        /// <param name="length"></param>
        /// <returns></returns>
        private int Parse(byte[] buffer, int length)
        {
            int offset = 0;

            // Check the valid pdu head
            if (length < 8)
                return -1;

            // Search the start Tag.
            while (length - offset > 0)
            {
                ushort crc = (ushort)(((ushort)buffer[offset + 7] << 8) | buffer[offset + 6]);

                if (crc == CRC16.Calculate(buffer, offset, offset + 6))
                {
                    Timestamp = HighResolutionTimer.Milliseconds - _startTime;

                    uint torque = (uint)(((uint)buffer[offset + 2])
                            | ((uint)buffer[offset + 1] << 8)
                            | ((uint)buffer[offset] << 16));
                    if ((torque & 0x800000) != 0)
                    {
                        torque = torque | 0xFF000000;
                    }
                    Torque = unchecked((int)torque);

                    Speed = (uint)(((uint)buffer[offset + 5])
                            | ((uint)buffer[offset + 4] << 8)
                            | ((uint)buffer[offset + 3] << 16));

                    return offset + 8;
                }

                //Console.WriteLine("Failed to parse the DYN200");
                offset++;
            }

            return 0;
        }
    }
}
