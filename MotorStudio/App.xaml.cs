using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MotorStudio.Services;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.SystemConsole.Themes;
using Sumarte.Adapters.ViewModels;
using Sumarte.MotorStudio.Services;
using Sumarte.MotorStudio.ViewModels;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;

namespace Sumarte.MotorStudio;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetDllDirectory(string lpPathName);
    /// <summary>
    /// The host which used to implement the dependency injection.
    /// </summary>
    private readonly IHost _host;

    public static Serilog.ILogger? specialLogger;

    public static bool isStore = false;

    public static int AdapterModel = -1;
    public static bool isPause = false;
    public static bool isAnalysis = true;


    /// <summary>
    /// The default constructor for the motor studio application.
    /// </summary>
    public App()
    {
        if (Environment.Is64BitProcess)
        {
            SetDllDirectory(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) + @"\Lib\x64");
        }
        else
        {
            SetDllDirectory(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) + @"\Lib\x86");
        }
        _host = Host.CreateDefaultBuilder()
            .ConfigureServices((hostContext, services) =>
            {
                // Register the default root view model.
                services.AddSingleton<MotorStudioViewModel>();
                services.AddSingleton<OfflineViewModel>();
                services.AddSingleton<MonitorViewModel>();
                services.AddSingleton<MotorViewModel>();
                services.AddSingleton<SettingsViewModel>();
                services.AddSingleton<McuViewModel>();
                services.AddSingleton<PidViewModel>();
                services.AddSingleton<FirmwareViewModel>();
                services.AddSingleton<ToolViewModel>();
                services.AddSingleton<UartViewModel>();
                services.AddSingleton<XaViewModel>();
                services.AddSingleton<ZlgViewModel>();
                services.AddSingleton<BluetoothViewModel>();
                services.AddSingleton<TorqueViewModel>();
                services.AddSingleton<ScriptExecutionViewModel>();

                // Register the UDS service
                services.AddSingleton<UdsService>();
                services.AddSingleton<AutoReportService>();
                services.AddSingleton<DynService>();
                services.AddSingleton<ModbusService>();

                // Register the main window and intialilze its data context.
                services.AddSingleton(services => new MainWindow
                {
                    DataContext = services.GetRequiredService<MotorStudioViewModel>()
                });
            })
            .Build();
    }

    /// <summary>
    /// The method will be called by framework to initialize the application.
    /// </summary>
    /// <param name="e"></param>
    protected override void OnStartup(StartupEventArgs e)
    {
        // 0. 先用完全限定名读语言，必须在任何窗口创建之前
        var lang = Sumarte.MotorStudio.Properties.Settings.Default.Language;
        if (!string.IsNullOrEmpty(lang))
        {
            try
            {
                var culture = CultureInfo.GetCultureInfo(lang);
                CultureInfo.DefaultThreadCurrentCulture = culture;
                CultureInfo.DefaultThreadCurrentUICulture = culture;
                Thread.CurrentThread.CurrentCulture = culture;
                Thread.CurrentThread.CurrentUICulture = culture;
            }
            catch (CultureNotFoundException)
            {
                // 保存的语言已失效，回退系统默认
            }
        }

        MainWindow = _host.Services.GetRequiredService<MainWindow>();
        MainWindow.Show();




        string appName = "UpgradeTool";  

        // 获取 LocalApplicationData 路径并构建日志目录
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string logsDirectory = Path.Combine(localAppData, appName, "logs");

        // 确保日志目录存在（Serilog 不会自动创建）
        Directory.CreateDirectory(logsDirectory);

        // 主日志文件路径（每日滚动）
        string mainLogPath = Path.Combine(logsDirectory, "log-.txt");

        // 特殊日志文件路径（每小时滚动）
        string generalLogPath = Path.Combine(logsDirectory, "Data-.txt");

        // Initialize the logger.
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
            .Enrich.FromLogContext()
            .Enrich.WithProcessId()
            .Enrich.WithThreadId()
            .WriteTo.File(
                path: mainLogPath,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{ProcessId}] [{ThreadId}] {Message:lj}{NewLine}{Exception}",
                rollingInterval: RollingInterval.Day,
                flushToDiskInterval: TimeSpan.FromSeconds(1),
                retainedFileCountLimit: 31)
            .WriteTo.Console(
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{ProcessId}] [{ThreadId}] {Message:lj}{NewLine}{Exception}",
                theme: AnsiConsoleTheme.Code)  // 可选：使用代码主题以提升可读性
            .CreateLogger();
        specialLogger = new LoggerConfiguration()
             .WriteTo.Async(async => async.File(
                    path: generalLogPath,
                    outputTemplate: "{Message:lj}",
                    rollingInterval: RollingInterval.Hour,
                    retainedFileCountLimit: 31,
                    buffered: true, // 启用缓冲
                    flushToDiskInterval: TimeSpan.FromSeconds(10), // 每10秒刷新缓冲区
                    fileSizeLimitBytes: 1_000_000_000 // 限制单个文件大小为 10MB
                ))
             .CreateLogger();
        try
        {
            Log.Information("Application starting...");
            base.OnStartup(e);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application startup failed");
            Shutdown(1);
        }

        // Set the main windows and show it.

        base.OnStartup(e);
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="e"></param>
    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("Application shutting down...");
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}

