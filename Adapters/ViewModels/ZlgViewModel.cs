using Serilog;
using Sumarte.Adapters;
using Sumarte.Adapters.Models;
using Sumarte.Adapters.ViewModels;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.Mvvm.Commands;
using System.Collections.ObjectModel;

namespace Sumarte.Adapters.ViewModels
{
    /// <summary>
    /// View model for the ZLG CAN adapter.
    /// </summary>
    public class ZlgViewModel : ViewModel<ZlgAdapter>
    {
        private bool _isEditable = false;

        public bool IsDeviceEditable
        {
            get => _isEditable;
            set
            {
                _isEditable = value;
                OnPropertyChanged(nameof(IsDeviceEditable));
            }
        }


        /// <summary>
        /// Gets or sets the standard CAN baud rate.
        /// </summary>
        public int BaudRate
        {
            get => Model?.Baudrate ?? 500000;
            set
            {
                if (Model != null) Model.Baudrate = value;
                OnPropertyChanged(nameof(BaudRate));
            }
        }

        /// <summary>
        /// Gets or sets the high-speed baud rate for CAN FD.
        /// </summary>
        public uint HighSpeedBaudRate
        {
            get => Model?.HighSpeedBaudRate ?? 1000000;
            set
            {
                if (Model != null) Model.HighSpeedBaudRate = value;
                OnPropertyChanged(nameof(HighSpeedBaudRate));
            }
        }

        /// <summary>
        /// Gets or sets the running state of the device.
        /// </summary>
        public bool Running
        {
            get => Model?.Running ?? false;
            set
            {
                if (Model != null) Model.Running = value;
                OnPropertyChanged(nameof(Running));
            }
        }

        /// <summary>
        /// Collection of available device information.
        /// </summary>

        /// <summary>
        /// Collection of available standard baud rates.
        /// </summary>
        public ObservableCollection<int> BaudRates { get; set; } = new ObservableCollection<int>
        {
            125000,
            250000,
            500000,
            1000000
        };

        /// <summary>
        /// Collection of available high-speed baud rates for CAN FD.
        /// </summary>
        public ObservableCollection<uint> HighSpeedBaudRates { get; set; } = new ObservableCollection<uint>
        {
            1000000,
            2000000,
            4000000,
            8000000
        };




        /// <summary>
        /// Default constructor.
        /// </summary>
        public ZlgViewModel()
        {
            // Set default baud rates
            BaudRate = 500000;
            HighSpeedBaudRate = 1000000;
        }

        /// <summary>
        /// Handles model changes.
        /// </summary>
        protected override void OnModelChanged()
        {
            OnPropertyChanged(nameof(Running));
            OnPropertyChanged(nameof(BaudRate));
            OnPropertyChanged(nameof(HighSpeedBaudRate));
        }
    }
}
