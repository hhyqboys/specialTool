// <copyright file="VbaCanDatalink.cs" company="Sumarte Technology">
// Copyright (c) 2024 All Rights Reserved
// </copyright>
// <author>zhangjianhang@sumarte.com</author>
// <date>2024/06/25</date>
// <summary>The CanTransportPdu definition</summary>
namespace Sumarte.Protocols
{
    public class CanTransportPdu : Pdu
    {
        /// <summary>
        /// The identifier.
        /// </summary>
        public uint Id { get; set; }

        /// <summary>
        /// The direction rx and tx
        /// </summary>
        public byte Dir { get; set; }

        ///// <summary>
        ///// The extended or standard frame.
        ///// </summary>
        //public byte Flags { get; set; }

        /// <summary>
        /// The data length count <= 8 
        /// </summary>
        public UInt32 Length { get; set; }

        /// <summary>
        /// The flag is used to notify up layer.
        /// </summary>
        public byte Flag { get; set; }

        /// <summary>
        /// Call the method to create a new CAN datalink pdu.
        /// </summary>
        public CanTransportPdu() => Data = new byte[4096];


        public enum CanTransportPduFlagEnum
        {
            FlagTransmitted = 0,           
            FlagStartReceived,            
            FlagReceived,                  
            FlagError,                    

        }

    }
}
