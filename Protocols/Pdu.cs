namespace Sumarte.Protocols
{
    /// <summary>
    /// The protocol data unit.
    /// </summary>
    public class Pdu
    {
        /// <summary>
        /// The timestamp when the data unit generated.
        /// </summary>
        public Int64 Timestamp { get; set; }

        /// <summary>
        /// True: Tx, False: Rx
        /// </summary>
        public bool Tx { get; set; }

        /// <summary>
        /// The raw data of the protocol data unit.
        /// </summary>
        public byte[]? Data { get; set; }
    }
}
