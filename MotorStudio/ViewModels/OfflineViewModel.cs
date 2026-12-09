using MotorStudio.Services;
using Serilog;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.MotorStudio.Services;
using Sumarte.Mvvm.Commands;
using Sumarte.Protocols;
using Sumarte.Protocols.Diag;
using Sumarte.Ultilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Sumarte.MotorStudio.Resources;

namespace Sumarte.MotorStudio.ViewModels
{
    public class OfflineViewModel : ViewModel<OfflineModel>
    {
        public const UInt16 RID_MOTOR_ALIGN = 0x0215;
        public const UInt16 RID_THRO_OPENING_LNG = 0x0212;

        public const UInt16 RID_MOTOR_HALL = 0x0216;

        /// <summary>
        /// 
        /// </summary>
        private readonly McuSecurityService _securityService;
        /// <summary>
        /// The applicaton layer protocol.
        /// </summary>
        private UdsService _uds;
        private CancellationTokenSource _job3E80Cts;
        private Task? _job3ETask;
        private CancellationToken token3E80;
        public bool IsTurnCalibration
        {
            get => Model?.IsTurnCalibration ?? false;
            set
            {
                Model.IsTurnCalibration = value;
                OnPropertyChanged(nameof(IsTurnCalibration));
            }
        }
        public bool IsHallSelfLearning
        {
            get => Model?.IsHallSelfLearning ?? false;
            set
            {
                Model.IsHallSelfLearning = value;
                OnPropertyChanged(nameof(IsHallSelfLearning));
            }
        }
        public bool IsMotorAlignment
        {
            get => Model?.IsMotorAlignment ?? false;
            set
            {
                Model.IsMotorAlignment = value;
                OnPropertyChanged(nameof(IsMotorAlignment));
            }
        }
        public bool IsFast = true;

        public OfflineViewModel(UdsService _udsService)
        {
            _uds = _udsService;
            _securityService = new McuSecurityService(_uds);
        }
        /// <summary>
        /// The command is used to Turn calibration;
        /// </summary>
        public ICommand TurnCalibration => new AsyncCommand(async sender =>
        {
            // Calibrate the 0-degree knob value
            int result = -1;
            if (_job3ETask != null)
            {
                _job3E80Cts.Cancel();
                await _job3ETask;
                _job3ETask = null;
            }
            // Attempt to unlock the MCU using UDS Security Access (Service 0x27).
            // Returns true if unlock was successful, false otherwise.
            var success = await _securityService.UnlockMCUAsync();
            onPropertyChanged();
            if (success)
            {
                //发送3E80维持会话,在这个job结束后,3E80停止发送
                _job3E80Cts = new CancellationTokenSource();
                token3E80 = _job3E80Cts.Token;
                _job3ETask = Task.Run(async () =>
                {
                    try
                    {
                        if (_uds.Running)
                        {
                            var _securityService = new McuSecurityService(_uds);
                            var startTime = HighResolutionTimer.Milliseconds;
                            while (_uds.Running && !token3E80.IsCancellationRequested)
                            {
                                if (HighResolutionTimer.Milliseconds - startTime > 3_000)
                                {
                                    startTime = HighResolutionTimer.Milliseconds;
                                    Service3e service3e = new Service3e();
                                    service3e.SubFunction = service3e.SUPPRESS_RESPONSE;
                                    await _uds.Request(service3e.BuildRequest());
                                }
                                else
                                {
                                    await Task.Delay(100, token3E80);
                                }
                            }
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        //正常停止
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "3E后台任务异常");
                    }
                }, token3E80);

                do
                {
                    var boxResult = MessageBox.Show(
                                                    Strings.OfflineView_Msg_ThrottleReleasePrompt,
                                                    Strings.OfflineView_Caption_Calibration,
                                                    MessageBoxButton.OKCancel, MessageBoxImage.Information);
                    //Cancel calibration
                    if (boxResult == System.Windows.MessageBoxResult.Cancel)
                    {
                        break;
                    }

                    result = await setOffset(0);

                    if (result == 0)
                    {
                        MessageBox.Show(Strings.OfflineView_Msg_CalibrationSuccess,
                                        Strings.OfflineView_Caption_Calibration,
                                        MessageBoxButton.OK, MessageBoxImage.Information);
                        break;
                    }
                    else
                    {
                        boxResult = MessageBox.Show(
                                                    string.Format(Strings.OfflineView_Msg_CalibrationFailedFmt, result),
                                                    Strings.OfflineView_Caption_Calibration,
                                                    MessageBoxButton.OKCancel, MessageBoxImage.Error);
                        if (boxResult == MessageBoxResult.Cancel)
                        {
                            break;
                        }
                    }
                } while (true);

                // Calibrate the 100-degree knob value
                do
                {
                    MessageBoxResult boxResult = MessageBox.Show(Strings.OfflineView_Msg_ThrottleFullPrompt, Strings.OfflineView_Caption_Calibration, MessageBoxButton.OKCancel, MessageBoxImage.Information);
                    //Cancel calibration
                    if (boxResult == MessageBoxResult.Cancel)
                    {
                        break;
                    }

                    result = await setOffset(0x64);

                    if (result == 0)
                    {
                        MessageBox.Show(Strings.OfflineView_Msg_CalibrationSuccess, Strings.OfflineView_Caption_Calibration, MessageBoxButton.OK, MessageBoxImage.Information);
                        break;
                    }
                    else
                    {
                        boxResult = MessageBox.Show(string.Format(Strings.OfflineView_Msg_CalibrationFailedFmt,result), Strings.OfflineView_Caption_Calibration, MessageBoxButton.OKCancel, MessageBoxImage.Error);
                        if (boxResult == MessageBoxResult.Cancel)
                        {
                            break;
                        }
                    }
                } while (true);

                _job3E80Cts.Cancel();
                MessageBox.Show(Strings.OfflineView_Msg_CalibrationComplete, Strings.OfflineView_Caption_Calibration, MessageBoxButton.OK, MessageBoxImage.Information);

            }
        });


        /// <summary>
        /// Motor alignment
        /// </summary>
        public ICommand MotorAlignment => new SyncCommand(sender =>
        {
            int result = 0;
            var _task = Task.Run(async () =>
            {
                if (_job3ETask != null)
                {
                    _job3E80Cts.Cancel();
                    await _job3ETask;
                    _job3ETask = null;
                }
                _job3E80Cts = new CancellationTokenSource();
                token3E80 = _job3E80Cts.Token;
                var success = await _securityService.UnlockMCUAsync();
                var i = 0;

                if (!success)
                {
                    _job3E80Cts.Cancel();
                    result = -1;
                }

                else
                {
                    _job3ETask = Task.Run(async () =>
                    {
                        try
                        {
                            if (_uds.Running)
                            {
                                var _securityService = new McuSecurityService(_uds);
                                var startTime = HighResolutionTimer.Milliseconds;
                                while (_uds.Running && !token3E80.IsCancellationRequested)
                                {
                                    if (HighResolutionTimer.Milliseconds - startTime > 3_000)
                                    {
                                        startTime = HighResolutionTimer.Milliseconds;
                                        Service3e service3e = new Service3e();
                                        service3e.SubFunction = service3e.SUPPRESS_RESPONSE;
                                        await _uds.Request(service3e.BuildRequest());
                                    }
                                    else
                                    {
                                        await Task.Delay(100, token3E80);
                                    }
                                }
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            //正常停止
                        }
                        catch (Exception ex)
                        {
                            Log.Error(ex, "3E后台任务异常");
                        }
                    }, token3E80);
                    do
                    {

                        Service31 service31 = new Service31();
                        service31.Subfunc = Service31.START_ROUTINE;
                        service31.Id = RID_MOTOR_ALIGN;
                        service31.BuildPayload = writer =>
                        {
                            return 0;
                        };
                        Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                        if (repsonse != null)
                        {
                            result = service31.ParseResponse(repsonse);
                            break;
                        }
                        else
                        {
                            i++;
                        }
                    } while (i < 5);
                }
                if (result == 0)
                {
                    i = 0;
                    Service31 service31 = new Service31();
                    string TipStr = string.Empty;
                    int ParseState = 2;
                    float UnDegree = -99999;
                    service31.ParsePayload += (reader) =>
                    {
                        ParseState = reader.ReadByte();
                        Stream stream = reader.BaseStream;

                        long remain = stream.Length - stream.Position;
                        if (remain == 3)
                        {
                            reader.ReadByte();
                            int Degree = reader.ReadInt16();
                            UnDegree = (float)(Degree * 180.0 / 32768);
                        }
                        return 0;
                    };
                    var startTime = HighResolutionTimer.Milliseconds;
                    do
                    {
                        service31.Subfunc = Service31.REQUEST_ROUTINE_RESULTS;
                        service31.Id = RID_MOTOR_ALIGN;
                        service31.BuildPayload = writer =>
                        {
                            return 0;
                        };
                        Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                        if (repsonse != null)
                        {
                            result = service31.ParseResponse(repsonse);
                        }
                        switch (ParseState)
                        {
                            case 0:
                                TipStr = Strings.OfflineView_Msg_MotorAlignComplete;
                                if (UnDegree != -99999)
                                {
                                    TipStr += string.Format(Strings.OfflineView_Msg_MotorUnbalanceFmt, UnDegree);
                                }
                                break;
                            case 1:
                                TipStr =Strings.OfflineView_Msg_MotorAlignFailed;
                                break;
                        }
                        if (ParseState != 2)
                        {

                            break;
                        }
                        await Task.Delay(200);
                    } while (HighResolutionTimer.Milliseconds - startTime < 60_000 && i < 5);
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show(TipStr, Strings.OfflineView_Msg_Info, MessageBoxButton.OK, MessageBoxImage.Information);
                    });
                }
                else
                {

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show(Strings.OfflineView_Msg_MotorAlignFailed, Strings.OfflineView_Msg_Error, MessageBoxButton.OK, MessageBoxImage.Error);
                    });
                }

                _job3E80Cts.Cancel();
            });
        });



        /// <summary>
        /// HallSelfLearning
        /// </summary>
        public ICommand HallSelfLearning => new SyncCommand(sender =>
        {
            int result = 0;
            var _task = Task.Run(async () =>
            {
                if (_job3ETask != null)
                {
                    _job3E80Cts.Cancel();
                    await _job3ETask;
                    _job3ETask = null;
                }
                _job3E80Cts = new CancellationTokenSource();
                token3E80 = _job3E80Cts.Token;

                var success = await _securityService.UnlockMCUAsync();
                onPropertyChanged();
                var i = 0;
                float UnDegree = -99999;
                bool? IsSameDirection = null;

                if (!success)
                {
                    result = -1;
                }
                else
                {
                    _job3ETask = Task.Run(async () =>
                    {
                        try
                        {
                            if (_uds.Running)
                            {
                                var _securityService = new McuSecurityService(_uds);
                                var startTime = HighResolutionTimer.Milliseconds;
                                while (_uds.Running && !token3E80.IsCancellationRequested)
                                {
                                    if (HighResolutionTimer.Milliseconds - startTime > 3_000)
                                    {
                                        startTime = HighResolutionTimer.Milliseconds;
                                        Service3e service3e = new Service3e();
                                        service3e.SubFunction = service3e.SUPPRESS_RESPONSE;
                                        await _uds.Request(service3e.BuildRequest());
                                    }
                                    else
                                    {
                                        await Task.Delay(100, token3E80);
                                    }
                                }
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            //正常停止
                        }
                        catch (Exception ex)
                        {
                            Log.Error(ex, "3E后台任务异常");
                        }
                    }, token3E80);

                    do
                    {

                        Service31 service31 = new Service31();
                        service31.Subfunc = Service31.START_ROUTINE;
                        service31.Id = RID_MOTOR_HALL;
                        service31.BuildPayload = writer =>
                        {
                            return 0;
                        };
                        Pdu? response = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                        if (response == null || (response.Data != null && response.Data.Length >= 3 && response.Data[0] == 0x7F && response.Data[1] == 0x31))
                        {
                            result = -2;
                            Log.Debug("result = -2");
                        }
                        else if (response != null)
                        {
                            result = service31.ParseResponse(response);
                        }
                    }
                    while (result == -2 && i++ < 3);
                }
                if (result == 0)
                {
                    i = 0;
                    Service31 service31 = new Service31();
                    string TipStr = string.Empty;
                    int ParseState = 2;
                    int ParseUVW = -1;
                    service31.ParsePayload += (reader) =>
                    {
                        try
                        {
                            ParseState = reader.ReadByte();

                            ParseUVW = reader.ReadByte();

                            Stream stream = reader.BaseStream;
                            long remain = stream.Length - stream.Position;

                            Log.Debug($"ParseState = {ParseState}");
                            Log.Debug($"ParseUVW = {ParseUVW}");

                            if (remain == 1)
                            {
                                IsSameDirection = reader.ReadByte() == 0;
                                Log.Debug($"IsSameDirection = {IsSameDirection}");
                            }
                            if (remain == 2)
                            {
                                int Degree = reader.ReadInt16();
                                UnDegree = (float)(Degree * 180.0 / 32768);
                                Log.Debug($"UnDegree = {UnDegree}");
                            }
                        }
                        catch
                        {

                        }
                        return 0;
                    };
                    var startTime = HighResolutionTimer.Milliseconds;
                    do
                    {
                        service31.Subfunc = Service31.REQUEST_ROUTINE_RESULTS;
                        service31.Id = RID_MOTOR_HALL;
                        service31.BuildPayload = writer =>
                        {
                            return 0;
                        };
                        Pdu? response = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                        if (response == null)
                        {
                            ParseState = 2;
                            i = 0;
                        }
                        else
                        {
                            if (response.Data != null && response.Data.Length >= 3 && response.Data[0] == 0x7F && response.Data[1] == 0x31)
                            {
                                ParseState = 99;
                                i++;
                            }
                            else
                            {
                                result = service31.ParseResponse(response);
                            }
                        }

                        switch (ParseState)
                        {
                            case 0:
                                TipStr = Strings.OfflineView_Msg_HallLearnSuccess;
                                switch (ParseUVW)
                                {
                                    case 0:
                                        TipStr += Strings.OfflineView_Msg_UvwSeq_UVW;
                                        break;
                                    case 1:
                                        TipStr += Strings.OfflineView_Msg_UvwSeq_UWV;
                                        break;
                                    case 2:
                                        TipStr += Strings.OfflineView_Msg_UvwSeq_VUW;
                                        break;
                                    case 3:
                                        TipStr += Strings.OfflineView_Msg_UvwSeq_VWU;
                                        break;
                                    case 4:
                                        TipStr += Strings.OfflineView_Msg_UvwSeq_WUV;
                                        break;
                                    case 5:
                                        TipStr += Strings.OfflineView_Msg_UvwSeq_WVU;
                                        break;
                                }
                                if (UnDegree != -99999)
                                {
                                    TipStr += string.Format(Strings.OfflineView_Msg_OffsetAngleFmt, UnDegree);
                                }
                                break;
                            case 1:
                                i++;
                                TipStr = Strings.OfflineView_Msg_HallLearnFailed;
                                break;
                            case 99:
                                TipStr = Strings.OfflineView_Msg_HallConditionNotMet;
                                break;
                        }
                        if (ParseState != 2 || i >= 5)
                        {
                            Application.Current.Dispatcher.Invoke(() =>
                            {
                                MessageBox.Show(TipStr, Strings.OfflineView_Msg_Info, MessageBoxButton.OK, MessageBoxImage.Information);
                            });
                            break;
                        }
                        await Task.Delay(400);
                    } while (HighResolutionTimer.Milliseconds - startTime < 60_000 || i <= 5);
                }
                else
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show(Strings.OfflineView_Msg_HallLearnFailed, Strings.OfflineView_Msg_Error, MessageBoxButton.OK, MessageBoxImage.Error);
                    });

                }
                _job3E80Cts.Cancel();
            });
        });


        public void onPropertyChanged()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                OnPropertyChanged(nameof(TurnCalibration));
                OnPropertyChanged(nameof(MotorAlignment));
                OnPropertyChanged(nameof(HallSelfLearning));
            });
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        private async Task<int> setOffset(byte value)
        {
            int result = 0;

            result = await IsSwitchSessionNeeded();

            if (result == 0)
            {
                Service31 service31 = new Service31();
                service31.Subfunc = Service31.START_ROUTINE;
                service31.Id = RID_THRO_OPENING_LNG;
                service31.BuildPayload = writer =>
                {
                    writer.Write(value);
                    return 0;
                };
                Pdu? repsonse = await (_uds?.Request(service31.BuildRequest()) ?? Task.FromResult(default(Pdu)));
                if (repsonse != null)
                {
                    result = service31.ParseResponse(repsonse);
                }
            }
            else
            {
                result = -1;
            }

            return result;
        }
        /// <summary>
        ///  UDS extended session switch + authentication
        /// </summary>
        /// <param name="IsIoControl">false rountine  true  io control</param>
        /// <returns>0=Success; -1=Connection failed; Other=Command failed</returns>
        public async Task<int> IsSwitchSessionNeeded(bool IsIoControl = false)
        {
            int result = 0;
            do
            {
                if (!_uds.Running)
                {
                    result = -1;
                    Log.Debug($"Connection failed.");
                    break;
                }
                //Get MCU diagnostic level via UDS 22 service
                // Attempt to unlock the MCU using UDS Security Access (Service 0x27).
                // Returns true if unlock was successful, false otherwise.
                var success = await _securityService.UnlockMCUAsync();
                if (!success)
                {
                    result = -1;
                }
                break;
            } while (false);


            return result;
        }


    }
}
