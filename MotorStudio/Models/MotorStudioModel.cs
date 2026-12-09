using Sumarte.Adapters.Models;
using Sumarte.Adapters.ViewModels;
using Sumarte.Mvvm.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace Sumarte.MotorStudio.Models
{
    /// <summary>
    /// The root model for motor studio application
    /// </summary>
    public class MotorStudioModel : FileModel
    {
        /// <summary>
        /// The adapter device setting.
        /// </summary>
        public UartAdapter UartAdapter { get; set; } = new UartAdapter();

        /// <summary>
        /// The xa view model.
        /// </summary>
        public XaAdapter XaAdapter { get; set; } = new XaAdapter();

        /// <summary>
        /// The zlg view model.
        /// </summary>
        public ZlgAdapter ZlgAdapter { get; set; } = new ZlgAdapter();
        /// <summary>
        /// The bluetooth view model.
        /// </summary>
        public SumartBluetoothAdapter BluetoothAdapter { get; set; } = new SumartBluetoothAdapter();
        /// <summary>
        /// The motor configuration.
        /// </summary>
        public MotorModel Motor { get; set; } = new MotorModel();

        /// <summary>
        /// The MCU configuration.
        /// </summary>
        public McuModel Mcu { get; set; } = new McuModel();

        /// <summary>
        /// The MCU configuration.
        /// </summary>
        public MonitorModel Monitor { get; set; } = new MonitorModel();

        /// <summary>
        /// The firmware configuration.
        /// </summary>
        public FirmwareModel Firmware { get; set; } = new FirmwareModel();
        public OfflineModel Offline { get; set; } = new OfflineModel();


        public bool IsFirmware { get; set; } = false;
        public bool IsConfiguration { get; set; } = false;
        public bool IsOffline { get; set; } = false;

        /// <summary>
        /// Build the internal references.
        /// </summary>
        /// <returns></returns>
        public override bool BuildReferences()
        {
            return Monitor.BuildReferences();
        }
    }
}
