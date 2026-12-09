// <copyright file="VbaCanDatalink.cs" company="Sumarte Technology">
// Copyright (c) 2024 All Rights Reserved
// </copyright>
// <author>zhangjianhang@sumarte.com</author>
// <date>2025/07/15</date>
// <summary>The CanDatalink definition</summary>

using Serilog;
using Sumarte.Protocols;
using Sumarte.Ultilities;
using System.Threading.Channels;

namespace Sumarte.Protocols
{
    /// <summary>
    /// The class define the CAN datalink layer.
    /// </summary>
    public abstract class CanDatalink : Datalink
    {
        /// <summary>
        /// The parameter name for TSEG1
        /// </summary>
        public const string TSEG1 = "tseg1";

        /// <summary>
        /// The parameter name for TSEG2
        /// </summary>
        public const string TSEG2 = "tseg2";

        /// <summary>
        /// 
        /// </summary>
        public const string SMPL = "smpl";

        /// <summary>
        /// 
        /// </summary>
        public const string SJW = "sjw";

        /// <summary>
        /// 
        /// </summary>
        public const string USE_TR = "use_tr";

        /// <summary>
        /// 
        /// </summary>
        public const string MODE = "mode";

        /// <summary>
        /// 
        /// </summary>
        public const string RECOVERY = "recovery";

        /// <summary>
        /// 
        /// </summary>
        public const string TX_MODEL = "tx_mode";

        public long startReceivesTime = 0;
        public long endReceivesTime = 0;
        public long endTime = 0;
        public long errorTime = 0;

        /// <summary>
        /// The transmit buffer.
        /// </summary>
        protected Channel<Pdu> _txChannel;

        /// <summary>
        /// The receiving buffer for transmitting message.
        /// </summary>
        protected Channel<Pdu> _rxChannel;

        protected bool isClear = false;

        /// <summary>
        /// The transmitting task.
        /// </summary>
        protected Task<int>? _txTask = null;

        /// <summary>
        /// The receiving task
        /// </summary>
        protected Task<int>? _rxTask = null;

        /// <summary>
        /// The callcellation token source which used to terminate the transmitting and receiving task.
        /// </summary>
        protected CancellationTokenSource? _cts;

        /// <summary>
        /// The method is used to create a new CAN datalink with default setting.
        /// </summary>
        protected CanDatalink() : base(Layer.Datalink, "ISO11898")
        {
            SetParameter<byte>(TSEG1, 9, true);
            SetParameter<byte>(TSEG2, 2, true);
            SetParameter<byte>(SMPL, 1, true);
            SetParameter<byte>(SJW, 1, true);
            SetParameter<byte>(MODE, 0, true);
            SetParameter<byte>(RECOVERY, 1, true);

            _txChannel = Channel.CreateBounded<Pdu>(200);
            _rxChannel = Channel.CreateBounded<Pdu>(200);
        }

        /// <summary>
        /// The method is used to start the datalink transmitting and recieving.
        /// </summary>
        /// <returns></returns>
        public override async Task<int> StartAsync()
        {
            int ret = 0;
            _txTask = null;
            _rxTask = null;
            _cts = new CancellationTokenSource();

            await ClearHelper();

            // The task is used to transmit the buffered CAN datalink PDUs
            if (_txTask == null)
            {
                _txTask = Task.Run(async () =>
                {
                    // Exit the task loop if canncellation token set.
                    while (!_cts.Token.IsCancellationRequested)
                    {

                        try
                        {
                            // Read a new PDU from the channel.
                            Pdu? pdu = await _txChannel.Reader.ReadAsync(_cts.Token).ConfigureAwait(false);
                            
                            // Call the adapter transmit method to send the PDU
                            if (pdu != null && pdu.Data != null)
                            {
                                string formated = BitConverter.ToString(pdu.Data);
                                Log.Information($"Can Tx: {formated}");

                                ret = Transmit(pdu);
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            break;
                        }
                        catch (Exception)
                        {
                            //Log.Error(ex.Message);
                            //Log.Error(ex.StackTrace ?? "Exception stack is null");

                            break;
                        }
                    }

                    return ret;
                });
            }


            if (_rxTask == null)
            {
                // The task is used to read CAN datalink PDU from the adapter.
                _rxTask = Task.Run(async () =>
                {
                    // Exit the task loop if cancellation token set.
                    while (!_cts.Token.IsCancellationRequested)
                    {
                        try
                        {

                            startReceivesTime = HighResolutionTimer.Milliseconds;
                            // Call the adapter receive method to receive the pdu.

                            Pdu[]? pdus = Receives();

                            // Call the adapter receive method to receive the pdu.
                            if (pdus != null && pdus.Length > 0)
                            {
                                foreach (var pdu in pdus)
                                {
                                    // Notify all listeners that a new PDU has been received.
                                    if (pdu != null && pdu is CanDatalinkPdu)
                                    {
                                        CanDatalinkPdu? canDatalinkPdu = pdu as CanDatalinkPdu;

                                        // Validate
                                        if (canDatalinkPdu != null && canDatalinkPdu.Data != null)
                                        {
                                            string formated = BitConverter.ToString(canDatalinkPdu.Data);
                                            //Log.Information($"Can Rx:{canDatalinkPdu.Id} {formated}");

                                            // Transmitting?
                                            if (canDatalinkPdu.Tx && !isClear)
                                            {
                                                await _rxChannel.Writer.WriteAsync(canDatalinkPdu, _cts.Token).ConfigureAwait(false);
                                            }
                                            // Receiving?
                                            else
                                            {
                                                OnPduReceived(pdu);
                                            }
                                        }
                                    }
                                }
                            }
                            else
                            {
                                await Task.Delay(1);
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            break;
                        }
                        catch (Exception ex)
                        {
                            errorTime = HighResolutionTimer.Milliseconds;
                            Log.Error(ex.Message);
                            Log.Error(ex.StackTrace ?? "Exception stack is null");
                            break;
                        }
                    }
                    return ret;
                });
            }


            // Supress the warning.
            int result = await base.StartAsync();

            return result;
        }

        /// <summary>
        /// The method is used to stop the datalink receiving and transmitting.
        /// </summary>
        /// <returns></returns>
        public override async Task<int> StopAsync()
        {
            int result = 0;
            //Console.WriteLine("----------");
            _cts?.Cancel();

            if (_txTask != null)
            {
                if (_txTask.Status == TaskStatus.WaitingForActivation || _txTask.Status == TaskStatus.Created)
                {
                    _txTask = null;
                    // 任务没有启动，返回 0
                    return 0;
                }

                try
                {
                    result = await _txTask;
                }
                catch (OperationCanceledException)
                {
                    // 任务被取消
                    result = 0; // 可以返回取消标志或特定的错误码
                }
                finally
                {
                    _txTask = null;
                }
            }

            if (_rxTask != null)
            {

                if (_rxTask.Status == TaskStatus.WaitingForActivation || _rxTask.Status == TaskStatus.Created)
                {
                    _rxTask = null;
                    // 任务没有启动，返回 0
                    return 0;
                }

                try
                {
                    result = await _rxTask;
                }
                catch (OperationCanceledException)
                {
                    // 任务被取消
                    result = 0; // 可以返回取消标志或特定的错误码
                }
                finally
                {
                    _rxTask = null;
                }
            }

            await ClearHelper();

            // Call base stop
            result = await base.StopAsync();

            return result;
        }

        /// <summary>
        /// The method is used to transmit the CAN datalink PDU with async mode
        /// </summary>
        /// <param name="pdu">The CAN datalink PDU</param>
        /// <returns></returns>
        public override async Task<int> TransmitAsync(Pdu pdu, CancellationToken token = default)
        {
            int result = -1;
            CancellationTokenSource cts = new CancellationTokenSource(30000);
            token = cts.Token;
            try
            {
                // Validate the pdu.
                if (pdu != null && pdu is CanDatalinkPdu)
                {
                    CanDatalinkPdu? txPdu = pdu as CanDatalinkPdu;

                    // Valid 
                    if (txPdu != null)
                    {
                        //Log.Information("Can datalink：check pdu. ");
                        try
                        {
                            // Buffered the PDU.
                            await _txChannel.Writer.WriteAsync((CanDatalinkPdu)txPdu, token);
                            result = 0;
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("-----" + ex.Message);
                            Log.Error(ex.Message);
                            Log.Error(ex.StackTrace ?? "exception stack is null");
                            result = -1;
                        }
                        //Receive the transmitted PDU
                        //try
                        //{

                        //    Pdu rxPdu = await _rxChannel.Reader.ReadAsync(token);
                        //    //Log.Information("Can datalink：read successfully. ");

                        //    if (rxPdu is CanDatalinkPdu rxpdu && txPdu.Id == rxpdu.Id)
                        //    {
                        //        result = 0;
                        //        //Log.Information("Can datalink：transmit successfully.");
                        //    }
                        //    else
                        //    {
                        //        result = -1;
                        //        Log.Information("Can datalink：transmited pdu is different with received.");
                        //    }
                        //}
                        //catch
                        //{
                        //    Log.Warning("Can datalink: send timeout");
                        //}
                    }
                    else
                    {
                        result = -1;
                        Log.Information("Can datalink: invalid pdu.");
                    }
                }
                else
                {
                    result = -2;
                    Log.Information("Can datalink: invalid pdu.");
                }
            }
            catch (Exception ex)
            {

                Log.Error(ex.Message);
                Log.Error(ex.StackTrace ?? "exception stack is null");
            }

            return result;
        }


        /// <summary>
        /// The method is used to clear the input buffer.
        /// </summary>
        /// <param name="token"></param>
        /// <returns></returns>
        protected override async Task<int> ClearHelper(CancellationToken token = default)
        {
            isClear = true;
            // Clear all buffered message.
            for (int i = 0; i < _txChannel.Reader.Count; i++)
            {
                await _txChannel.Reader.ReadAsync(token);
            }

            for (int i = 0; i < _rxChannel.Reader.Count; i++)
            {
                await _rxChannel.Reader.ReadAsync(token);
            }
            isClear = false;

            return 0;
        }

        /// <summary>
        /// The method try to receive a new PDU from UART.
        /// </summary>
        /// <param name="token"></param>
        /// <returns></returns>
        public override async Task<Pdu?> ReceivedAsync(CancellationToken token = default)
        {
            Pdu? pdu = await _rxChannel.Reader.ReadAsync(token);

            return pdu;
        }
    }
}
