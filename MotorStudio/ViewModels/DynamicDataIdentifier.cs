using Sumarte.MotorStudio.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.MotorStudio.ViewModels
{
    /// <summary>
    /// The class is used to build a service 2A request and parse the 2A response.
    /// </summary>
    public class DynamicDataIdentifier
    {
        /// <summary>
        /// Use the dictionary to get the signal group with fast search.
        /// </summary>
        private Dictionary<ushort, SignalGroup> _map = new Dictionary<ushort, SignalGroup>();

        /// <summary>
        /// The signal group which used to build a smallest unit for the 2A request.
        /// </summary>
        private List<SignalGroup> _groups = new List<SignalGroup>();

        /// <summary>
        /// The method is used to add a new signal into 
        /// </summary>
        /// <param name="signal"></param>
        public void AddSignal(SignalViewModel signal)
        {
            // Get the already add group if available
            if (_map.ContainsKey(signal.Id))
            {
                SignalGroup group = _map[signal.Id];
                group.AddSignal(signal);
            }
            else
            {
                SignalGroup group = new SignalGroup(signal.Id);
                group.AddSignal(signal);
                _map.Add(signal.Id, group);
                _groups.Add(group);
            }
        }

        /// <summary>
        /// The method is used to build a request for 2C aservice.
        /// </summary>
        /// <param name="writer"></param>
        public int BuildRequest(BinaryWriter writer)
        {
            // Make the each group to sorts with offset and calculate its length.
            foreach (var group in _groups)
            {
                group.BuildRequest(writer);
            }

            return 0;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="reader"></param>
        /// <returns></returns>
        public void ParseResponse(int timestamp, BinaryReader reader)
        {
            // Make the each group to parse it signals indivdrual
            foreach (var group in _groups)
            {
                group.ParseRespones(timestamp, reader);
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public void Clear()
        { 
            foreach (var group in _groups)
            {
                group.Signals.Clear();
            }

            _groups.Clear();
            _map.Clear();
        }
    }
}
