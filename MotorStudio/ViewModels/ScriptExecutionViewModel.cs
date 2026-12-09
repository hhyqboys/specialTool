using ICSharpCode.AvalonEdit.Document;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using MotorStudio.Services;
using Serilog;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.MotorStudio.Services;
using Sumarte.Mvvm.Commands;
using Sumarte.Protocols.Diag;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace Sumarte.MotorStudio.ViewModels
{
    public class ScriptExecutionViewModel : ViewModel<ScriptExecutionModel>
    {
        /// <summary>
        /// 
        /// </summary>
        private readonly McuSecurityService _securityService;

        public readonly UdsService _uds;
        private TextDocument _Document = new TextDocument();
        public TextDocument Document
        {
            get { return _Document; }
            set
            {
                if (_Document != value)
                {
                    _Document = value;
                    OnPropertyChanged(nameof(Document));
                }
            }
        }

        public EventHandler? FileLoaded;
        public string? FileName { get; set; }

        public int offset = 0;
        public ScriptExecutionViewModel(UdsService _udsService)
        {
            Document.Text = "//Please fill in the script execution content";
            _uds = _udsService;
            _securityService = new McuSecurityService(_uds);
        }

        /// <summary>
        /// The command to import the script.
        /// </summary>
        public ICommand ImportScriptCommand => new SyncCommand(sender =>
        {
            var openFileDialog = new Microsoft.Win32.OpenFileDialog();
            openFileDialog.Filter = "Script Files (*.cs)|*.cs|All Files (*.*)|*.*";
            if (openFileDialog.ShowDialog() == true)
            {
                FileName = openFileDialog.FileName;
                Document.Text = File.ReadAllText(FileName);
                FileLoaded?.Invoke(this, EventArgs.Empty);
            }
        });

        public void InsertContent(string content)
        {
            Document.Text = Document.Text.Insert(offset, content);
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

            if (result != 0)
            {
                Log.Debug($"Routines command failed.");
            }
            return result;
        }


        public async Task RampCommandAsync(UInt16 Id, Object target, UInt16 duration)
        {
            int result = await IsSwitchSessionNeeded();

            if (result == 0)
            {
                Service31 service31 = new Service31();
                service31.Subfunc = Service31.START_ROUTINE;
                service31.Id = Id;
                service31.BuildPayload = writer =>
                {
                    // Transform the RPM to 0.1Hz
                    if (target is Int16)
                    {
                        writer.Write(Service31.SwapS16((Int16)target));

                    }
                    else if (target is byte[])
                    {
                        writer.Write((byte[])target);
                    }
                    writer.Write(Service31.Swap16(duration));

                    return 0;
                };
                if (_uds != null) await (_uds.Request(service31.BuildRequest()));
            }
        }
        /// <summary>
        /// The command to save the script.
        /// </summary>
        public ICommand SaveScriptCommand => new SyncCommand(sender =>
        {
            if (string.IsNullOrWhiteSpace(FileName))
            {
                var saveFileDialog = new Microsoft.Win32.SaveFileDialog();
                saveFileDialog.Filter = "Script Files (*.cs)|*.cs|All Files (*.*)|*.*";
                if (saveFileDialog.ShowDialog() == true)
                {
                    FileName = saveFileDialog.FileName;
                    File.WriteAllText(FileName, Document.Text);
                }
            }
            else
            {
                File.WriteAllText(FileName, Document.Text);
            }
        });
        /// <summary>
        /// The command to execute the script.
        /// </summary>
        public ICommand ExecuteScriptCommand => new SyncCommand(async sender =>
        {
            // TODO 将文字 "  await RampCommandAsync(RID_SPEED_RAMP, targetSpeed, Duration);" 执行
            string scriptContent = Document.Text;
            // 过滤掉以 # 开头且看起来是注释的行（简单实现）
            var lines = scriptContent.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            var filteredLines = lines.Where(line => !line.TrimStart().StartsWith("#")).ToArray();
            string cleanScript = string.Join(Environment.NewLine, filteredLines);

            if (string.IsNullOrWhiteSpace(cleanScript))
            {
                MessageBox.Show("脚本内容为空", "提示");
                return;
            }
            try
            {

                var script = CSharpScript.Create<Task>(cleanScript,
                globalsType: typeof(ScriptExecutionViewModel),
                options: ScriptOptions.Default
                    .WithReferences(typeof(ScriptExecutionViewModel).Assembly)
                    .WithImports(
                                "System",
                                "System.Threading",
                                "System.Collections.Generic",
                                "System.Threading.Tasks",
                                "Sumarte.MotorStudio.ViewModels",
                                "Sumarte.Mvvm.Commands",
                                "Sumarte.MotorStudio.Services",
                                "Sumarte.Mvvm.ViewModels",
                                "Sumarte.Protocols",
                                "Sumarte.Ultilities",
                                "Sumarte.Protocols.Diag",
                                "Serilog"
                                )
                    );

                var state = await script.RunAsync(this);

                // 获取并等待脚本返回的 Task
                if (state.ReturnValue is Task userTask)
                {
                    await userTask.ConfigureAwait(false);  // 避免死锁（视 UI 线程情况）
                }
                else
                {
                    // 如果脚本未返回 Task，可记录警告
                    Log.Warning("脚本未返回 Task 对象");
                }
            }
            catch (CompilationErrorException ex)
            {
                Log.Error($"脚本编译失败：\r\n{string.Join("\r\n", ex.Diagnostics)}", "编译错误");
                MessageBox.Show($"脚本编译失败：\r\n{string.Join("\r\n", ex.Diagnostics)}", "编译错误");
            }
            catch (Exception ex)
            {
                Log.Error($"脚本执行异常：{ex.Message}", "执行错误");
                MessageBox.Show($"脚本执行异常：{ex.Message}", "执行错误");
            }
        });


        #region 功能按钮
        /// <summary>
        /// The command to add a function.
        /// </summary>
        public ICommand AddFunctionCommand => new SyncCommand(sender =>
        {
            string functionstr = "void Run()\r\n{\r\n}\r\nRun();";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a function asynchronously.
        /// </summary>
        public ICommand AddFunctionAsyncCommand => new SyncCommand(sender =>
        {
            string functionstr = "async Task Run()\r\n{\r\n\r\n}\r\nRun()";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a delay.
        /// </summary>
        public ICommand AddDelayCommand => new SyncCommand(sender =>
        {
            string functionstr = "await Task.Delay(1000);";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a variable.
        /// </summary>
        public ICommand AddIntVariableCommand => new SyncCommand(sender =>
        {
            string functionstr = "int variable = 10;\nList<int> variable = new List<int>();";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a float variable.
        /// </summary>
        public ICommand AddFloatVariableCommand => new SyncCommand(sender =>
        {
            string functionstr = "float variable = 10.0f;\nList<float> variable = new List<float>();";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a double variable.
        /// </summary>
        public ICommand AddDoubleVariableCommand => new SyncCommand(sender =>
        {
            string functionstr = "double variable = 10.0;\nList<double> variable = new List<double>();";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a bool variable.
        /// </summary>
        public ICommand AddBoolVariableCommand => new SyncCommand(sender =>
        {
            string functionstr = "bool variable = false;\nList<bool> variable = new List<bool>();";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a string variable.
        /// </summary>
        public ICommand AddStringVariableCommand => new SyncCommand(sender =>
           {
               string functionstr = "string variable = string.Empty;\nList<string> variable = new List<string>();";
               InsertContent(functionstr);
           });
        /// <summary>
        /// The command to add a bit variable.
        /// </summary>
        public ICommand AddBitVariableCommand => new SyncCommand(sender =>
        {
            string functionstr = "byte variable = 0;\nList<byte> variable = new List<byte>();";
            InsertContent(functionstr);
        });
        #endregion

        #region 控制按钮

        public ICommand StartCommand => new SyncCommand(sender =>
        {
            string functionstr = "int result = 0;\r\n// Valid the result.\r\nif (result == 0)\r\n{\r\n    // Set MCU control mode and parameters first.\r\n    Service31 service31 = new Service31();\r\n    service31.Subfunc = Service31.START_ROUTINE;\r\n\r\n    // Start the motor.\r\n    service31.Id = 0x0201;\r\n    service31.BuildPayload = null;\r\n    Pdu? repsonse =_uds?.Request(service31.BuildRequest();\r\n    if (repsonse != null)\r\n    {\r\n        result = service31.ParseResponse(repsonse);\r\n    }\r\n}\r\n";
            InsertContent(functionstr);
        });
        public ICommand StopCommand => new SyncCommand(sender =>
        {
            string functionstr = "int result = 0;\r\nService31 service31 = new Service31();\r\nservice31.Subfunc = Service31.STOP_ROUTINE;\r\nservice31.Id = 0x0201;\r\nPdu repsonse = await _uds.Request(service31.BuildRequest());\r\nif (repsonse != null)\r\n{\r\n    result = service31.ParseResponse(repsonse);\r\n}";
            InsertContent(functionstr);
        });

        public ICommand ResetCommand => new SyncCommand(sender =>
        {
            string functionstr = "Service11 service11 = new Service11();\r\nservice11.Subfunc = Service11.HARD_RESET;\r\nservice11.SuppressPositiveResponse = true;\r\nif (_uds != null)\r\n{\r\n    await (_uds.Request(service11.BuildRequest()));\r\n}";
            InsertContent(functionstr);
        });
        public ICommand ExecuteRampCommand => new SyncCommand(sender =>
        {
            string functionstr = "var id = 0x203;// RID_SPEED_RAMP 0x203  RID_TORQUE_RAMP  0x204  RID_POS_RAMP 206\r\nvar speed = 500;\r\nInt16 targetSpeed = (Int16)(speed * 100 / 60);\r\nvar Duration = 700;\r\nawait RampCommandAsync(id, targetSpeed, Duration);\r\n\r\n//var id = 0x204;\r\n//var Torque = 2;\r\n//var Duration = 700;\r\n//var TargetTorque =  Torque/(3.3 / (65536 *  0.662 * 0.00183))\r\n//await RampCommandAsync(id, TargetTorque, Duration);\r\n\r\n//var id = 0x206;\r\n//var Position = 40.0f;\r\n//var PosDuration = 2;\r\n//byte[] bytes = BitConverter.GetBytes(Position);\r\n//Array.Reverse(bytes);\r\n//var TargetPosition =  bytes;\r\n//await RampCommandAsync(id, TargetPosition, PosDuration);";
            InsertContent(functionstr);
        });


        #endregion

        #region 服务按钮
        /// <summary>
        /// The command to add a Service10.
        /// </summary>
        public ICommand Service10Command => new SyncCommand(sender =>
        {
            string functionstr = "Service10 service10 = new Service10();\r\nservice10.Subfunc = Service10.EXTENDED_DIAG_SESSION; // DEFAULT_SESSION = 0x01,PROGRAMMING_SESSION = 0x02,EXTENDED_DIAG_SESSION = 0x03\r\nvar request = service10.BuildRequest();\r\nvar response = await _uds.Request(request);\r\nif (response == null || (result = service10.ParseResponse(response)) != 0)\r\n{\r\n    //错误处理\r\n}";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service11.
        /// </summary>
        public ICommand Service11Command => new SyncCommand(sender =>
        {
            string functionstr = "Service11 service11 = new Service11();\r\nservice11.Subfunc = Service11.HARD_RESET;\r\nservice11.SuppressPositiveResponse = true;\r\nif (_uds != null)\r\n{\r\n    await (_uds.Request(service11.BuildRequest()));\r\n}";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service14.
        /// </summary>
        public ICommand Service14Command => new SyncCommand(sender =>
        {
            string functionstr = "";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service22.
        /// </summary>
        public ICommand Service22Command => new SyncCommand(sender =>
        {
            string functionstr = "Service22 service22 = new Service22();\r\nservice22.Id = \"读取ID\";\r\nservice22.ParsePayload = w =>\r\n{\r\n    //自定义解析方法\r\n    return 0;\r\n};\r\nPdu? pdu = await _uds.Request(service22.BuildRequest());\r\nif (pdu != null) { service22.ParseResponse(pdu); }";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service27.
        /// </summary>
        public ICommand Service27Command => new SyncCommand(sender =>
        {
            string functionstr = "Pdu request;\r\nPdu? response;\r\n// Try to request a new seed.\r\nService27 service27 = new Service27();\r\nservice27.Subfunc = 0x01;\r\nrequest = service27.BuildRequest();\r\nresponse = await _uds.Request(request);\r\nif (response == null || (service27.ParseResponse(response)) != 0 || service27.Seed == null)\r\n{\r\n   \r\n    //错误处理\r\n}\r\nservice27.Key = UdsSecurityAccess.GenerateKey(service27.Seed, 0);\r\nservice27.Subfunc = 0x02;\r\nrequest = service27.BuildRequest();\r\nresponse = await _uds.Request(request);\r\nif (response == null || (result = service27.ParseResponse(response)) != 0)\r\n{\r\n    //错误处理\r\n}";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service2a.
        /// </summary>
        public ICommand Service2aCommand => new SyncCommand(sender =>
        {
            string functionstr = "const UInt16 DYNAMIC_DID = 0xF2E3;\r\nService2a service2a = new Service2a();\r\nservice2a.Mode = Service2a.FAST_RATE;//SLOW_RATE = 1,MEDIUM_RATE = 2,FAST_RATE = 3,STOP = 4\r\nservice2a.Ids = new byte[] { (byte)(DYNAMIC_DID & 0xFF) };\r\nPdu pdu = await (_uds?.Request(service2a.BuildRequest()) ?? Task.FromResult(default(Pdu)));\r\nif (pdu != null)\r\n{\r\n    var = result = service2a.ParseResponse(pdu);\r\n    if (0 != result)\r\n    {\r\n        //失败处理\r\n    }\r\n}";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service2c.
        /// </summary>
        public ICommand Service2cCommand => new SyncCommand(sender =>
        {
            string functionstr = "UInt16 DYNAMIC_DID = 0xF2E3;\r\nint result = -1;\r\nService2c service2c = new Service2c();\r\nservice2c.Id = DYNAMIC_DID;\r\nservice2c.Subfunc = Service2c.CLEAR_DEFINITION;\r\n\r\nservice2c.SourceDataIds = new List<SourceDataId>() { new SourceDataId() { Id = DYNAMIC_DID } };\r\nPdu? pdu = await _uds?.Request(service2c.BuildRequest());\r\nif (pdu != null)\r\n{\r\n    result = service2c.ParseResponse(pdu);\r\n}\r\nif (result != 0 || pdu == null)\r\n{\r\n        //错误处理\r\n}";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service2c.
        /// </summary>
        public ICommand Service2eCommand => new SyncCommand(sender =>
        {
            string functionstr = "Service2e service2e = new Service2e();\r\nservice2e.Id = \"写入ID\";\r\nservice2e.BuildPayload = writer =>\r\n{\r\n    if (Model != null)\r\n    {\r\n        //writer.Write(Service2e.Swap16(\"无符号数据\");\r\n        //writer.Write(Service2e.SwapS16(\"符号数据\");\r\n        //writer.Write(Service2e.Swap32(\"无符号数据\");\r\n        //writer.Write(Service2e.SwapS32(\"符号数据\");\r\n        \r\n\r\n    return 0;\r\n};\r\nawait _uds.Request(service2e.BuildRequest());";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service2f.
        /// </summary>
        public ICommand Service2fCommand => new SyncCommand(sender =>
        {
            string functionstr = "int result = -1;\r\nService2f service2f = new Service2f();\r\nservice2f.Id = \"id\";\r\nservice2f.Ctrl_type = Service2f.RETURN_CONTROL_TO_ECU;\r\nservice2f.BuildPayload = writer =>\r\n{\r\n    return 0;\r\n};\r\n\r\nvar response = await _uds.Request(service2f.BuildRequest());\r\nif (response == null || service2f.ParseResponse(response) != 0)\r\n{\r\n    //错误处理\r\n}\r\n";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service31.
        /// </summary>
        public ICommand Service31Command => new SyncCommand(sender =>
        {
            string functionstr = "int result = 0;\r\nService31 service31 = new Service31();\r\nservice31.Subfunc = Service31.STOP_ROUTINE;\r\nservice31.Id = RID_START_STOP_MOTOR;\r\nPdu? repsonse = await _uds.Request(service31.BuildRequest());\r\nif (repsonse != null)\r\n{\r\n    result = service31.ParseResponse(repsonse);\r\n    if(result != 0)\r\n    {\r\n        //错误处理\r\n    }\r\n}";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service34.
        /// </summary>
        public ICommand Service34Command => new SyncCommand(sender =>
        {
            string functionstr = "  Service34 service34 = new Service34();\r\n  service34.Addr = \"App起始地址\";\r\n  service34.Length = (UInt32)\"APP文件流长度\";\r\n  var request = service34.BuildRequest();\r\n  var response = await _uds.Request(request);\r\n  if (response == null || (result = service34.ParseResponse(response)) != 0)\r\n  {\r\n      \r\n      //错误处理\r\n  }";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service36.
        /// </summary>
        public ICommand Service36Command => new SyncCommand(sender =>
        {
            string functionstr = "Service36 service36 = new Service36();\r\nservice36.BlockLength = \"发送长度\";\r\n\r\nservice36.BuildPayload = w =>\r\n{\r\n\t//写入数据\r\n    //w.Write(service36.BlockNum);\r\n    //w.Write(buffer, 0, length);\r\n     service36.BlockNum++;\r\n     return 0;\r\n};\r\nrequest = service36.BuildRequest();\r\nresponse = await _uds.Request(request);\r\nif (response == null || (result = service36.ParseResponse(response)) != 0)\r\n{\r\n    //错误处理\r\n}";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service37.
        /// </summary>
        public ICommand Service37Command => new SyncCommand(sender =>
        {
            string functionstr = " Service37 service37 = new Service37();\r\n request = service37.BuildRequest();\r\n response = await _uds.Request(request);\r\n if (response == null || (result = service37.ParseResponse(response)) != 0)\r\n {\r\n     //错误处理\r\n }";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service3e.
        /// </summary>
        public ICommand Service3eCommand => new SyncCommand(sender =>
        {
            string functionstr = "Service3e service3e = new Service3e();\r\nservice3e.SubFunction = service3e.SUPPRESS_RESPONSE;\r\nPdu? pdu =service3e.BuildRequest();\r\nawait _udsService.Request(pdu);";
            InsertContent(functionstr);
        });
        /// <summary>
        /// The command to add a Service87.
        /// </summary>
        public ICommand Service87Command => new SyncCommand(sender =>
        {
            string functionstr = "Service87 service87 = new Service87();\r\nservice87.Subfunc = Service87.REQUEST;\r\nbyte[] reqData = new byte[4];\r\nreqData[0] = 0x01; //0x01 xa 0x02 周立功\r\nreqData[1] = 0x00;// can  0  canfd  1 \r\nreqData[2] =0xff;// 9600 0x00 115200 0x03 921600 0x04 other 0xff \r\nreqData[3] = 0xff;// 1000000 0x20 2000000 0x21 other 0xff \r\nservice87.ReqData = reqData;\r\nPdu request = service87.BuildRequest();\r\nPdu? response = await _udsService.Request(request);\r\nif (response == null || (result = service87.ParseResponse(response)) != 0)\r\n{\r\n    //错误处理\r\n}\r\nelse\r\n{\r\n    service87.Subfunc = (Service87.EXECUTE | 0x80);\r\n    request = service87.BuildRequest();\r\n    response = await _udsService.Request(request);\r\n}";
            InsertContent(functionstr);
        });

        #endregion
    }
}
