using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Sumarte.MotorStudio;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private const int RShuntTriggerCount = 5;
    private const double RShuntTriggerWindowMilliseconds = 2000;
    private int _ctrlPressCount;
    private DispatcherTimer? _ctrlPressTimer;

    public MainWindow()
    {
        InitializeComponent();
        var helper = Resources["Helper_WindowTitle"] as TextBlock;
        if (helper != null)
        {
            this.Title = helper.Text;
        }

        KeyDown += MainWindow_KeyDown;
    }

    private void MainWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.LeftCtrl && e.Key != Key.RightCtrl)
        {
            return;
        }

        _ctrlPressCount++;
        RestartCtrlPressTimer();

        if (_ctrlPressCount < RShuntTriggerCount)
        {
            return;
        }

        _ctrlPressCount = 0;
        _ctrlPressTimer?.Stop();

        if (DataContext is ViewModels.MotorStudioViewModel viewModel)
        {
            viewModel.ShowRShunt = !viewModel.ShowRShunt;
        }
    }

    private void RestartCtrlPressTimer()
    {
        _ctrlPressTimer?.Stop();
        _ctrlPressTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(RShuntTriggerWindowMilliseconds)
        };
        _ctrlPressTimer.Tick += (s, e) =>
        {
            _ctrlPressCount = 0;
            _ctrlPressTimer?.Stop();
        };
        _ctrlPressTimer.Start();
    }

    private void PidView_Loaded(object sender, RoutedEventArgs e)
    {

    }
}
