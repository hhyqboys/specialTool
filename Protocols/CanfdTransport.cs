// <copyright file=CanFDTransport company="Sumarte Technology">
// Copyright (c) 2024 All Rights Reserved
// </copyright>
// <author>jack.liu@sumarte.com</author>
// <date>2024/9/3 16:47:03</date>
// <summary></summary>

using Serilog;
using System.IO;


namespace Sumarte.Protocols
{
    /// <summary>
    /// 
    /// </summary>
    public class CanfdTransport : CanTransport
    {
        /// <summary>
        /// 
        /// </summary>
        internal CanfdTransport() : base()
        {
        }



        /// <summary>
        /// Build a new CAN FD frame with the data saved in the stream.
        /// </summary>
        /// <param name="stream">The data will be transmitted</param>
        /// <param name="sequence">The sequence number</param>
        /// <returns>The CAN FD datalink Pdu</returns>
        protected override Pdu? BuildFrame(Stream stream, byte sequence)
        {
            byte format = 0;
            byte address = 0;
            CanfdDatalinkPdu pdu = new CanfdDatalinkPdu();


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
                if ((format & 0x04) != 0)
                {
                    if (stream.Length <= (8 - offset - 1))
                    {
                        pdu.Data[offset++] = (byte)(stream.Length & 0x0F);
                        pdu.DLC = 8;
                        // Pack the data.
                        stream.Seek(0, SeekOrigin.Begin);
                        stream.Read(pdu.Data, offset, (int)(8 - offset));
                    }
                    // Single frame.
                    else if (stream.Length <= (64 - offset - 1))
                    {
                        // Pack the length.
                        pdu.Data[offset++] = 0x00;
                        pdu.Data[offset++] = (byte)(stream.Length & 0xFF);

                        // Pack the data.
                        stream.Seek(0, SeekOrigin.Begin);
                        stream.Read(pdu.Data, offset, (int)(64 - offset));
                    }
                    else
                    {
                        // Check the transmit sequence number.
                        if (sequence == 0)
                        {
                            if (stream.Length >= 64 && stream.Length <= 4095)
                            {
                                /* Save the first frame PCI. */
                                pdu.Data[offset++] = (byte)(0x10 | ((stream.Length >> 8) & 0x0F));
                                pdu.Data[offset++] = (byte)(stream.Length & 0xFF);

                                // Pack the data.
                                stream.Seek(0, SeekOrigin.Begin);
                                stream.Read(pdu.Data, offset, 64 - offset);
                                offset += 64 - 2;
                            }
                            else
                            {
                                // Pack the first frame.
                                pdu.Data[offset++] = 0x10;
                                pdu.Data[offset++] = 0x00;
                                pdu.Data[offset++] = (byte)((stream.Length >> 24) & 0xFF);
                                pdu.Data[offset++] = (byte)((stream.Length >> 16) & 0xFF);
                                pdu.Data[offset++] = (byte)((stream.Length >> 8) & 0xFF);
                                pdu.Data[offset++] = (byte)(stream.Length & 0xFF);

                                // Pack the data.
                                stream.Seek(0, SeekOrigin.Begin);
                                stream.Read(pdu.Data, offset, (int)(stream.Length - offset));
                            }
                        }
                        // Consecutive frames.
                        else
                        {
                            // Pack the consecutive frame.
                            pdu.Data[offset++] = (byte)(0x20 + (sequence & 0x0f));

                            // Check the remaining length.
                            if ((stream.Length - stream.Position) > (64 - offset))
                            {
                                // Pack the data.
                                stream.Read(pdu.Data, offset, (int)(64 - offset));
                            }
                            else
                            {
                                // Pack the data.
                                stream.Read(pdu.Data, offset, (int)(stream.Length - stream.Position));
                            }
                        }
                    }
                    if (pdu.DLC != 8)
                    {
                        byte count = (byte)(stream.Length < (64 - offset) ? stream.Length : (64 - offset));
                        offset += count;
                        /* Save the dlc. */
                        pdu.DLC = offset;
                    }
                }
            }
            return pdu;
        }

        /// <summary>
        /// Transmit the flow control frame.
        /// </summary>
        /// <param name="DLC"></param>
        /// <returns></returns>
        protected override Pdu? BuildFlowControlFrame(byte DLC)
        {

            int ret = 0;
            byte format = 0;
            byte offset = 0;
            byte address = 0;
            CanfdDatalinkPdu pdu = new CanfdDatalinkPdu();

            // Get the physical request id format and address.
            pdu.Id = GetParameter<UInt32>(PHY_REQ_ID);
            format = GetParameter<byte>(PHYS_REQ_FORMAT);
            address = GetParameter<byte>(PHYS_REQ_EXT_ADDR);

            // Set standard or extended flags
            pdu.Flags = (byte)(format & 0x02);
            if (DLC > 0)
            {
                pdu.DLC = DLC;
            }
            else
            {
                pdu.DLC = 64;
            }
             

            if ((ret == 0) && (pdu.Data != null))
            {
                // Clear the data field
                pdu.Clear();

                // Set extended address if available.
                if ((format & 0x08) == 1)
                {
                    pdu.Data[offset++] = address;
                }

                pdu.Data[offset++] = 0x30;
                pdu.Data[offset++] = 0x00;
                pdu.Data[offset++] = 0x00;
            }

            return pdu;

        }

        /// <summary>
        /// The method is used to parse the received CAN datalink layer PDU and save them into the given stream.
        /// </summary>
        /// <param name="pdu">CAN datalink PDU</param>
        /// <param name="blockSize">Block Size</param>
        /// <param name="stmin">Minimum interval time</param>
        /// <returns>0 if successful</returns>
        protected override int ParseFlowControlFrame(CanDatalinkPdu pdu, out int blockSize, out int stmin)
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
        /// The method is used to parse the received CAN Fd datalink layer PDU and save them into the given stream.
        /// </summary>
        /// <param name="pdu">CAN datalink PDU</param>
        /// <param name="stream">Transport layer message raw data</param>
        /// <param name="sequence">The received sequence number</param>
        /// <param name="blockSize">Block Size</param>
        /// <param name="stmin">Minimum interval time</param>
        /// <returns>0 if successful</returns>
        protected override int ParseFrame(CanDatalinkPdu pdu, Stream stream, byte sequence, out int blockSize, out int stmin)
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
                        //if (id != pdu.Id)
                        {
                            //ret = -1; //id is wrong.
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
                            if (length <= (UInt32)(pdu.DLC - 1))
                            {
                                if (pdu.DLC <= 8)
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
                                else if (pdu.DLC > 8 && pdu.DLC <= 64)
                                {
                                    /* Check the CAN_FD format: the first byte must be 0x00. */
                                    if (length == 0)
                                    {
                                        length = (UInt16)(pdu.Data[offset++] & 0xFF);
                                        if ((length <= ((pdu.DLC - 1))) && (length >= 8))
                                        {
                                            // Save the data into the given stream.
                                            stream.Write(pdu.Data, offset, length);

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
                                        return -1;
                                    }
                                }
                            }
                            else { return -1; }
                            break;

                        // The first frame.
                        case 1:

                            // Get the length.
                            length = (ushort)((pdu.Data[offset] & 0x0F) << 8 | pdu.Data[offset + 1]);
                            offset += 2;
                            /* The first frame length must bigger than 7 bytes. */
                            if (pdu.DLC < 8)
                            {
                                return -1;
                            }
                            else if (pdu.DLC >= 8 && pdu.DLC <= 64)
                            {
                                /* The 4-16 bit FF_DL == 0. */
                                if (0 == length)
                                {
                                    /* Calculate the FF_DL in the first frame 3-6 bytes field. */
                                    length = ((ushort)(((pdu.Data[offset] & 0xFF) << 24) | ((pdu.Data[offset + 1] & 0xFF) << 16) |
                                        ((pdu.Data[offset + 2] & 0xFF) << 8) | (pdu.Data[offset + 3] & 0xFF)));

                                    offset += 4;

                                    /* The 3-6 bytes FF_DL must bigger than 4095.  */
                                    if (length > 4095)
                                    {
                                        //Save the data into the given stream.
                                        stream.Write(pdu.Data, 2, pdu.DLC - offset);

                                        //Set the stream length.
                                        stream.SetLength(length);
                                    }
                                    /* Invalid FF_DL in the first frame. */
                                    else
                                    {
                                        return -1;
                                    }
                                }
                                else if (length >= 8)
                                {
                                    if (pdu.DLC - 2 > 0)
                                    {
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
                                }
                                /* The first frame length can not < 8 bytes. */
                                else if (length < 8)
                                {
                                    return -1;
                                }
                            }
                            /* Invalid length. */
                            else
                            {
                                return -1;
                            }
                            break;

                        // The consecutive frame.
                        case 2:
                            sequence = (byte)(sequence & (byte)0x0F);
                            //Check the received sequence number.
                            if ((pdu.Data[offset++] & 0x0F) == sequence)
                            {
                                remainNum = (UInt16)(stream.Length - stream.Position);
                                if (remainNum > 63 || remainNum > pdu.DLC - 1)
                                {
                                    //Save the data into the given stream.
                                    stream.Write(pdu.Data, 1, pdu.DLC - 1);
                                }
                                else
                                {
                                    //Save the data into the given stream.
                                    stream.Write(pdu.Data, 1, remainNum);
                                }
                            }
                            else
                            {
                                Log.Information("Can fdtransport : parse frame {0:x} {1:x}", pdu.Data[0], sequence);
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
                                    Log.Error("Can fdtransport: The message length exceeds the network layer cache size of the receiving end.");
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
    }
}
