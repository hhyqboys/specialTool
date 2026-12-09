
using Sumarte.Adapters.Models;
using Sumarte.Protocols;
using System.Xml.Serialization;

namespace Sumarte.Adapters
{
    /// <summary>
    /// The class define the adapter devices.
    /// </summary>
    [XmlInclude(typeof(UartAdapter))]
    [XmlInclude(typeof(XaAdapter))]
    [XmlInclude(typeof(ZlgAdapter))]
    [XmlInclude(typeof(SumartBluetoothAdapter))]
    public abstract class Adapter
    {
        /// <summary>
        /// The adapter running flag.
        /// </summary>
        private bool _running = false;

        /// <summary>
        /// The adapter running flag.
        /// </summary>
        [XmlIgnore]
        public bool Running
        {
            get 
            {
                lock (this)
                {
                    return _running;
                }
            }
            set
            {
                lock (this)
                {
                    _running = value;
                }
            }
        }

        /// <summary>
        /// The name of the adapter.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Get the specific channel datalink with channel type.
        /// </summary>
        /// <param name="channel"></param>
        /// <returns></returns>

        /// <summary>
        /// The available datalinks.
        /// </summary>
        public List<Datalink> Datalinks { get; set; }

        /// <summary>
        /// The default constructor.
        /// </summary>
        public Adapter()
        {
            Name = "";
            Datalinks = new List<Datalink>();
        }

        /// <summary>
        /// Start the adapter.
        /// </summary>
        /// <returns>0 if successful</returns>
        public abstract Task<int> StartAsync();

        /// <summary>
        /// Stop the adapter
        /// </summary>
        /// <returns>0 if successful</returns>
        public abstract Task<int> StopAsync();
    }
}
