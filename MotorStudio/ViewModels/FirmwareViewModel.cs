using ControlzEx.Standard;
using Microsoft.Extensions.FileProviders;
using Microsoft.Win32;
using MotorStudio.Services;
using Serilog;
using Sumarte.Adapters.ViewModels;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.MotorStudio.Resources;
using Sumarte.Mvvm.Commands;
using Sumarte.Protocols;
using Sumarte.Protocols.Diag;
using Sumarte.Ultilities;
using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static System.Runtime.InteropServices.JavaScript.JSType;


namespace Sumarte.MotorStudio.ViewModels
{
    /// <summary>
    /// The view model for firmware
    /// </summary>
    public class FirmwareViewModel : ViewModel<FirmwareModel>
    {

        public const UInt32 APP_START_ADDR = 0x08004000;
        private const int UartDelay = 40;

        /// <summary>
        /// The progress of the downloading.
        /// </summary>
        private int _progress;


        public Models.BinHeaderInfo? FileInfo
        {
            get => _fileInfo;
            set
            {
                _fileInfo = value;
                OnPropertyChanged(nameof(FileInfo));
            }
        }

        /// <summary>
        /// The view mode of the uart adapter.
        /// </summary>
        private UartViewModel _uartViewModel;
        private ZlgViewModel _zlgViewModel;
        private BluetoothViewModel _bluetoothViewModel;
        private XaViewModel _xaViewModel;



        /// <summary>
        /// The view model of the uds service.
        /// </summary>
        private UdsService _udsService;
        private bool isDownloadEn
        {
            get => _isDownloadEn;
            set
            {
                _isDownloadEn = value;
                OnPropertyChanged(nameof(EnterBootLoader));
                OnPropertyChanged(nameof(DownloadAction));

            }
        }
        private bool isDownload
        {
            get => _isDownload;
            set
            {
                _isDownload = value;
                OnPropertyChanged(nameof(EnterBootLoader));
                OnPropertyChanged(nameof(DownloadAction));

            }
        }
        private CancellationTokenSource? Cts;
        private bool _isDownloadEn = false;
        private bool _isDownload = true;
        private Models.BinHeaderInfo? _fileInfo;

        /// <summary>
        /// The full path name of the firmware image file.
        /// </summary>
        public string? ImageFile
        {
            get => Model?.ImageFile;
            set
            {
                if (Model != null)
                {
                    Model.ImageFile = value;
                }
                OnPropertyChanged(nameof(ImageFile));
                OnPropertyChanged(nameof(DownloadAction));
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public int DownloadProcess
        {
            get => _progress;
            set
            {
                _progress = value;
                OnPropertyChanged(nameof(DownloadProcess));
            }
        }

        /// <summary>
        /// The command is used to find the image file.
        /// </summary>
        public ICommand BrowserImageFileAction => new SyncCommand(p =>
        {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Filter = "Binary file (*.bin)|*.bin";
            dialog.Title = "Select binary file";
            dialog.Multiselect = false;

            // A file choosed
            if (dialog.ShowDialog() == true)
            {
                string selectedFile = dialog.FileName;

                // Check if the file exists
                if (!System.IO.File.Exists(selectedFile))
                {
                    MessageBox.Show(Strings.FirmwareView_Msg_FileNotExist);
                    return;
                }

                // Check if the file extension is .bin
                if (System.IO.Path.GetExtension(selectedFile).ToLowerInvariant() != ".bin")
                {
                    MessageBox.Show(Strings.FirmwareView_Msg_OnlyBinSupported);
                    return;
                }
                // 若导入的是加密 bin，自动解析头部并把元信息回填到输入框
                if (BinFileProcessor.TryReadHeader(dialog.FileName, out var header))
                {
                    if (header != null)
                    {
                        FileInfo = (BinHeaderInfo)header;
                    }
                    else
                    {
                        FileInfo = null;
                    }
                }

                ImageFile = dialog.FileName;
            }
        });


        /// <summary>
        /// Start download sequence.
        /// </summary>
        public ICommand EnterBootLoader => new AsyncCommand(async p =>
        {
            DownloadProcess = 0;
            if (!_udsService.Running) await _udsService.StartAsync();
            isDownloadEn = true;

            Cts = new CancellationTokenSource();

            Service10 service10 = new Service10();
            service10.Subfunc = Service10.EXTENDED_DIAG_SESSION;
            service10.SuppressPositiveResponse = true;
            Pdu request = service10.BuildRequest();
            Pdu? response = await _udsService.Request(request);
            while (!Cts.Token.IsCancellationRequested)
            {
                request = service10.BuildRequest();
                response = await _udsService.Request(request);
                await Task.Delay(5);
            }
        }, p => !isDownloadEn);


        /// <summary>
        /// Start download sequence.
        /// </summary>
        public ICommand DownloadAction => new AsyncCommand(async p =>
        {
            if (!_udsService.Running) await _udsService.StartAsync();
            isDownloadEn = true;
            isDownload = false;
            Cts?.Cancel();
            await Task.Delay(5);
            await StartAsync();

            if (_udsService.Running) await _udsService.StopAsync();
            isDownloadEn = false;
            isDownload = true;
        }, p => isDownload && isDownloadEn);

        /// <summary>
        /// Start download sequence.
        /// </summary>
        public ICommand StopAction => new AsyncCommand(async p =>
        {
            DownloadProcess = 0;
            isDownload = false;
            Cts?.Cancel();
            if (_udsService.Running)
            {
                await StopAsync();
            }
        },
        p =>
        {
            return ((_uartViewModel.Running || _bluetoothViewModel.Running) && _udsService.Running);
        });

        /// <summary>
        /// 升级结束事件：success 表示是否成功，message 为给现场看的中文结果文案。
        /// 用来替代原来“成功/失败就弹一个 MessageBox”的做法，改由界面用醒目大字提示。
        /// </summary>
        public event Action<bool, string>? UpgradeFinished;

        /// <summary>
        /// 升级过程中第一个失败原因；非空即视为本次升级失败。
        /// </summary>
        private string? _upgradeError;

        /// <summary>
        /// 记录失败原因（只保留第一个，后续连带失败不覆盖）。
        /// </summary>
        private void Fail(string message)
        {
            if (_upgradeError == null)
            {
                _upgradeError = message;
            }
            Log.Warning($"固件升级失败：{message}");
        }


        /// <summary>
        /// The method is used to start the protocol stack and listen on it.
        /// </summary>
        /// <returns></returns>
        public async Task<int> StartAsync()
        {
            int result = 0;
            DownloadProcess = 0;
            _upgradeError = null;
            // Valid the default protocol stack
            while (_udsService != null)
            {
                // Try to switch to the extension session.
                Service10 service10 = new Service10();
                Pdu request;
                Pdu? response;


                // Try to switch to the programming session.
                service10.Subfunc = Service10.PROGRAMMING_SESSION;
                service10.SuppressPositiveResponse = true;
                await (_udsService.Request(service10.BuildRequest()));

                await Task.Delay(2000);

                DownloadProcess += 4;

                // Try to request a new seed.
                Service27 service27 = new Service27();
                service27.Subfunc = 0x09;
                request = service27.BuildRequest();
                response = await _udsService.Request(request);
                if (response == null || (result = service27.ParseResponse(response)) != 0)
                {
                    Fail(Strings.FirmwareView_Msg_GetSeedFailed);
                    break;
                }

                if (_uartViewModel.Running) await Task.Delay(UartDelay);

                byte[] random = new byte[4] { 0, 0, 0, 0 };
                if (service27.Seed != null)
                {
                    random = service27.Seed;
                }

                DownloadProcess += 4;
                // Calculate the key
                service27.Key = new byte[4] { 0, 0, 0, 0 };
                service27.Key = UdsSecurityAccess.GenerateKey(random, 1);
                service27.Subfunc = 0x0A;
                request = service27.BuildRequest();
                response = await _udsService.Request(request);

                if (_uartViewModel.Running) await Task.Delay(UartDelay);

                if (response == null || (result = service27.ParseResponse(response)) != 0)
                {
                    Fail(Strings.FirmwareView_Msg_SecurityUnlockFailed);
                    break;
                }

                DownloadProcess += 4;

                byte ret = 0;
                Service31 service31 = new Service31();
                if (ImageFile != null)
                {
                    byte[] fileData;
                    if (FileInfo == null)

                    {
                        // 一次性将整个文件读入内存
                        fileData = File.ReadAllBytes(ImageFile);
                    }
                    else
                    {
                        fileData = BinFileProcessor.DecryptFromFile(ImageFile, out var header);
                        FileInfo = header;
                    }
                    UInt32 fileLength = (UInt32)fileData.Length;

                    // Try to request erase flash.
                    service31.Subfunc = Service31.START_ROUTINE;
                    service31.Id = 0xFF00;

                    service31.ParsePayload = w =>
                    {
                        ret = w.ReadByte();
                        return 0;
                    };

                    service31.BuildPayload = w =>
                    {
                        w.Write(Service31.Swap32(APP_START_ADDR));
                        w.Write(Service31.Swap32(fileLength));
                        return 0;
                    };
                    request = service31.BuildRequest();
                    response = await _udsService.Request(request);
                    if (response == null || (result = service31.ParseResponse(response)) != 0)
                    {
                        Fail(Strings.FirmwareView_Msg_EraseFailed);
                        break;
                    }

                    if (_uartViewModel.Running) await Task.Delay(UartDelay);

                    if (ret != 0x01)
                    {
                        Fail(Strings.FirmwareView_Msg_EraseFailed);
                        break;
                    }
                    DownloadProcess += 4;
                    // Try to request download.
                    Service34 service34 = new Service34();
                    service34.Addr = APP_START_ADDR;
                    service34.Length = fileLength;
                    request = service34.BuildRequest();
                    response = await _udsService.Request(request);
                    if (response == null || (result = service34.ParseResponse(response)) != 0)
                    {
                        Fail(Strings.FirmwareView_Msg_DownloadRequestFailed);
                        break;
                    }

                    if (_uartViewModel.Running) await Task.Delay(UartDelay);

                    DownloadProcess += 4;

                    var OldDownloadProcess = DownloadProcess;
                    // Try to transfer the data.
                    Service36 service36 = new Service36();
                    service36.BlockLength = service34.BlockLength;

                    byte[] buffer = new byte[service34.BlockLength - 2];
                    int offset = 0;
                    while (offset < fileData.Length)
                    {
                        int length = Math.Min(buffer.Length, fileData.Length - offset);
                        Array.Copy(fileData, offset, buffer, 0, length);

                        service36.BuildPayload = w =>
                        {
                            w.Write(service36.BlockNum);
                            w.Write(buffer, 0, length);
                            string formated = BitConverter.ToString(buffer);
                            Log.Information($"Bluetooth Rx: Data:{formated}");
                            service36.BlockNum++;
                            return 0;
                        };
                        request = service36.BuildRequest();
                        response = await _udsService.Request(request);
                        if (response == null || (result = service36.ParseResponse(response)) != 0)
                        {
                            Fail(Strings.FirmwareView_Msg_DataTransmitFailed);
                            break;
                        }

                        if (_uartViewModel.Running) await Task.Delay(UartDelay);

                        offset += length;
                        DownloadProcess = OldDownloadProcess + (int)(((double)offset / (double)fileData.Length) * 80);
                    }
                    DownloadProcess = 100;

                    // Try to exit the tranfer.
                    Service37 service37 = new Service37();
                    request = service37.BuildRequest();
                    response = await _udsService.Request(request);
                    if (response == null || (result = service37.ParseResponse(response)) != 0)
                    {
                        Fail(Strings.FirmwareView_Msg_CancelDownloadFailed);
                        break;
                    }
                    if (_uartViewModel.Running) await Task.Delay(UartDelay);

                }

                // Check the crc
                service31 = new Service31();
                service31.Subfunc = Service31.START_ROUTINE;
                service31.Id = 0xFF01;
                service31.ParsePayload = w =>
                {
                    ret = w.ReadByte();
                    return 0;
                };
                request = service31.BuildRequest();
                response = await _udsService.Request(request);
                if (response == null || (result = service31.ParseResponse(response)) != 0)
                {
                    Fail(Strings.FirmwareView_Msg_CrcCheckFailed);
                    break;
                }

                if (ret != 0x01)
                {
                    Fail(Strings.FirmwareView_Msg_CheckFailed);
                    break;
                }
                if (_uartViewModel.Running) await Task.Delay(UartDelay);
                // Try to exit the tranfer.
                Service11 service11 = new Service11();
                service11.Subfunc = Service11.HARD_RESET;
                service11.SuppressPositiveResponse = true;
                await (_udsService.Request(service11.BuildRequest()));

                UpgradeFinished?.Invoke(true, Strings.FirmwareView_Msg_UpdateFinished);

                // 升级成功：进度条先停在 100% 停一下给现场看清，然后自动清零，
                // 下一台设备扫码连上后从 0 开始，不会让残留的满格进度误导操作员。
                await Task.Delay(800);
                DownloadProcess = 0;
                break;
            }

            if (_upgradeError != null)
            {
                UpgradeFinished?.Invoke(false, _upgradeError);
                return result == 0 ? -1 : result;
            }

            return result;
        }

        /// <summary>
        /// The method is used to stop the protocol stack and listening.
        /// </summary>
        /// <returns></returns>
        public async Task<int> StopAsync()
        {
            int result = 0;
            Cts?.Cancel();
            await _udsService.StopAsync();

            return result;
        }

        /// <summary>
        /// The default constructor of the firmware view model
        /// </summary>
        public FirmwareViewModel(UartViewModel uartViewModel, ZlgViewModel zlgViewModel, XaViewModel xaViewModel, BluetoothViewModel bluetoothViewModel, UdsService udsService)
        {
            _uartViewModel = uartViewModel;
            _xaViewModel = xaViewModel;
            _zlgViewModel = zlgViewModel;
            _bluetoothViewModel = bluetoothViewModel;
            _uartViewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(UartViewModel.Running))
                {
                    OnPropertyChanged(nameof(DownloadAction));
                    OnPropertyChanged(nameof(StopAction));
                    OnPropertyChanged(nameof(EnterBootLoader));

                }
            };

            _xaViewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(XaViewModel.Running))
                {
                    OnPropertyChanged(nameof(DownloadAction));
                    OnPropertyChanged(nameof(StopAction));
                }
            };

            _bluetoothViewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(BluetoothViewModel.Running))
                {
                    OnPropertyChanged(nameof(DownloadAction));
                    OnPropertyChanged(nameof(StopAction));
                }
            };

            _zlgViewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(ZlgViewModel.Running))
                {
                    OnPropertyChanged(nameof(DownloadAction));
                    OnPropertyChanged(nameof(StopAction));
                }
            };

            _udsService = udsService;
            _udsService.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(UdsService.Running))
                {
                    OnPropertyChanged(nameof(DownloadAction));
                    OnPropertyChanged(nameof(StopAction));
                }
            };
        }
    }
}
