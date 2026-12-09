
using Serilog;
using Sumarte.Ultilities;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows;

namespace Sumarte.Protocols.Uart
{
    /// <summary>
    /// The datalink which implements the serial port (UART) transmtting and receiving.
    /// </summary>
    public class UartDataLink : Datalink
    {
        /// <summary>
        /// The name of the property port name.
        /// </summary>
        public const string PORT_NAME = "port_name";

        /// <summary>
        /// The name of the property data bits.
        /// </summary>
        public const string DATA_BITS = "data_bits";

        /// <summary>
        /// The name of the property stop bits.
        /// </summary>
        public const string STOP_BITS = "stop_bits";

        /// <summary>
        /// The message head.
        /// </summary>
        public const UInt16 MSG_HEAD = 0x55AA;

        /// <summary>
        /// The maximum size for receive buffer.
        /// </summary>
        public const int RX_BUF_SIZE = 32 * 1024;

        /// <summary>
        /// The default seril port.
        /// </summary>
        private SerialPort? _port;

        /// <summary>
        /// Use to cache the transmitting pdus.
        /// </summary>
        protected Channel<Pdu> _txChannel;

        /// <summary>
        /// Only used to cached the transmitted pdus.
        /// </summary>
        protected Channel<Pdu> _fdbkChannel;

        /// <summary>
        /// The received message cached here.
        /// </summary>
        protected Channel<Pdu> _rxChannel;

        /// <summary>
        /// The transmitting task.
        /// </summary>
        protected Task<int>? _txTask;

        /// <summary>
        /// The callcellation token source used to terminate the task.
        /// </summary>
        protected CancellationTokenSource? _cts;

        /// <summary>
        /// The receive buffer.
        /// </summary>
        protected byte[] _rxBuffer = new byte[RX_BUF_SIZE];

        /// <summary>
        /// The current buffer length.
        /// </summary>
        protected int _rxBufferLength = 0;

        /// <summary>
        /// The last start time.
        /// </summary>
        protected Int64 _startTime = 0;

        /// <summary>
        /// Swap byte order the given value
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static UInt16 Swap16(UInt16 value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Array.Reverse(bytes);
            return BitConverter.ToUInt16(bytes, 0);
        }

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

        /// <summary>
        /// Set the default parameter for UART datalink.
        /// </summary>
        public UartDataLink() : base(Layer.Datalink, "UartDatalink")
        {
            // Set the default values for the parameters.
            SetParameter<string>(PORT_NAME, "COM1", true);
            SetParameter<int>(BAUDRATE, 115200, true);
            SetParameter<int>(DATA_BITS, 8, true);
            SetParameter<int>(STOP_BITS, 1, true);

            // Create the transmitting and receiving channels.
            _txChannel = Channel.CreateBounded<Pdu>(5);
            _fdbkChannel = Channel.CreateBounded<Pdu>(5);
            _rxChannel = Channel.CreateBounded<Pdu>(100);
        }

        /// <summary>
        /// The method is used to open a serial port and start transmitting and receiving data.
        /// </summary>
        /// <returns></returns>
        public override async Task<int> StartAsync()
        {
            int ret = 0;

            // Save the start time.
            _startTime = HighResolutionTimer.Milliseconds;

            // Open the seril port here.
            int result = await Task<int>.Run(async () =>
            {
                int result = 0;
                int count = 0;
                if (_port != null)
                {
                    _port.Close();
                    _port = null;
                }
                do
                {
                    count++;
                    try
                    {
                        // Set the seril port with the parameters.
                        _port = new SerialPort()
                        {
                            PortName = GetParameter<string>(PORT_NAME),
                            BaudRate = GetParameter<int>(BAUDRATE),
                            DataBits = GetParameter<int>(DATA_BITS),
                            StopBits = (StopBits)GetParameter<int>(STOP_BITS)
                        };
                        _port.DataReceived += OnDataReceived;
                        _port.Open();
                        await Task.Delay(50);
                    }
                    catch
                    {

                    }
                } while ((!_port?.IsOpen ?? true) && count++ < 5);
                return result;
            });

            // Create the transmitting task.
            _cts = new CancellationTokenSource();

            // 
            if (_txTask == null)
            {
                _txTask = Task.Run(async () =>
                {
                    // Exit the task loop if canncellation token set.
                    while (!_cts.Token.IsCancellationRequested)
                    {

                        try
                        {
                            // Read a new PDU from the channel.
                            Pdu? pdu = await _txChannel.Reader.ReadAsync(_cts.Token).ConfigureAwait(false);

                            // Call the adapter transmit method to send the PDU
                            if (pdu != null)
                            {
                                ret = Transmit(pdu);
                            }
                        }
                        catch (OperationCanceledException ex)
                        {
                            Log.Error(ex, "Failed to read pdu from UART transmitting buffer");
                            break;
                        }
                        catch (Exception ex)
                        {
                            Log.Error(ex, "Failed to read pdu from UART transmitting buffer");
                            break;
                        }
                    }

                    return ret;
                });
            }

            return 0;
        }

        /// <summary>
        /// Stop the transmitting task.
        /// </summary>
        /// <returns></returns>
        public override async Task<int> StopAsync()
        {
            int result = 0;

            _cts?.Cancel();

            // Valid the transmit task.
            if (_txTask != null)
            {
                if (_txTask.Status == TaskStatus.WaitingForActivation || _txTask.Status == TaskStatus.Created)
                {
                    _txTask = null;
                }
                else
                {
                    try
                    {
                        result = await _txTask;
                    }
                    catch (OperationCanceledException)
                    {
                        // 任务被取消
                        result = 0; // 可以返回取消标志或特定的错误码
                    }
                    finally
                    {
                        _txTask = null;
                    }
                }
            }

            result = await base.StopAsync();

            _port?.Close();

            return result;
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
                if (_port != null && _port.IsOpen)
                {
                    // Create a buffer to save the received data.
                    int bytesToRead = _port.BytesToRead < RX_BUF_SIZE ? _port.BytesToRead : RX_BUF_SIZE;
                    byte[] buffer = new byte[bytesToRead];

                    // Read the data
                    _port.Read(buffer, 0, bytesToRead);

                    // Add the data into the receiving buffer
                    lock (_rxBuffer)
                    {
                        if (_rxBufferLength + bytesToRead < RX_BUF_SIZE)
                        {
                            Array.Copy(buffer, 0, _rxBuffer, _rxBufferLength, bytesToRead);
                            _rxBufferLength += buffer.Length;
                        }
                    }

                    // Parse the pdus in thread pool.
                    ThreadPool.QueueUserWorkItem(state =>
                    {
                        try
                        {
                            while (true)
                            {
                                Pdu? pdu = null;

                                lock (_rxBuffer)
                                {
                                    // Try to parse out the pdu from the receiving buffer.
                                    pdu = ParsePdu(_rxBuffer, _rxBufferLength);

                                    // There is not entire PDU in the receiving buffer. Exit.
                                    if (pdu == null) break;
                                }

                                // Dispatch the received pdu to high level protocol.
                                if (!OnPduReceived(pdu))
                                {
                                    _rxChannel.Writer.WriteAsync(pdu);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Log.Error(ex, "Failed to parse the PDU from the UART receive buffer");
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Faile to receive data from the UART");
            }
        }

        /// <summary>
        /// Try to parse the PDU from the given buffer.
        /// </summary>
        /// <param name="buffer"></param>
        /// <param name="length"></param>
        /// <returns></returns>
        private Pdu? ParsePdu(byte[] buffer, int length)
        {
            if (length < 6) return null;

            int offset = 0;

            while (offset + 1 < length)
            {
                // Step 1: Find the frame header 0x55 0xAA
                while (offset + 1 < length)
                {
                    if (buffer[offset] == 0x55 && buffer[offset + 1] == 0xAA)
                        break; // Found header
                    offset++;
                }

                // If no valid header found in remaining buffer
                if (offset + 1 >= length)
                {
                    // Discard all data up to current offset
                    if (offset > 0)
                    {
                        Array.Copy(buffer, offset, buffer, 0, length - offset);
                        _rxBufferLength = length - offset;
                    }
                    return null;
                }

                // Now we have a potential frame starting at 'offset'
                int headerOffset = offset;
                offset += 2; // Skip header

                // Step 2: Check if length field is complete
                if (offset + 2 > length)
                {
                    // Incomplete length field – keep data from header onward
                    if (headerOffset > 0)
                    {
                        Array.Copy(buffer, headerOffset, buffer, 0, length - headerOffset);
                        _rxBufferLength = length - headerOffset;
                    }
                    return null;
                }

                // Step 3: Read payload length (big-endian assumed, but your protocol uses raw bytes)
                int payloadLength = (buffer[offset] << 8) | buffer[offset + 1];
                int pduTotalLength = payloadLength + 6; // 2 (head) + 2 (len) + payload + 2 (checksum)

                // Step 4: Check if full PDU is available
                if (headerOffset + pduTotalLength > length)
                {
                    // Not enough data – keep from header onward
                    if (headerOffset > 0)
                    {
                        Array.Copy(buffer, headerOffset, buffer, 0, length - headerOffset);
                        _rxBufferLength = length - headerOffset;
                    }
                    return null;
                }

                // Step 5: Validate checksum
                byte[] payload = new byte[payloadLength];
                Array.Copy(buffer, headerOffset + 4, payload, 0, payloadLength);

                UInt16 receivedChecksum = (UInt16)((buffer[headerOffset + 4 + payloadLength] << 8) |
                                                  buffer[headerOffset + 5 + payloadLength]);

                UInt16 calculatedChecksum = CalcChecksum(buffer, headerOffset + 2, payloadLength + 2);

                if (receivedChecksum != calculatedChecksum)
                {
                    // Checksum failed – skip this header and continue searching
                    offset = headerOffset + 2; // Move past the invalid 0x55AA
                    continue; // Try to find next header
                }

                // Step 6: Valid PDU found – construct it
                Pdu pdu = new Pdu
                {
                    Data = payload,
                    Timestamp = HighResolutionTimer.Milliseconds - _startTime
                };

                // Step 7: Remove consumed data from buffer
                int remaining = length - (headerOffset + pduTotalLength);
                if (remaining > 0)
                {
                    Array.Copy(buffer, headerOffset + pduTotalLength, buffer, 0, remaining);
                }
                _rxBufferLength = remaining;

                return pdu;
            }

            // No valid PDU found
            if (length > 0)
            {
                // Discard all data (no header found anywhere)
                _rxBufferLength = 0;
            }

            return null;
        }

        ///// <summary>
        ///// Try to parse the PDU from the given buffer.
        ///// </summary>
        ///// <param name="buffer"></param>
        ///// <param name="length"></param>
        ///// <returns></returns>
        //private Pdu? ParsePdu(byte[] buffer, int length)
        //{
        //    if (length < 6) return null;

        //    int offset = 0;

        //    // 持续查找直到找到完整的 55 AA，或者无法找到
        //    while (offset + 1 < length)
        //    {
        //        // 找 0x55
        //        if (buffer[offset] != (byte)(MSG_HEAD >> 8)) // 0x55
        //        {
        //            offset++;
        //            continue;
        //        }

        //        // 找到 0x55，检查下一个字节是否是 0xAA
        //        if (buffer[offset + 1] == (byte)(MSG_HEAD & 0xFF)) // 0xAA
        //        {
        //            // 找到有效帧头
        //            break;
        //        }
        //        else
        //        {
        //            // 遇到孤立的 0x55，丢弃它，继续向后找
        //            offset++;
        //        }
        //    }

        //    // 如果没有找到完整的 55 AA
        //    if (offset + 1 >= length || buffer[offset] != 0x55 || buffer[offset + 1] != 0xAA)
        //    {
        //        // 丢弃 offset 之前的所有数据（因为不可能再组成有效帧）
        //        if (offset > 0)
        //        {
        //            Array.Copy(buffer, offset, buffer, 0, length - offset);
        //            _rxBufferLength = length - offset;
        //        }
        //        return null;
        //    }

        //    // 现在 offset 指向 55 AA 的起始位置
        //    // 继续解析长度字段等...
        //    int headerOffset = offset;
        //    offset += 2;

        //    if (offset + 2 > length)
        //    {
        //        // 长度字段不完整，保留数据等待下次
        //        if (headerOffset > 0)
        //        {
        //            Array.Copy(buffer, headerOffset, buffer, 0, length - headerOffset);
        //            _rxBufferLength = length - headerOffset;
        //        }
        //        return null;
        //    }

        //    int payloadLength = (buffer[offset] << 8) | buffer[offset + 1];
        //    int pduTotalLength = payloadLength + 6; // 2头 + 2长度 + payload + 2校验

        //    if (length - headerOffset < pduTotalLength)
        //    {
        //        // 数据不完整，保留从帧头开始的数据
        //        if (headerOffset > 0)
        //        {
        //            Array.Copy(buffer, headerOffset, buffer, 0, length - headerOffset);
        //            _rxBufferLength = length - headerOffset;
        //        }
        //        return null;
        //    }

        //    // 完整数据包，提取并校验
        //    byte[] payload = new byte[payloadLength];
        //    Array.Copy(buffer, headerOffset + 4, payload, 0, payloadLength);

        //    UInt16 receivedChecksum = (UInt16)((buffer[headerOffset + 4 + payloadLength] << 8) |
        //                                      buffer[headerOffset + 5 + payloadLength]);

        //    UInt16 calculatedChecksum = CalcChecksum(buffer, headerOffset + 2, payloadLength + 2);

        //    if (receivedChecksum != calculatedChecksum)
        //    {
        //        // 校验失败，丢弃这个错误帧（从55AA开始），继续找下一个
        //        offset = headerOffset + 2;
        //        Array.Copy(buffer, offset, buffer, 0, length - offset);
        //        _rxBufferLength = length - offset;
        //        return ParsePdu(buffer, _rxBufferLength); // 递归查找下一个
        //    }

        //    // 校验成功，构造PDU
        //    Pdu pdu = new Pdu
        //    {
        //        Data = payload,
        //        Timestamp = HighResolutionTimer.Milliseconds - _startTime
        //    };

        //    // 移除已解析的数据
        //    int remaining = length - (headerOffset + pduTotalLength);
        //    if (remaining > 0)
        //    {
        //        Array.Copy(buffer, headerOffset + pduTotalLength, buffer, 0, remaining);
        //        Array.Copy(_rxBuffer, length, _rxBuffer, 0, _rxBufferLength - length);
        //    }


        //    _rxBufferLength = remaining;

        //    return pdu;
        //}

        /// <summary>
        /// The method is used to transmit the data into the real seril port.
        /// </summary>
        /// <param name="pdu"></param>
        /// <returns></returns>
        protected override int Transmit(Pdu pdu)
        {
            int result = 0;

            // Valid the payload.
            if (pdu.Data != null)
            {
                // 2 bytes head, 2 bytes length and 2 bytes crc.
                byte[] buffer = new byte[pdu.Data.Length + 6];

                // Create a writer to serialize
                using (BinaryWriter writer = new BinaryWriter(new MemoryStream(buffer)))
                {
                    // Write the message head
                    writer.Write(Swap16(MSG_HEAD));

                    /* Save the current offset. */
                    int offset = (int)writer.BaseStream.Position;

                    // Write the message payload length.
                    writer.Write(Swap16((UInt16)pdu.Data.Length));

                    // Write the message payload.
                    writer.Write(pdu.Data);
                    writer.Flush();

                    // The checksum start from the field length.
                    UInt16 checksum = CalcChecksum(buffer, offset, (int)(writer.BaseStream.Position - offset));
                    writer.Write(Swap16(checksum));
                    writer.Flush();

                    // Write to the serial port.
                    _port?.Write(buffer, 0, (int)writer.BaseStream.Position);

                    // Save the pdu to rx channel.
                    _fdbkChannel.Writer.WriteAsync(pdu);
                }
            }

            return result;
        }

        /// <summary>
        /// Make the seril port available.
        /// </summary>
        /// <returns></returns>
        public override bool Available()
        {
            return true;
        }

        /// <summary>
        /// The method is used to transmit the CAN datalink PDU with async mode
        /// </summary>
        /// <param name="pdu">The CAN datalink PDU</param>
        /// <returns></returns>
        public override async Task<int> TransmitAsync(Pdu pdu, CancellationToken token = default)
        {
            int result = 0;

            // Transmit the given pdu
            try
            {
                // Buffered the PDU.
                await _txChannel.Writer.WriteAsync(pdu, token);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to write the PDU to tx buffer");
            }

            // Wait and receive the transmitted PDU
            try
            {
                Pdu rxPdu = await _fdbkChannel.Reader.ReadAsync(token);
                result = 0;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to read PDUs from the feedback channel");
            }

            return result;
        }

        /// <summary>
        /// The method try to receive a new PDU from UART.
        /// </summary>
        /// <param name="token"></param>
        /// <returns></returns>
        public override async Task<Pdu?> ReceivedAsync(CancellationToken token = default)
        {
            Pdu? pdu = await _rxChannel.Reader.ReadAsync(token);

            return pdu;
        }

    }


}
