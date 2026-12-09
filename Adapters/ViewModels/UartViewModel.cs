using Serilog;
using Sumarte.Adapters.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.Mvvm.Commands;
using Sumarte.Protocols.Uart;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO.Ports;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Sumarte.Adapters.ViewModels
{
    /// <summary>
    /// The view model of the UART adapter.
    /// </summary>
    public class UartViewModel : ViewModel<UartAdapter>
    {
        /// <summary>
        /// The device information
        /// </summary>
        public string? _selectedDevInfo;

        /// <summary>
        /// The all available COM device detail information.
        /// </summary>
        public Dictionary<string, string> _devInfos = new Dictionary<string, string>();
        private bool _isEditable = false;

        public bool IsDeviceEditable
        {
            get=>_isEditable;
            set
            {
                _isEditable = value;
                OnPropertyChanged(nameof( IsDeviceEditable));
            }
        }


        /// <summary>
        /// The port name of the uart.
        /// </summary>
        public string? PortName
        {
            get => Model?.PortName;
            set
            {
                if (Model != null) Model.PortName = value;

                OnPropertyChanged(PortName);
            }
        }

        /// <summary>
        /// The baudrate of the uart
        /// </summary>
        public int Baudrate
        {
            get => Model?.Baudrate??9216000;
            set
            {
                if (Model != null) Model.Baudrate = value;
                OnPropertyChanged(nameof(Baudrate));
            }
        }

        /// <summary>
        /// The data field bits length
        /// </summary>
        public int DataBits
        {
            get => Model?.DataBits??8;
            set
            {
                if (Model != null) Model.DataBits = value;
                OnPropertyChanged(nameof(DataBits));
            }
        }

        /// <summary>
        /// The stop bits length.
        /// </summary>
        public int StopBits
        {
            get => Model?.StopBits??1;
            set 
            {
                if (Model != null) Model.StopBits = value;
                OnPropertyChanged(nameof(StopBits));
            }
        }

        /// <summary>
        /// The current selected device.
        /// </summary>
        public string? SelectedDevInfo 
        {
            get => _selectedDevInfo;
            set
            {
                _selectedDevInfo = value;

                if (value != null && _devInfos.ContainsKey(value))
                {
                    PortName = _devInfos[value];
                }

                OnPropertyChanged(nameof(SelectedDevInfo));
            }
        }

        /// <summary>
        /// Get the running status.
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
        /// The available device informations.
        /// </summary>
        public ObservableCollection<string> DevInfos { get; set; } = new ObservableCollection<string>();

        /// <summary>
        /// All available baudrate.
        /// </summary>
        public ObservableCollection<int> Baudrates { get; set; } = new ObservableCollection<int>
        {
            9600,
            115200,
            921600,
        };

        /// <summary>
        /// The command is used to scan all available UART. 
        /// </summary>
        public ICommand ScanAction => new AsyncCommand(async sender =>
        {
            await Task.Run(() => 
            {
                // Get all available port names.
                var portNames = SerialPort.GetPortNames();

                // Clear the device information
                _devInfos.Clear();

                try
                {
                    // Build the query command 
                    string command = "SELECT * FROM Win32_PnPEntity WHERE Caption LIKE '%(COM%)'";

                    // Get the all COM device.
                    using (var searcher = new ManagementObjectSearcher(command))
                    {
                        // Walk throgh all COM device.
                        foreach (var device in searcher.Get())
                        {
                            string caption = device["Caption"]?.ToString() ?? "";

                            // Get the COM name from port name
                            foreach (var portName in portNames)
                            {
                                // The COM was found.
                                if (caption.Contains($"({portName})"))
                                {
                                    _devInfos.Add(caption, portName);
                                }
                            }
                        }
                    }
                }
                catch (ManagementException ex)
                {
                    Log.Error(ex, "Failed to get the detail information of the com.");
                }
            });

            // Update available device information.
            DevInfos.Clear();
            foreach (var key in _devInfos.Keys)
            {
                DevInfos.Add(key);
            }

            // Update selected device information
            if (PortName != null)
            {
                if (_devInfos.ContainsValue(PortName))
                {
                    SelectedDevInfo = _devInfos.Where(pair => pair.Value == PortName).Select(pair => pair.Key).FirstOrDefault();
                }
            }

            // Update selected baudrate.
            OnPropertyChanged(nameof(Baudrate));
        });

        /// <summary>
        /// The default constructor of the uart view model.
        /// </summary>
        /// <param name="adapter"></param>
        public UartViewModel() { }

        /// <summary>
        /// 
        /// </summary>
        protected override void OnModelChanged()
        {
            OnPropertyChanged(nameof(PortName));
            OnPropertyChanged(nameof(Baudrate));
            OnPropertyChanged(nameof(DataBits));
            OnPropertyChanged(nameof(StopBits));
            OnPropertyChanged(nameof(Baudrate));
        }
    }
}
