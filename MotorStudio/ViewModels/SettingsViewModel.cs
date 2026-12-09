using MotorStudio.Services;
using Serilog;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.MotorStudio.Properties;
using Sumarte.Mvvm.Commands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO.Ports;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;

namespace Sumarte.MotorStudio.ViewModels
{
    public class SettingsViewModel : ViewModel<SettingModel>
    {
        /// <summary>
        /// The device information
        /// </summary>
        public string? _selectedDevInfo;

        public string ConnectedLabel { get; set; } = "Connect";
        /// <summary>
        /// The all available COM device detail information.
        /// </summary>
        public Dictionary<string, string> _devInfos = new Dictionary<string, string>();
        private bool _isLinkControl = false;
        private int _serialBaudrate;
        private int _canBaudrate;
        private int _canFDBaudrate;
        private int _canFDHighSpeedBaudRate;
        private bool _canMode;
        private float _RSHUNT;

        public event Action<double>? RSHUNTChanged;



        public bool isLinkControl
        {
            get => _isLinkControl;
            set
            {
                if (value != _isLinkControl)
                {
                    _isLinkControl = value;
                    OnPropertyChanged(nameof(isLinkControl));
                }
            }
        }

        public int SerialBaudrate
        {
            get => _serialBaudrate;
            set
            {
                if (value != _serialBaudrate)
                {
                    _serialBaudrate = value;
                    OnPropertyChanged(nameof(SerialBaudrate));
                }
            }
        }
        public float RSHUNT
        {
            get
            {
                return _RSHUNT;
            }
            set
            {

                _RSHUNT = value;
                RSHUNTChanged?.Invoke(value);
                OnPropertyChanged(nameof(RSHUNT));
            }
        }
        public int CanBaudrate
        {
            get => _canBaudrate;
            set
            {
                if (value != _canBaudrate)
                {
                    _canBaudrate = value;
                    OnPropertyChanged(nameof(CanBaudrate));
                }
            }
        }

        public int CanFDBaudrate
        {
            get => _canFDBaudrate;
            set
            {
                if (value != _canFDBaudrate)
                {
                    _canFDBaudrate = value;
                    OnPropertyChanged(nameof(CanFDBaudrate));
                }
            }
        }

        public int CanFDHighSpeedBaudRate
        {
            get => _canFDHighSpeedBaudRate;
            set
            {
                if (value != _canFDHighSpeedBaudRate)
                {
                    _canFDHighSpeedBaudRate = value;
                    OnPropertyChanged(nameof(CanFDHighSpeedBaudRate));
                }
            }
        }


        public bool CanMode
        {
            get => _canMode;
            set
            {
                if (value != _canMode)
                {
                    _canMode = value;
                    OnPropertyChanged(nameof(CanMode));
                }
            }
        }


        /// <summary>
        /// The port name of the uart.
        /// </summary>
        public string PortName { get; set; } = string.Empty;

        public DynService DynService { get; set; }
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
        /// The available device informations.
        /// </summary>
        public ObservableCollection<string> DevInfos { get; set; } = new ObservableCollection<string>();

        public SettingsViewModel(DynService service) : base()
        {
            DynService = service;
            _isLinkControl = Properties.Settings.Default.IsLinkControl;
            _serialBaudrate = Properties.Settings.Default.SerialBaudrate;
            _canBaudrate = Properties.Settings.Default.CanBaudrate;
            _canFDBaudrate = Properties.Settings.Default.CanFDBaudRate;
            _canFDHighSpeedBaudRate = Properties.Settings.Default.CanFDHighSpeedBaudRate;
            _canMode = Properties.Settings.Default.CanMode;

        }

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

        });

        /// <summary>
        /// The command is used to connect to the selected device.
        /// </summary>
        /// <returns></returns>
        public ICommand ConnectedAction => new AsyncCommand(async sender =>
        {
            await Task.Run(async () =>
            {
                int result = -1;
                if (ConnectedLabel == "Connect")
                {

                    if (DynService != null && !string.IsNullOrEmpty(PortName))
                    {
                        result = await DynService.Open(PortName);
                    }
                    if (result == 0)
                    {
                        ConnectedLabel = "Disconnect";
                    }
                }
                else
                {
                    if (DynService != null)
                    {
                        result = await DynService.Close();
                        if (result == 0)
                        {
                            ConnectedLabel = "Connect";
                        }
                    }
                }
            });
            OnPropertyChanged(nameof(ConnectedLabel));
        });


        public ICommand SaveCommand => new SyncCommand(sender =>
        {
            Properties.Settings.Default.IsLinkControl = _isLinkControl;
            Properties.Settings.Default.SerialBaudrate = _serialBaudrate;
            Properties.Settings.Default.CanBaudrate = _canBaudrate;
            Properties.Settings.Default.CanFDBaudRate = _canFDBaudrate;
            Properties.Settings.Default.CanFDHighSpeedBaudRate = _canFDHighSpeedBaudRate;
            Properties.Settings.Default.CanMode = _canMode;
            Properties.Settings.Default.Save(); // 持久化到用户配置文件
        });
        public ICommand UpdateRshuntCommand => new SyncCommand(sender =>
        {
            if (sender is TextBox textBox)
            {
                // 强制把 TextBox 的值同步到 RSHUNT
                textBox.GetBindingExpression(TextBox.TextProperty).UpdateSource();

                // 可选：按回车后自动取消焦点（更友好）
                Keyboard.ClearFocus();
            }
        });
    }
}
