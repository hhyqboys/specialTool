// <copyright file="CanTransport.cs" company="Sumarte Technology">
// Copyright (c) 2024 All Rights Reserved
// </copyright>
// <author>sophia@sumarte.com</author>
// <date>2024/07/10</date>
// <summary>The CanTransport definition</summary>
using Serilog;
using Sumarte.Protocols.Diag;
using System.IO;
using System.Threading.Channels;
using System.Windows;

namespace Sumarte.Protocols
{
    /// <summary>
    /// The class define the CAN transport layer.
    /// </summary>
    public class CanTransport : Protocol
    {
        /// <summary>
        /// The parameter name for function request identifier.
        /// </summary>
        public const string FUNC_REQ_ID = "CP_CanFuncReqId";

        /// <summary>
        /// The parameter name for physical request identifier.
        /// </summary>
        public const string PHY_REQ_ID = "CP_CanPhysReqId";

        /// <summary>
        /// 
        /// </summary>
        public const string RSP_USDT_ID = "CP_CanRespUSDTId";

        /// <summary>
        /// 
        /// </summary>
        public const string RSP_UUDT_ID = "CP_CanRespUUDTId";

        /// <summary>
        /// 
        /// </summary>
        public const string STMIN = "CP_StMin";

        /// <summary>
        /// 
        /// </summary>
        public const string FIlTER_BYTE = "CP_FillerByte";

        /// <summary>
        /// Can filler byte handling.enable the can dlc is always be 8.
        /// </summary>
        public const string FILTER_BYTE_HANDLING = "CP_CanFillerByteHandling";

        /// <summary>
        /// 
        /// </summary>
        public const string FUNC_REQ_EXT_ADDR = "CP_CanFuncReqExtAddr";

        /// <summary>
        /// 
        /// </summary>
        public const string FUNC_REQ_FORMAT = "CP_CanFuncReqFormat";

        /// <summary>
        /// 
        /// </summary>
        public const string PHYS_REQ_EXT_ADDR = "CP_CanPhysReqExtAddr";

        /// <summary>
        /// 
        /// </summary>
        public const string PHYS_REQ_FORMAT = "CP_CanPhysReqFormat";

        /// <summary>
        /// 
        /// </summary>
        public const string RSP_USDT_EXT_ADDR = "CP_CanRespUSDTExtAddr";

        /// <summary>
        /// 
        /// </summary>
        public const string RSP_USDT_FORMAT = "CP_CanRespUSDTFormat";

        /// <summary>
        /// 
        /// </summary>
        public const string RSP_UUDT_EXT_ADDR = "CP_CanRespUUDTExtAddr";

        /// <summary>
        /// 
        /// </summary>
        public const string RSP_UUDT_FORMAT = "CP_CanRespUUDTFormat";

        /// <summary>
        /// Addressing mode to be used for  the com primitive.
        /// 1 is phys addressing for the request.
        /// 2 is funcitonal
        /// </summary>
        public const string REQ_ADDR_MODE = "CP_RequestAddrMode";

        /// <summary>
        /// 0 no remote frame transmit.
        /// 1 transmit a remote frame using the dlc in the pud data.
        /// </summary>
        public const string SEND_REMOTE_FRAME = "CP_SendRemoteFrame";

        /// <summary>
        /// Time until transmission of the next consecutive frame.
        /// </summary>
        public const string CP_CS = "CP_Cs";

        /// <summary>
        /// Timeout for reception of the next consecutive Frame.
        /// </summary>
        public const string CP_CR = "CP_Cr";

        /// <summary>
        /// Time for transmission of the CAN frame(any N_PDU) on the sender side.
        /// </summary>
        public const string CP_AS = "CP_As";

        /// <summary>
        /// Timeout until reception of the next FlowControl.
        /// </summary>
        public const string CP_BS = "CP_Bs";

        /// <summary>
        /// Timeout in receiving an expected frame after a successful transmit complete.
        /// </summary>
        public const string CP_P2MAX = "CP_P2Max";

        /// <summary>
        /// Time until transmission of the next FlowControl.
        /// </summary>
        public const string CP_BR = "CP_Br";



        /// <summary>
        /// The received CAN datalink PDU buffered here.
        /// </summary>
        private Channel<CanDatalinkPdu> _rxChannel = Channel.CreateBounded<CanDatalinkPdu>(200);

        /// <summary>
        /// Dedicated channel for Flow Control frames (PCI=0x30–0x3F).
        /// </summary>
        private Channel<CanDatalinkPdu> _flowControlChannel = Channel.CreateBounded<CanDatalinkPdu>(200);

        /// <summary>
        /// The method is used to create a new CAN based transport layer.
        /// </summary>
        internal CanTransport() : base(Layer.Transport, "ISO15765")
        {
            // Set the default setting.
            SetParameter<uint>(FUNC_REQ_ID, 0x7e5, true); //0x18DB33F1
            SetParameter<uint>(PHY_REQ_ID, 0x7E0, true); //0x18DA10F1
            SetParameter<uint>(RSP_USDT_ID, 0x0, true); //0x18DAF110
            SetParameter<uint>(RSP_UUDT_ID, 0xFFFFFFFF, true);
            SetParameter<byte>(STMIN, 0, true);
            SetParameter<byte>(FIlTER_BYTE, 0x00, true);
            SetParameter<byte>(FILTER_BYTE_HANDLING, 0, true); //Disable padding.
            SetParameter<byte>(FUNC_REQ_EXT_ADDR, 0, true);
            SetParameter<byte>(FUNC_REQ_FORMAT, 0x05, true);
            SetParameter<byte>(PHYS_REQ_EXT_ADDR, 0, true);
            SetParameter<byte>(PHYS_REQ_FORMAT, 0x05, true);
            SetParameter<byte>(RSP_USDT_EXT_ADDR, 0, true);
            SetParameter<byte>(RSP_USDT_FORMAT, 0x05, true);
            SetParameter<byte>(RSP_UUDT_EXT_ADDR, 0, true);
            SetParameter<byte>(RSP_UUDT_FORMAT, 0x0, true);
            SetParameter<byte>(REQ_ADDR_MODE, 2, true);
            SetParameter<byte>(SEND_REMOTE_FRAME, 0, true);
            SetParameter<int>(CP_CS, 1000, true);
            SetParameter<int>(CP_CR, 2000, true);
            SetParameter<int>(CP_AS, 1000, true);
            SetParameter<int>(CP_BS, 1000, true);
            SetParameter<int>(CP_P2MAX, 150, true);
            SetParameter<int>(CP_BR, 1000, true);
            SetParameter<int>(CP_BR, 1000, true);


        }

        /// <summary>
        /// The method is used to transmit a new PDU
        /// </summary>
        /// <param name="pdu"></param>
        /// <returns>-1 is bad format; -4 is timeout.</returns>
        public override async Task<int> TransmitAsync(Pdu pdu, CancellationToken token = default)
        {
            int result = 0;
            int timeout = 0;


            while (_rxChannel.Reader.TryRead(out _)) { }
            while (_flowControlChannel.Reader.TryRead(out _)) { }

            // Valid the low level protocol.
            if (LowLevelProtocol != null)
            {
                // Valid the input parameter.
                if (pdu != null)
                {
                    // Valid the pdu data field.
                    if (pdu.Data != null)
                    {
                        // Valid the pdu data field length.
                        if (pdu.Data.Length > 0)
                        {
                            // Create a new stream for saving the transmit pdu.
                            using (Stream stream = new MemoryStream(pdu.Data))
                            {
                                byte sequence = 0;
                                // Prepare the first frame or single frame.
                                Pdu? canDatalinkPdu = BuildFrame(stream, sequence);

                                sequence++;

                                // Valid the frame.
                                if (canDatalinkPdu != null)
                                {
                                    SetParameter<uint>(RSP_USDT_ID, 0x7ed, true);
                                    timeout = GetParameter<int>(CP_P2MAX);

                                    // Create a new cancellation token source for checking timeout.
                                    using (CancellationTokenSource cts = new CancellationTokenSource(timeout))
                                    {
                                        //Log.Information("Can transport transmit async. ");
                                        // Start transmit the first or single frame.
                                        result = await LowLevelProtocol.TransmitAsync(canDatalinkPdu, cts.Token);
                                    }
                                    // Check the transmit is ok or timeout.
                                    if (result == 0)
                                    {
                                        //Log.Information("Can transport check has more frame. ");

                                        // Has more frame?
                                        if ((stream.Length - stream.Position) > 0)
                                        {
                                            do
                                            {
                                                timeout = GetParameter<int>(CP_BS);

                                                // Create a new cancellation token source for checking timeout
                                                using (CancellationTokenSource cts = new CancellationTokenSource(timeout))
                                                {
                                                    Uds.Datacts?.Cancel();
                                                    // Try to received the flow control.
                                                    Uds.isPause = true;

                                                    canDatalinkPdu = await ReadFlowControlPduAsync(cts.Token);

                                                    Uds.isPause = false;

                                                }

                                                if (canDatalinkPdu != null)
                                                {
                                                    int blockSize, stmin;
                                                    int ret = ParseFlowControlFrame((CanDatalinkPdu)canDatalinkPdu, out blockSize, out stmin);
                                                    if (ret == -1)
                                                    {
                                                        result = -1;
                                                        Log.Error("Can transport: parse frame failed.");
                                                        break;
                                                    }
                                                    // The flow control frame state is wait.
                                                    else if (ret == -2)
                                                    {
                                                        result = 0;
                                                        Log.Information("Can fdtransport: Wait for the next stream control frame.");
                                                    }
                                                    else
                                                    {
                                                        // TODO: Save the block here.
                                                        if (blockSize == 0)
                                                        {
                                                            do
                                                            {
                                                                // Build the consecutive frame
                                                                canDatalinkPdu = BuildFrame(stream, sequence);
                                                                sequence++;

                                                                if (canDatalinkPdu != null)
                                                                {
                                                                    timeout = GetParameter<int>(CP_CS);

                                                                    // Create a new cancellation token source for checking timeout
                                                                    using (CancellationTokenSource cts = new CancellationTokenSource(timeout))
                                                                    {
                                                                        // Try to transmit the consecutive frame.
                                                                        result = await LowLevelProtocol.TransmitAsync(canDatalinkPdu, cts.Token);
                                                                    }

                                                                    // Wait the transmit finishing or timeout
                                                                    if (result != 0)
                                                                    {
                                                                        result = -4;
                                                                        Log.Error("Can transport received pdu timeout. ");
                                                                        break;
                                                                    }
                                                                    else
                                                                    {
                                                                        if (stmin > 0)
                                                                        {
                                                                            await Task.Delay(stmin);
                                                                        }
                                                                    }
                                                                }
                                                                else
                                                                {
                                                                    result = -1;//bad format.
                                                                    Log.Information("Can transport pdu is null. ");
                                                                    break;
                                                                }
                                                            } while ((stream.Length - stream.Position) > 0);
                                                        }
                                                        else
                                                        {
                                                            int currentAttempt = 0; // Current number of transmissions

                                                            do
                                                            {
                                                                // Build the consecutive frame
                                                                canDatalinkPdu = BuildFrame(stream, sequence);
                                                                sequence++;

                                                                if (canDatalinkPdu != null)
                                                                {
                                                                    timeout = GetParameter<int>(CP_CS);

                                                                    // Create a new cancellation token source for checking timeout
                                                                    using (CancellationTokenSource cts = new CancellationTokenSource(timeout))
                                                                    {
                                                                        // string formated = BitConverter.ToString(canDatalinkPdu.Data);
                                                                        // Log.Information($"Can TransmitAsync Tx: {formated}");// Try to transmit the consecutive frame.
                                                                        result = await LowLevelProtocol.TransmitAsync(canDatalinkPdu, cts.Token);
                                                                    }

                                                                    // Wait the transmit finishing or timeout
                                                                    if (result != 0)
                                                                    {
                                                                        result = -4;
                                                                        Log.Error("Can transport received pdu timeout. ");
                                                                        break;
                                                                    }
                                                                    else
                                                                    {
                                                                        if (stmin > 0)
                                                                        {
                                                                            await Task.Delay(stmin);
                                                                        }
                                                                        currentAttempt++;
                                                                    }
                                                                }
                                                                else
                                                                {
                                                                    result = -1;//bad format.
                                                                    Log.Information("Can transport pdu is null. ");
                                                                    break;
                                                                }
                                                            } while ((stream.Length - stream.Position) > 0 && currentAttempt < blockSize);
                                                        }
                                                    }
                                                }
                                                else
                                                {
                                                    result = -4; // timeout.
                                                    Log.Error("Can transport received pdu timeout. ");
                                                    break;
                                                }
                                            } while ((stream.Length - stream.Position) > 0 && result == 0); // TODO: block is over
                                        }
                                    }
                                    else
                                    {
                                        result = -4;//timeout
                                        Log.Warning("Can transport pdu timeout. ");
                                    }
                                }
                                else
                                {
                                    result = -1;//bad format.
                                    Log.Information("Can transport pdu is null. ");
                                }
                            } // using
                        } // Valid the pdu data field length.
                    } // Valid the pdu data field.
                } // Valid the input parameter.
            } // Valid the low level protocol.

            return result;
        }

        /// <summary>
        /// The method is used to read a new CAN datalink pdu from the buffered queue.
        /// </summary>
        /// <returns>A new CAN datalink PDU</returns>
        protected async Task<CanDatalinkPdu?> ReadLowLevelPduAsync(CancellationToken token)
        {
            CanDatalinkPdu? pdu = null;
            try
            {
                pdu = await _rxChannel.Reader.ReadAsync(token);
            }
            catch (Exception)
            {
                //Log.Error(ex.Message);
                //Log.Error(ex.StackTrace ?? "Exception stack is null");
            }

            return pdu;
        }

        /// <summary>
        /// The method is used to read a Flow Control (FC) frame from the dedicated FC channel.
        /// </summary>
        /// <returns>A CAN datalink PDU containing a Flow Control frame, or null if canceled.</returns>
        protected async Task<CanDatalinkPdu?> ReadFlowControlPduAsync(CancellationToken token)
        {
            CanDatalinkPdu? pdu = null;
            try
            {
                pdu = await _flowControlChannel.Reader.ReadAsync(token);
            }
            catch (Exception)
            {
                // Optionally log error; cancellation is handled via token
            }

            return pdu;
        }

        /// <summary>
        /// The method is used read a new transport pdu which also assembled by the method
        /// </summary>
        /// <returns></returns>
        public override async Task<Pdu?> ReceivedAsync(CancellationToken token = default)
        {
            int result = 0;
            Pdu pdu = new Pdu();
            int timeOut = 0;
            byte rxSequence = 0;

            // Create a new stream to receive the response.
            using (Stream stream = new MemoryStream())
            {
                //Log.Information("Can transport: received async, rsp_id: " + GetParameter<UInt32>(RSP_USDT_ID).ToString("x"));

                // Start receiving the first or single frame.

                CanDatalinkPdu? canDatalinkPdu = await ReadLowLevelPduAsync(token);

                // Wait the receiving finished or timeout
                if (canDatalinkPdu != null)
                {
                    pdu.Timestamp = canDatalinkPdu.Timestamp;

                    //Log.Information("Can transport: prepare parse frame. ");
                    int blockSize, stmin;
                    // Parse the first or single frame here.
                    if (ParseFrame(canDatalinkPdu, stream, rxSequence++, out blockSize, out stmin) == 0)
                    {
                        // The received frame is a first frame.
                        if (stream.Position < stream.Length)
                        {
                            //Log.Information("Can transport: prepare fc frame. ");
                            // Transmit a flow control frame.
                            Pdu? fc = BuildFlowControlFrame(8);

                            // Valid the low level protocol.
                            if ((LowLevelProtocol != null) && (fc != null))
                            {
                                timeOut = GetParameter<int>(CP_BR);

                                // Create a new cancellation token source.
                                using (CancellationTokenSource cts = new CancellationTokenSource(timeOut))
                                {
                                    //Log.Information("Can transport：transmit fc frame. ");

                                    // Try to transmit the consecutive frame.
                                    result = await LowLevelProtocol.TransmitAsync(fc, cts.Token);
                                }

                                // Wait the transmit finishing or timeout
                                if (result != 0)
                                {
                                    Log.Error("Can transport: transmited fc failed.");
                                }
                                else
                                {
                                    Uds.Datacts?.Cancel();
                                    Uds.isPause = true;
                                    do
                                    {
                                        // Get the timeout of receviced consecutive frame.
                                        timeOut = GetParameter<int>(CP_CR);

                                        // Create a new cancellation token source.
                                        using (CancellationTokenSource cts = new CancellationTokenSource(timeOut))
                                        {
                                            //Log.Information("Can transport: try to read cf.");
                                            // Start receiving the consecutive frame.
                                            canDatalinkPdu = await ReadLowLevelPduAsync(cts.Token);
                                        }
                                        // Wait the receiving finished or timeout, iso22900-2 p188.
                                        if (canDatalinkPdu != null)
                                        {
                                            // Parse the consecutive frame here.
                                            if (ParseFrame(canDatalinkPdu, stream, rxSequence++, out blockSize, out stmin) != 0)
                                            {
                                                result = -1;
                                                Log.Error("Can transport: parse cf failed.");
                                                break;
                                            }
                                        }
                                        else
                                        {
                                            result = -1;
                                            Log.Error("Can transport: recevied cf failed.");
                                            break;
                                        }
                                    } while (stream.Position < stream.Length);
                                    Uds.isPause = false;
                                }
                            }
                            else
                            {
                                result = -1;
                                Log.Error("Can transport: failed to send flow control frames..");
                            }
                        }
                    }
                    else
                    {
                        result = -1;
                        Log.Error("Can transport: parse first or first frame failed.");
                    }
                }
                else
                {
                    result = -1;
                    // Log.Error("Can transport: read response failed.");
                }

                // If the pdu assembled successfully
                if ((result == 0) && (stream.Length != 0))
                {
                    pdu.Data = new byte[stream.Length];

                    stream.Seek(0, SeekOrigin.Begin);

                    stream.Read(pdu.Data, 0, (int)stream.Length);

                    if (!OnPduReceived(pdu))
                    {
                        return pdu;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Build a new CAN frame with the data saved in the stream.
        /// </summary>
        /// <param name="stream">The data will be transmitted</param>
        /// <param name="sequence">The sequence number</param>
        /// <returns>The CAN datalink Pdu</returns>
        protected virtual Pdu? BuildFrame(Stream stream, byte sequence)
        {
            byte format = 0;
            byte address = 0;

            CanDatalinkPdu pdu = new CanDatalinkPdu();

            // The request is a functional addressing?
            if (2 == GetParameter<byte>(REQ_ADDR_MODE))
            {
                // Get the functional request id format and address.
                pdu.Id = GetParameter<UInt32>(FUNC_REQ_ID);
                format = GetParameter<byte>(FUNC_REQ_FORMAT);
                address = GetParameter<byte>(FUNC_REQ_EXT_ADDR);
            }
            else
            {
                // Get the physical request id format and address.
                pdu.Id = GetParameter<UInt32>(PHY_REQ_ID);
                format = GetParameter<byte>(PHYS_REQ_FORMAT);
                address = GetParameter<byte>(PHYS_REQ_EXT_ADDR);
            }

            // Set standard or extended flags
            pdu.Flags = (byte)(format & 0x02);
            pdu.DLC = 8;

            // Verify the length here. */
            if (stream.Length > 0 && pdu.Data != null)
            {
                // Clear the data field
                pdu.Clear();

                // Init the offset.
                byte offset = 0;

                // Set extended address if available.
                if ((format & 0x08) == 1)
                {
                    pdu.Data[offset++] = address;
                }

                // 
                if ((format & 0x04) != 0)
                {
                    // Single frame.
                    if (stream.Length <= (8 - offset - 1))
                    {
                        // Pack the length.
                        pdu.Data[offset++] = (byte)(stream.Length & 0x0F);

                        // Pack the data.
                        stream.Seek(0, SeekOrigin.Begin);
                        stream.Read(pdu.Data, offset, (int)stream.Length);
                    }
                    // Multiple Frame.
                    else
                    {
                        //// the request is function.
                        //if (pdu.Id == GetParameter<UInt32>(FUNC_REQ_ID))
                        //{
                        //    return null;
                        //}

                        // Check the transmit sequence number.
                        if (sequence == 0)
                        {
                            // Pack the first frame.
                            pdu.Data[offset++] = (byte)(0x10 + (byte)(stream.Length >> 8));
                            pdu.Data[offset++] = (byte)(stream.Length & 0xff);

                            // Pack the data.
                            stream.Seek(0, SeekOrigin.Begin);
                            stream.Read(pdu.Data, offset, (int)(8 - offset));
                        }
                        // Consecutive frames.
                        else
                        {
                            // Pack the consecutive frame.
                            pdu.Data[offset++] = (byte)(0x20 + (sequence & 0x0f));

                            // Check the remaining length.
                            if ((stream.Length - stream.Position) > (8 - offset))
                            {
                                // Pack the data.
                                stream.Read(pdu.Data, offset, (int)(8 - offset));
                            }
                            else
                            {
                                // Pack the data.
                                stream.Read(pdu.Data, offset, (int)(stream.Length - stream.Position));
                            }
                        }
                    }
                }
                else
                {
                    //Bad format.
                    return null;
                }
            }

            return pdu;
        }

        /// <summary>
        /// The method is used to clear the input buffer.
        /// </summary>
        /// <param name="token"></param>
        /// <returns></returns>
        protected override async Task<int> ClearHelper(CancellationToken token = default)
        {
            // Disable PDU receive here.
            //SetParameter<UInt32>(RSP_USDT_ID, 0, false);

            // Clear all buffered message.
            for (int i = 0; i < _rxChannel.Reader.Count; i++)
            {
                await _rxChannel.Reader.ReadAsync(token);
            }

            return 0;
        }

        /// <summary>
        /// Transmit the flow control frame.
        /// </summary>
        /// <param name="DLC"></param>
        /// <returns></returns>
        protected virtual Pdu? BuildFlowControlFrame(byte DLC)
        {
            int ret = 0;
            byte format = 0;
            byte offset = 0;
            byte address = 0;
            CanDatalinkPdu fc = new CanDatalinkPdu();

            // Get the physical request id format and address.
            fc.Id = GetParameter<UInt32>(PHY_REQ_ID);
            format = GetParameter<byte>(PHYS_REQ_FORMAT);
            address = GetParameter<byte>(PHYS_REQ_EXT_ADDR);

            // Set standard or extended flags
            fc.Flags = (byte)(format & 0x02);
            fc.DLC = 8;

            if ((ret == 0) && (fc.Data != null))
            {
                // Clear the data field
                fc.Clear();

                // Set extended address if available.
                if ((format & 0x08) == 1)
                {
                    fc.Data[offset++] = address;
                }
                fc.Data[offset++] = 0x30;
                fc.Data[offset++] = 0x00;
                fc.Data[offset++] = 0x00;
            }
            return fc;
        }


        /// <summary>
        /// The method is used to parse the received CAN datalink layer PDU and save them into the given stream.
        /// </summary>
        /// <param name="pdu">CAN datalink PDU</param>
        /// <param name="blockSize">Block Size</param>
        /// <param name="stmin">Minimum interval time</param>
        /// <returns>0 if successful</returns>
        protected virtual int ParseFlowControlFrame(CanDatalinkPdu pdu, out int blockSize, out int stmin)
        {
            int ret = 0;
            uint id = 0;
            byte format = 0;
            byte offset = 0;
            blockSize = 0;
            stmin = 0;
            //Check the pdu status.
            if (pdu != null && pdu.Data != null)
            {
                if ((GetParameter<byte>(RSP_USDT_FORMAT) & 0x04) != 0)
                {
                    id = GetParameter<uint>(RSP_USDT_ID); //0x7E8
                    format = GetParameter<byte>(RSP_USDT_FORMAT);
                }
                else
                {
                    id = GetParameter<uint>(RSP_UUDT_ID); //0xFFFFFFFF
                    format = GetParameter<byte>(RSP_UUDT_FORMAT);
                }
                if ((format & 0x02) != pdu.Flags)
                {
                    if (0xFFFFFFFF == id)
                    {
                        //do nothing
                    }
                    else
                    {
                        if (id != pdu.Id)
                        {
                            ret = -1; //id is wrong.
                        }
                    }
                }

                if (ret == 0)
                {
                    if ((format & 0x08) != 0)
                    {
                        offset++;
                    }

                    //Check the format.
                    switch ((pdu.Data[offset] & 0xF0) >> 4)
                    {
                        case 3:
                            //Check the DLC length
                            if (pdu.DLC >= 3)
                            {
                                //The flow control frame state is overflow
                                if ((pdu.Data[0] & 0x0F) == 0x02)
                                {
                                    ret = -1;
                                    Log.Error("Can transport: The message length exceeds the network layer cache size of the receiving end.");
                                }
                                // The flow control frame state is wait.
                                else if ((pdu.Data[0] & 0x0F) == 1)
                                {
                                    ret = -2;
                                }
                                else if ((pdu.Data[0] & 0x0F) == 0)
                                {
                                    //Set the block size from the flow control frame
                                    blockSize = pdu.Data[1];

                                    if (pdu.Data[2] >= 0 && pdu.Data[2] <= 0x7F)
                                    {
                                        stmin = pdu.Data[2];
                                    }
                                }
                                else
                                {
                                    ret = -1;
                                }
                            }
                            else
                            {
                                ret = -1;
                            }
                            break;
                        default:
                            ret = -1;
                            break;
                    }
                }
            }
            else
            {
                // Bad format.
                ret = -1;
            }

            return ret;
        }


        /// <summary>
        /// The method is used to parse the received CAN datalink layer PDU and save them into the given stream.
        /// </summary>
        /// <param name="pdu">CAN datalink PDU</param>
        /// <param name="stream">Transport layer message raw data</param>
        /// <param name="sequence">The received sequence number</param>
        /// <param name="blockSize">Block Size</param>
        /// <param name="stmin">Minimum interval time</param>
        /// <returns>0 if successful</returns>
        protected virtual int ParseFrame(CanDatalinkPdu pdu, Stream stream, byte sequence, out int blockSize, out int stmin)
        {
            int ret = 0;
            uint id = 0;
            byte format = 0;
            byte offset = 0;
            UInt16 length = 0;
            UInt16 remainNum = 0;
            blockSize = 0;
            stmin = 0;
            //Check the pdu status.
            if (pdu != null && pdu.Data != null)
            {
                if ((GetParameter<byte>(RSP_USDT_FORMAT) & 0x04) != 0)
                {
                    id = GetParameter<uint>(RSP_USDT_ID); //0x7E8
                    format = GetParameter<byte>(RSP_USDT_FORMAT);
                }
                else
                {
                    id = GetParameter<uint>(RSP_UUDT_ID); //0xFFFFFFFF
                    format = GetParameter<byte>(RSP_UUDT_FORMAT);
                }
                if ((format & 0x02) != pdu.Flags)
                {
                    if (0xFFFFFFFF == id)
                    {
                        //do nothing
                    }
                    else
                    {
                        if (id != pdu.Id)
                        {
                            ret = -1; //id is wrong.
                        }
                    }
                }

                if (ret == 0)
                {
                    if ((format & 0x08) != 0)
                    {
                        offset++;
                    }

                    //Check the format.
                    switch ((pdu.Data[offset] & 0xF0) >> 4)
                    {
                        // Check the single frame format.
                        case 0:
                            // Get the length.
                            length = (UInt16)(pdu.Data[offset++] & 0x0F);
                            if (pdu.DLC - 1 >= length || (pdu.DLC == 8 && length >= 7))
                            {
                                // Check the received length.
                                if (length <= (8 - offset))
                                {
                                    // Save the data into the given stream.
                                    stream.Write(pdu.Data, 1, length);

                                    //Set the stream length.
                                    stream.SetLength(length);
                                }
                                else
                                {
                                    // Bad format.
                                    ret = -1;
                                }
                            }
                            else
                            {
                                ret = -1;

                            }
                            break;

                        // The first frame.
                        case 1:
                            // Get the length.
                            length = (UInt16)((UInt16)((pdu.Data[offset] & 0x0F) << 8) + pdu.Data[offset + 1]);
                            if (pdu.DLC - 2 > 0 && pdu.DLC == 8 && length >= 8)
                            {
                                if (length > 256)
                                {
                                    ret = -1;
                                    break;
                                }
                                //Save the data into the given stream.
                                stream.Write(pdu.Data, 2, pdu.DLC - 2);

                                //Set the stream length.
                                stream.SetLength(length);
                            }
                            else
                            {
                                // Bad format.
                                ret = -1;
                            }
                            break;

                        // The consecutive frame.
                        case 2:
                            sequence = (byte)(sequence & (byte)0x0F);
                            //Check the received sequence number.
                            if ((pdu.Data[offset++] & 0x0F) == sequence)
                            {
                                remainNum = (UInt16)(stream.Length - stream.Position);
                                if (remainNum > 7)
                                {
                                    if (pdu.DLC > 7)
                                    {
                                        //Save the data into the given stream.
                                        stream.Write(pdu.Data, 1, 7);
                                    }
                                }
                                else
                                {
                                    if (remainNum > pdu.DLC)
                                    {
                                        //Save the data into the given stream.
                                        stream.Write(pdu.Data, 1, pdu.DLC);
                                    }
                                    else
                                    {
                                        //Save the data into the given stream.
                                        stream.Write(pdu.Data, 1, remainNum);
                                    }
                                }
                            }
                            else
                            {
                                // Bad format.
                                ret = -1;
                            }
                            break;
                        case 3:
                            //Check the DLC length
                            if (pdu.DLC >= 3)
                            {
                                //The flow control frame state is overflow
                                if ((pdu.Data[0] & 0x0F) == 0x02)
                                {
                                    ret = -1;
                                    Log.Error("Can transport: The message length exceeds the network layer cache size of the receiving end.");
                                }
                                // The flow control frame state is wait.
                                else if ((pdu.Data[0] & 0x0F) == 1)
                                {
                                    ret = -2;
                                }
                                else if ((pdu.Data[0] & 0x0F) == 0)
                                {
                                    //Set the block size from the flow control frame
                                    blockSize = pdu.Data[1];

                                    if (pdu.Data[2] >= 0 && pdu.Data[2] <= 0x7F)
                                    {
                                        stmin = pdu.Data[2];
                                    }

                                    if (blockSize == 0)
                                    {
                                        ret = 0;
                                    }
                                    else
                                    {
                                        ret = 1;
                                    }
                                }
                                else
                                {
                                    ret = -1;
                                }
                            }
                            else
                            {
                                ret = -1;
                            }
                            break;
                        default:
                            ret = -1;
                            break;
                    }
                }
            }
            else
            {
                // Bad format.
                ret = -1;
            }

            return ret;
        }


        /// <summary>
        /// The method is used to accept the datalink layer pdu and buffer them to receive channel.
        /// </summary>
        /// <param name="pdu"></param>
        /// <exception cref="NotImplementedException"></exception>
        protected override bool OnLowLevelPduReceived(Pdu pdu)
        {
            CanDatalinkPdu? rxPdu;
            // TODO: filter the PDU here.
            if (pdu != null && pdu is CanDatalinkPdu)
            {
                rxPdu = pdu as CanDatalinkPdu;

                //if (rxPdu != null && GetParameter<uint>(RSP_USDT_ID) != (UInt32)0)
                if (rxPdu != null && rxPdu.Data != null)
                {
                    // Filter the response message.
                    //if (rxPdu.Id == GetParameter<UInt32>(RSP_USDT_ID))
                    {

                        try
                        {
                            // Route Flow Control frames (0x30–0x3F) to the dedicated FC channel
                            if ((rxPdu.Data[0] & 0xF0) == 0x30)
                            {
                                _ = _flowControlChannel.Writer.WriteAsync(rxPdu);
                            }
                            else
                            {
                                // All other frames (SF, FF, CF, etc.) go to the general response channel
                                _ = _rxChannel.Writer.WriteAsync(rxPdu);
                            }

                        }
                        catch
                        {

                        }
                    }
                    //else
                    //{
                    //    // Log.Information("Can transport: check id failed. {0:x} {1:x} {2:x}", rxPdu.Id, rxPdu.Data, (UInt32)Parameters[RSP_USDT_ID]);
                    //}
                }
            }

            return true;
        }
    }
}
