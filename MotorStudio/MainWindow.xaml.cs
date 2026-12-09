using Sumarte.Adapters.ViewModels;
using Sumarte.MotorStudio.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Sumarte.MotorStudio;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>
    /// 扫码枪输入去抖：扫码枪一般整串一次性输入，随后回车间；
    /// 这里再用 300ms 去抖兜住“没有回车后缀”的扫码枪。
    /// </summary>
    private readonly DispatcherTimer _scanDebounce = new() { Interval = TimeSpan.FromMilliseconds(300) };

    public MainWindow()
    {
        InitializeComponent();

        _scanDebounce.Tick += ScanDebounce_Tick;
        Loaded += MainWindow_Loaded;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // 顶部已不再提供车型选择：默认加载第一个可用车型配置，
        // 保证固件升级模块有可用的协议栈 / 数据链路配置。
        if (DataContext is MotorStudioViewModel vm)
        {
            vm.EnsureDefaultCarModel();

            // 升级成功时 ViewModel 会清空 MAC 并发起该请求，把焦点交回输入框，直接可以扫下一台
            vm.ScannerInputRefocusRequested += OnScannerInputRefocusRequested;
        }

        ScannerMacBox.Focus();
    }

    private void OnScannerInputRefocusRequested()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            ScannerMacBox.Focus();
            ScannerMacBox.CaretIndex = ScannerMacBox.Text?.Length ?? 0;
        }), DispatcherPriority.Input);
    }

    private void ScannerMac_TextChanged(object sender, TextChangedEventArgs e)
    {
        _scanDebounce.Stop();
        _scanDebounce.Start();
    }

    private async void ScanDebounce_Tick(object? sender, EventArgs e)
    {
        _scanDebounce.Stop();
        await TryConnectAsync();
    }

    private async void ScannerMac_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            e.Handled = true;
            _scanDebounce.Stop();
            await TryConnectAsync();
        }
    }

    /// <summary>
    /// 校验输入框内容：必须是 12 位十六进制（扫码枪输出通常不带冒号）。
    /// 校验通过后立即发起连接，连接成功后清空输入框等待下一次扫码。
    /// </summary>
    private async Task TryConnectAsync()
    {
        if (DataContext is not MotorStudioViewModel vm) return;

        var mac = BluetoothViewModel.NormalizeMac(vm.ScannerMacText);
        if (mac == null) return;

        bool connected = await vm.ConnectByScannerMacAsync(mac);
        if (connected)
        {
            vm.ScannerMacText = string.Empty;
            ScannerMacBox.Focus();
        }
    }
}
