using Sumarte.MotorStudio.Models;
using Sumarte.Protocols.Diag;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.ViewModels
{
    /// <summary>
    /// The class is used to group the signals to form a new diagnostic request
    /// or parse a new diagnostic response.
    /// </summary>
    public class SignalGroup 
    {
        /// <summary>
        /// The data identifier of the signal group.
        /// </summary>
        private ushort Id { get; set; }

        /// <summary>
        /// The offset of the signal group.
        /// </summary>
        private byte Offset { get; set; } = 1;

        /// <summary>
        /// The length of the signal group.
        /// </summary>
        private byte Length { get; set; }

        /// <summary>
        /// The all signal belong to the groupd.
        /// </summary>
        public List<SignalViewModel> Signals { get; set; } = new List<SignalViewModel>();

        /// <summary>
        /// 
        /// </summary>
        /// <param name="id"></param>
        public SignalGroup(ushort id)
        {
            Id = id;
        }

        /// <summary>
        /// Add a new signal into the group.
        /// </summary>
        /// <param name="signal"></param>
        public void AddSignal(SignalViewModel signal)
        {
            Signals.Add(signal);
        }

        /// <summary>
        /// Build the request first.
        /// </summary>
        /// <param name="writer"></param>
        public void BuildRequest(BinaryWriter writer)
        {
            // Sort the signal with offset.
            Signals.Sort((s1, s2) => s1.Offset - s2.Offset);

            // Re-calculate the group offset and length.
            Length = 0;
            Offset = Signals[0].Offset;
            foreach (var signal in Signals)
            {
                Length += signal.Length;
            }

            writer.Write(DiagService.Swap16(Id));
            writer.Write(Offset);
            writer.Write(Length);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="reader"></param>
        /// <exception cref="NotImplementedException"></exception>
        public void ParseRespones(int timestamp, BinaryReader reader)
        {
            foreach (var signal in Signals)
            {
                signal.Parse(timestamp, reader);
            }
        }
    }
}
