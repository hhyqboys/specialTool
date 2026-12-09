using Sumarte.Protocols;

namespace Sumarte.Protocols
{
    /// <summary>
    /// The CAN datalink layer protocol data unit
    /// </summary>
    public class CanDatalinkPdu : Pdu
    {
        /// <summary>
        /// The identifier.
        /// </summary>
        public uint Id { get; set; }

        /// <summary>
        /// The extended or standard frame.
        /// </summary>
        public byte Flags { get; set; }

        /// <summary>
        /// The data length count <= 8 
        /// </summary>
        public byte DLC { get; set; }

        /// <summary>
        /// Call the method to create a new CAN datalink pdu.
        /// </summary>
        public CanDatalinkPdu() => Data = new byte[8];

        /// <summary>
        /// 
        /// </summary>
        public void Clear()
        {
            if (Data != null)
            {
                Array.Clear(Data, 0, Data.Length);
            }
        }
    }
}
