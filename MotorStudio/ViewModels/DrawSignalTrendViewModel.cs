using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Series;
using OxyPlot.Wpf;
using Serilog;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.Mvvm.Commands;
using Sumarte.Ultilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Documents;
using System.Windows.Input;
using System.Xml.Linq;
using Windows.Graphics.Display;
using Windows.System;

namespace Sumarte.MotorStudio.ViewModels
{
    public class DrawSignalTrendViewModel : ViewModel<DrawSignalTrend>
    {
        private List<DrawSignaViewMolde> _drawFileList = new List<DrawSignaViewMolde>();
        public PlotModel DrawSignalPlotModel { get; set; } = CreatePlotModel("", "", -1000, 1000);
        public List<DrawSignaViewMolde> DrawFileList
        {
            get => _drawFileList;
            set
            {
                _drawFileList = value;
                OnPropertyChanged(nameof(DrawFileList));
            }
        }
        public static List<string?> GetCsvFileNames(string folderPath)
        {
            List<string?> csvFileNames = new List<string?>();

            // 获取所有 .csv 文件的信息，仅取文件名
            csvFileNames = Directory.GetFiles(folderPath, "*.csv", SearchOption.TopDirectoryOnly)
                            .Select(Path.GetFileName)
                            .ToList();

            return csvFileNames;
        }

        public float UpperLimit
        {
            get => _upperLimit;
            set
            {
                _upperLimit = value;
                OnPropertyChanged(nameof(UpperLimit));
            }
        }
        public float LowerLimit
        {
            get => _lowerLimit;
            set
            {
                _lowerLimit = value;
                OnPropertyChanged(nameof(LowerLimit));
            }
        }

        private float _upperLimit = 1000;
        private float _lowerLimit = -1000;
        private double _startTime = 0;
        private bool isStop = false;
        private readonly Dictionary<string, long> _filePositions = new Dictionary<string, long>();

        public void DrawSignalTrend()
        {
            _ = Task.Run(async () =>
            {
                var startTime = HighResolutionTimer.Milliseconds;
                while (!isStop)
                {
                    if (HighResolutionTimer.Milliseconds - startTime > 5000)
                    {
                        startTime = HighResolutionTimer.Milliseconds;
                        if (DrawFileList.Any(item => item.Draw))
                        {
                            var activeItems = DrawFileList.Where(item => item.Draw).ToList();
                            if (activeItems.Any())
                            {
                                foreach (var item in activeItems)
                                {
                                    await UpdateSeriesFromFile(item);
                                }
                                // 仅在有更新时刷新，避免频繁重绘
                                DrawSignalPlotModel.InvalidatePlot(true);
                            }
                        }
                    }
                    await Task.Delay(500);
                }
            });
        }
        private async Task UpdateSeriesFromFile(DrawSignaViewMolde item)
        {
            if (!File.Exists(item.FilePath)) return;

            try
            {
                long lastPosition = _filePositions.TryGetValue(item.FilePath, out var pos) ? pos : 0;

                using (var fs = new FileStream(item.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Length < lastPosition) // 文件被截断（如新的一天新文件）
                    {
                        lastPosition = 0;
                    }

                    if (fs.Length == lastPosition) return; // 无新数据

                    fs.Seek(lastPosition, SeekOrigin.Begin);
                    using (var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: true))
                    {
                        string? line;
                        var newPoints = new List<DataPoint>();
                        double time = 0;
                        while ((line = await reader.ReadLineAsync()) != null)
                        {
                            if (string.IsNullOrWhiteSpace(line)) continue;

                            var parts = line.Split(',');
                            if (parts.Length >= 2 &&
                                double.TryParse(parts[0], out double timeMs) &&
                                double.TryParse(parts[1], out double value))
                            {
                                if (_startTime == 0) _startTime = timeMs;
                                time = timeMs - _startTime;
                                newPoints.Add(new DataPoint(time , value));
                            }
                        }

                        if (newPoints.Count > 0)
                        {
                            // 批量添加（性能更好）
                            item.lineSeries.Points.AddRange(newPoints);
                        }
                        var xAxis = DrawSignalPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
                        if( xAxis != null)
                        {
                            double currentRange = xAxis.ActualMaximum - xAxis.ActualMinimum;
                            double desiredLabels = 10;  // 希望显示约10个标签
                            xAxis.MajorStep = currentRange / desiredLabels; 
                            xAxis.Zoom(0, time + 100);
                        }
                       
                        // 更新位置
                        _filePositions[item.FilePath] = fs.Position;
                    }
                }
            }
            catch (Exception ex)
            {
                // 记录日志，避免中断循环
                Log.Error(ex, "读取信号日志文件失败: {FilePath}", item.FilePath);
            }
        }
        public void StopDrawing()
        {
            isStop = true;
        }
        public static PlotModel CreatePlotModel(string title, string unit, double min, double max)
        {
            // Create a new plot model with default setting.
            PlotModel plotModel = new PlotModel
            {
                Title = title,
                Background = OxyColors.White,
                TitleFontSize = 12,// Set font Size of the title
                TitleFontWeight = OxyPlot.FontWeights.Normal,// Set font weight of the title
            };

            // Create x axis with default setting.
            LinearAxis x = new LinearAxis
            {
                Position = AxisPosition.Bottom,
                Title = "Times (s)",
                Minimum = -1,

                LabelFormatter = value => (value / 1000.0).ToString("F0"),  // 核心！毫秒 → 秒

                AxislineStyle = LineStyle.Solid,
                AxislineThickness = 1,

                // 主刻度 = 1 秒（内部单位仍是毫秒，所以写 1000）
                MajorStep = 1000,                         // 1 秒
                MajorGridlineStyle = LineStyle.Dot,
                MajorGridlineThickness = 1,
                MajorGridlineColor = OxyColor.FromAColor(80, OxyColors.Gray),

                // 次刻度 = 0.1 秒（即 100 毫秒）
                MinorStep = 100,                          // 0.1 秒
                MinorTickSize = 4,
                MinorGridlineStyle = LineStyle.None,      // 可改成 Dot 如果想要更细的网格

                TickStyle = TickStyle.Inside,
                TicklineColor = OxyColors.Black,

                Angle = 45,  // 或60、90，根据需要调整。45度通常效果最佳
                             // 可选：调整标签与刻度的距离，避免裁剪
                AxisTickToLabelDistance = 5,
            };

            // Create y axis with default setting.
            LinearAxis y = new LinearAxis
            {
                Position = AxisPosition.Left,
                Title = $"{title} ({unit})",
                Minimum = min,
                Maximum = max,
                AxislineStyle = LineStyle.Solid,
                AxislineThickness = 1,
                MajorGridlineStyle = LineStyle.Dot,
                MinorGridlineStyle = LineStyle.None,
                Key = $"{unit}"
            };

            // Add x, y axes.
            plotModel.Axes.Add(x);
            plotModel.Axes.Add(y);

            return plotModel;
        }

        public ICommand ScaleYLimit => new SyncCommand(sender =>
            {
                // 查找 Y 轴（Left）
                var yAxis = DrawSignalPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Left);
                if (yAxis == null)
                    return;

                // 应用新的范围
                yAxis.Zoom(LowerLimit, UpperLimit);

                // 刷新
                DrawSignalPlotModel.InvalidatePlot(true);
            });

        public ICommand ScaleXAxisMagnify => new SyncCommand(sender =>
            {
                var xAxis = DrawSignalPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
                if (xAxis != null)
                {
                    double currentRange = xAxis.ActualMaximum - xAxis.ActualMinimum;
                    double newRange = currentRange * 0.8; // 缩小 20%
                    double center = (xAxis.ActualMinimum + xAxis.ActualMaximum) / 2;
                    xAxis.Zoom(center - newRange / 2, center + newRange / 2);
                    DrawSignalPlotModel.InvalidatePlot(true);
                }
            });

        public ICommand ScaleXAxisReduce => new SyncCommand(sender =>
            {
                var xAxis = DrawSignalPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
                if (xAxis != null)
                {
                    double currentRange = xAxis.ActualMaximum - xAxis.ActualMinimum;
                    double newRange = currentRange * 1.2; // 放大 20%;
                    double center = (xAxis.ActualMinimum + xAxis.ActualMaximum) / 2;
                    xAxis.Zoom(center - newRange / 2, center + newRange / 2);
                    DrawSignalPlotModel.InvalidatePlot(true);
                }
            });

        public ICommand ScaleYAxisMagnify => new SyncCommand(sender =>
            {
                var yAxis = DrawSignalPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
                if (yAxis != null)
                {
                    double currentRange = yAxis.ActualMaximum - yAxis.ActualMinimum;
                    double newRange = currentRange * 0.8; // 缩小 20%;
                    double center = (yAxis.ActualMinimum + yAxis.ActualMaximum) / 2;
                    yAxis.Zoom(center - newRange / 2, center + newRange / 2);
                    DrawSignalPlotModel.InvalidatePlot(true);
                }
            });

        public ICommand ScaleYAxisReduce => new SyncCommand(sender =>
            {
                var yAxis = DrawSignalPlotModel.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
                if (yAxis != null)
                {
                    double currentRange = yAxis.ActualMaximum - yAxis.ActualMinimum;
                    double newRange = currentRange * 1.2; // 放大 20%;
                    double center = (yAxis.ActualMinimum + yAxis.ActualMaximum) / 2;
                    yAxis.Zoom(center - newRange / 2, center + newRange / 2);
                    DrawSignalPlotModel.InvalidatePlot(true);
                }
            });

        public ICommand ResetAllAxes => new SyncCommand(sender =>
            {
                DrawSignalPlotModel.ResetAllAxes();
                DrawSignalPlotModel.InvalidatePlot(true);
            });

        public ICommand DeleteFileCommand => new SyncCommand(sender =>
            {
                
            });
        public DrawSignalTrendViewModel()
        {
            init();
        }

        private void init()
        {
            _startTime = 0;
            DrawFileList.Clear();
            _drawFileList = new List<DrawSignaViewMolde>();
            string appName = "MotorStudio";
            // 获取 LocalApplicationData 路径并构建日志目录
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string exeDirectory = Path.Combine(localAppData, appName, "logs");

            // 确保日志目录存在（Serilog 不会自动创建）
            Directory.CreateDirectory(exeDirectory);
            if (exeDirectory != null)
            {
                string logFolder = exeDirectory;

                var fileNames = GetCsvFileNames(exeDirectory);
                var colors = OxyPalettes.Rainbow(fileNames.Count).Colors.GetEnumerator();

                foreach (var fileName in fileNames)
                {
                    if (fileName == null) continue;
                    var signalName = fileName.Split('-')[0];
                    var time = fileName.Split('-')[2].Split('.')[0];
                    if (string.IsNullOrEmpty(signalName)) continue;

                    var filePath = Path.Combine(logFolder, fileName);

                    // 创建 LineSeries 并配置优化
                    var series = new LineSeries
                    {
                        Title = signalName,
                        Decimator = OxyPlot.Decimator.Decimate,
                        MinimumSegmentLength = 2,
                        StrokeThickness = 1,
                        MarkerType = MarkerType.None,
                        LineStyle = LineStyle.Solid,
                        InterpolationAlgorithm = null,
                    };

                    // 分配不同颜色
                    if (colors.MoveNext())
                        series.Color = colors.Current;

                    // 添加到 PlotModel
                    DrawSignalPlotModel.Series.Add(series);

                    var drawItem = new DrawSignaViewMolde(signalName, filePath, false, time, fileName)
                    {
                        lineSeries = series  // 赋值以便后续使用
                    };

                    // 订阅 Draw 属性变化（可选，用于控制是否更新）
                    drawItem.PropertyChanged += (s, e) =>
                    {
                        if (e.PropertyName == nameof(DrawSignaViewMolde.Draw))
                        {
                            series.IsVisible = drawItem.Draw;
                            DrawSignalPlotModel.InvalidatePlot(false);
                        }
                    };
                    // 订阅 Draw 属性变化（可选，用于控制是否更新）
                    drawItem.OnDeleteFileReceived += (s) =>
                    {
                        _ = Task.Run(() =>
                        {
                            var startTime = HighResolutionTimer.Milliseconds;
                            do
                            {
                                // 检查文件是否存在
                                if (!File.Exists(s))
                                {
                                    break;
                                }

                                try
                                {
                                    File.Delete(s);

                                }
                                catch (UnauthorizedAccessException)
                                {

                                    continue;
                                }
                                catch (IOException)
                                {
                                    continue;
                                }
                                catch (Exception)
                                {
                                    break;
                                }
                            } while (HighResolutionTimer.Milliseconds - startTime < 5_000);

                            init();
                        });

                    };

                    DrawFileList.Add(drawItem);
                }
            }
            if (DrawFileList.Count > 0) DrawSignalTrend();
            OnPropertyChanged(nameof(DrawFileList));
            DrawSignalPlotModel.InvalidatePlot(true); // 初始刷新
        }
    }
}
