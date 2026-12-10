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

    /// <summary>
    /// 连接失败后的自动重连：固定 2 秒一次，每次都用输入框里当前这个已校验的 MAC。
    /// 输入被改成不合法 / 清空 / 连接成功 / 升级完成时立即停止。
    /// </summary>
    private readonly DispatcherTimer _retryTimer = new() { Interval = TimeSpan.FromSeconds(2) };

    /// <summary>
    /// 本次失败已经重试了几次，仅用于提示文案。
    /// </summary>
    private int _retryAttempt;

    /// <summary>
    /// 连续失败到这个次数就停下来，改由红条提示人工处理；
    /// 否则设备不在 APP 模式时，2 秒一次的重连会一直刷（现场已经刷到第 42 次）。
    /// </summary>
    private const int MaxRetryAttempts = 10;

    public MainWindow()
    {
        InitializeComponent();

        _scanDebounce.Tick += ScanDebounce_Tick;
        _retryTimer.Tick += RetryTimer_Tick;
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

            // 蓝牙被动断开时停掉自动重连（回调在后台线程，切回 UI 线程操作定时器）
            vm.ScannerAutoRetryStopRequested += () =>
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    StopRetry();
                    RestoreScannerFocus();
                }), DispatcherPriority.Normal);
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
        // 输入一变，之前那次失败的重连循环就作废，重新按新内容去抖
        StopRetry();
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
    /// 校验通过后立即发起连接，连接成功后清空输入框等待下一次扫码；
    /// 连接失败则进入每 2 秒一次的自动重连。
    /// </summary>
    private async Task TryConnectAsync()
    {
        if (DataContext is not MotorStudioViewModel vm) return;

        var mac = BluetoothViewModel.NormalizeMac(vm.ScannerMacText);
        if (mac == null)
        {
            // 输入不合法（位数不对 / 含非法字符 / 已清空）：不连接，也不再自动重连
            bool wasRetrying = _retryTimer.IsEnabled;
            StopRetry();
            if (wasRetrying)
            {
                vm.ShowScannerNotice("已停止自动重连：输入框里的 MAC 校验未通过，请重新扫码", MotorStudioViewModel.ScannerNoticeKind.Error);
            }
            return;
        }

        bool connected = await vm.ConnectByScannerMacAsync(mac);
        if (connected)
        {
            StopRetry();
            vm.ScannerMacText = string.Empty;
            ScannerMacBox.Focus();
        }
        else
        {
            _retryAttempt = 0;
            StartRetry();
            // 连接尝试期间输入框会被临时禁用，焦点会丢，这里还回去，方便直接重扫/改数字
            RestoreScannerFocus();
        }
    }

    private void RestoreScannerFocus()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (ScannerMacBox.IsEnabled)
            {
                ScannerMacBox.Focus();
                ScannerMacBox.CaretIndex = ScannerMacBox.Text?.Length ?? 0;
            }
        }), DispatcherPriority.Input);
    }

    private void StartRetry()
    {
        if (!_retryTimer.IsEnabled)
        {
            _retryTimer.Start();
        }
    }

    private void StopRetry()
    {
        _retryTimer.Stop();
        _retryAttempt = 0;
    }

    /// <summary>
    /// 每 2 秒用输入框里当前的 MAC 再连一次；校验不过就停下来不再打扰。
    /// </summary>
    private async void RetryTimer_Tick(object? sender, EventArgs e)
    {
        if (DataContext is not MotorStudioViewModel vm)
        {
            StopRetry();
            return;
        }

        var mac = BluetoothViewModel.NormalizeMac(vm.ScannerMacText);
        if (mac == null)
        {
            StopRetry();
            vm.ShowScannerNotice("已停止自动重连：输入框里的 MAC 校验未通过，请重新扫码", MotorStudioViewModel.ScannerNoticeKind.Error);
            return;
        }

        if (_retryAttempt >= MaxRetryAttempts)
        {
            StopRetry();
            vm.ShowScannerNotice($"已停止自动重连：连续 {MaxRetryAttempts} 次连接失败，请检查设备电源与蓝牙状态后重新扫码", MotorStudioViewModel.ScannerNoticeKind.Error);
            RestoreScannerFocus();
            return;
        }

        _retryAttempt++;
        bool connected = await vm.ConnectByScannerMacAsync(mac, _retryAttempt);
        if (connected)
        {
            StopRetry();
            vm.ScannerMacText = string.Empty;
            ScannerMacBox.Focus();
        }
        else
        {
            RestoreScannerFocus();
        }
    }
}
