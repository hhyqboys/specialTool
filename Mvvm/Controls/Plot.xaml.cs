using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Series;
using Sumarte.MotorStudio.Mvvm;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Sumarte.Mvvm.Controls
{
    /// <summary>
    /// The series information definition.
    /// </summary>
    public class SeriesInfo : INotifyPropertyChanged
    {
        private bool _show = true;

        /// <summary>
        /// The name of the series 
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// The show flag for the series.
        /// </summary>
        public bool Show
        {
            get => _show;
            set
            {
                _show = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// Interaction logic for Plot.xaml
    /// </summary>
    public partial class Plot : UserControl
    {
        /// <summary>
        /// The dependency property: Model
        /// </summary>
        public static readonly DependencyProperty ModelProperty =
            DependencyProperty.Register("Model", typeof(PlotModel), typeof(Plot),
                new PropertyMetadata(null, OnModelChanged));

        /// <summary>
        /// The dependency property: SeriesNames
        /// </summary>
        public static readonly DependencyProperty SeriesProperty =
            DependencyProperty.Register("Series", typeof(IList<SeriesInfo>), typeof(Plot),
                new PropertyMetadata(new List<SeriesInfo>()));

        /// <summary>
        /// The dependency property: SelectedSeries.
        /// </summary>
        public static readonly DependencyProperty SelectedSeriesProperty =
            DependencyProperty.Register("SelectedSerie", typeof(SeriesInfo), typeof(Plot),
                new PropertyMetadata(null, OnSelectedSeriesChanged));

        /// <summary>
        /// The plot model
        /// </summary>
        public PlotModel Model
        {
            get => (PlotModel)GetValue(ModelProperty);
            set => SetValue(ModelProperty, value);
        }

        /// <summary>
        /// The all available series
        /// </summary>
        public IList<SeriesInfo> Series
        {
            get => (IList<SeriesInfo>)GetValue(SeriesProperty);
            set => SetValue(SeriesProperty, value);
        }

        /// <summary>
        /// The selected series.
        /// </summary>
        public SeriesInfo SelectedSerie
        {
            get => (SeriesInfo)GetValue(SelectedSeriesProperty);
            set => SetValue(SelectedSeriesProperty, value);
        }

        /// <summary>
        /// The plot control constructor.
        /// </summary>
        public Plot()
        {
            InitializeComponent();
            if(Model != null)
            {
                Model.TextColor = OxyColors.Black;

            }
        }

        /// <summary>
        /// Reset to default after changing the size of the curve in the legend
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        public void ResetAllAxes(object sender, RoutedEventArgs e)
        {
            if (Model != null)
            {
                //// 保存当前所有系列的可见性状态
                //var originalVisibilities = new Dictionary<Series, bool>();
                //if (Model.Series.Any())
                //{

                //    foreach (var serie in Model.Series)
                //    {
                //        originalVisibilities[serie] = serie.IsVisible;
                //        serie.IsVisible = true; // 临时设置为可见，确保完整展示曲线
                //    }
                //}

                Model.ResetAllAxes();

                //if (Model.Series.Any())
                //{
                //    // 恢复原始可见性
                //    foreach (var kvp in originalVisibilities)
                //    {
                //        kvp.Key.IsVisible = kvp.Value;
                //    }
                //}
                // 刷新图表
                Model.InvalidatePlot(true);
            }
        }
        /// <summary>
        /// Zoom in on the X axis
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        public void ScaleXAxisMagnify(object sender, RoutedEventArgs e)
        {
            if (Model != null)
            {
                var xAxis = Model.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
                if (xAxis != null)
                {
                    double currentRange = xAxis.ActualMaximum - xAxis.ActualMinimum;
                    double newRange = currentRange * 0.8; // 缩小 20%
                    double center = (xAxis.ActualMinimum + xAxis.ActualMaximum) / 2;
                    xAxis.Zoom(center - newRange / 2, center + newRange / 2);
                    Model.InvalidatePlot(true);
                }
            }
        }
        /// <summary>
        /// Zoom out on the Y axis
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        public void ScaleYAxisMagnify(object sender, RoutedEventArgs e)
        {
            if (Model != null)
            {
                var yAxis = Model.Axes.FirstOrDefault(a => a.Position == AxisPosition.Left);
                if (yAxis != null)
                {
                    double currentRange = yAxis.ActualMaximum - yAxis.ActualMinimum;
                    double newRange = currentRange * 0.8; // 缩小 20%
                    double center = (yAxis.ActualMinimum + yAxis.ActualMaximum) / 2;
                    yAxis.Zoom(center - newRange / 2, center + newRange / 2);
                    Model.InvalidatePlot(true);
                }
            }
        }
        /// <summary>
        /// Zoom out on the X axis
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        public void ScaleXAxisReduce(object sender, RoutedEventArgs e)
        {
            if (Model != null)
            {
                var xAxis = Model.Axes.FirstOrDefault(a => a.Position == AxisPosition.Bottom);
                if (xAxis != null)
                {
                    double currentRange = xAxis.ActualMaximum - xAxis.ActualMinimum;
                    double newRange = currentRange * 1.2; // 放大 20%;
                    double center = (xAxis.ActualMinimum + xAxis.ActualMaximum) / 2;
                    xAxis.Zoom(center - newRange / 2, center + newRange / 2);
                    Model.InvalidatePlot(true);
                }
            }
        }
        /// <summary>
        /// Zoom out on the Y axis
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        public void ScaleYAxisReduce(object sender, RoutedEventArgs e)
        {
            if (Model != null)
            {
                var yAxis = Model.Axes.FirstOrDefault(a => a.Position == AxisPosition.Left);
                if (yAxis != null)
                {
                    double currentRange = yAxis.ActualMaximum - yAxis.ActualMinimum;
                    double newRange = currentRange * 1.2; // 放大 20%;
                    double center = (yAxis.ActualMinimum + yAxis.ActualMaximum) / 2;
                    yAxis.Zoom(center - newRange / 2, center + newRange / 2);
                    Model.InvalidatePlot(true);
                }
            }
        }
        /// <summary>
        /// Zoom out on the Y axis Limit
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        public void ScaleYLimit(object sender, RoutedEventArgs e)
        {
            if (Model == null)
                return;

            // 解析上限
            if (!double.TryParse(upperlimit.Text, out double upper))
            {
                MessageBox.Show("上限输入无效，请输入数字");
                return;
            }

            // 解析下限
            if (!double.TryParse(lowerlimit.Text, out double lower))
            {
                MessageBox.Show("下限输入无效，请输入数字");
                return;
            }

            // 判断逻辑：下限必须小于上限
            if (lower >= upper)
            {
                MessageBox.Show("下限必须小于上限");
                return;
            }

            // 查找 Y 轴（Left）
            var yAxis = Model.Axes.FirstOrDefault(a => a.Position == AxisPosition.Left);
            if (yAxis == null)
                return;

            // 应用新的范围
            yAxis.Zoom(lower, upper);

            // 刷新
            Model.InvalidatePlot(true);
        }

        /// <summary>
        /// 
        /// </summary>
        private void UpdateSeriesVisibility()
        {
            if (Model != null)
            {
                foreach (var serie in Model.Series)
                {
                    var seriesInfo = Series.FirstOrDefault(s => s.Name == serie.Title);
                    if (seriesInfo != null)
                    {
                        serie.IsVisible = seriesInfo.Show;
                    }
                }

                Model.InvalidatePlot(true);
            }
        }

        /// <summary>
        /// Call the method to notify that the plot model of the oxyplot has been changed.
        /// </summary>
        /// <param name="d"></param>
        /// <param name="e"></param>
        private static void OnModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (Plot)d;

            if (e.NewValue is PlotModel model)
            {
                // Update series name list
                var series = new List<SeriesInfo>();
                series.AddRange(model.Series.Select(s => new SeriesInfo { Name = s.Title, Show = true }));
                control.Series = series;

                control.Update();
            }
        }

        private void Update()
        {
            foreach (var serie in Series)
            {
                serie.PropertyChanged += OnSeriePropertyChanged;
            }
        }

        private void OnSeriePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SeriesInfo.Show))
            {
                UpdateSeriesVisibility();
            }
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="d"></param>
        /// <param name="e"></param>
        private static void OnSelectedSeriesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (Plot)d;

            //
            control.UpdateSeriesVisibility();
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnZoomInClicked(object sender, RoutedEventArgs e)
        {
            if (Model.DefaultXAxis != null)
            {
                Model.DefaultXAxis.Zoom(
                    Model.DefaultXAxis.ActualMinimum * 0.8,
                    Model.DefaultXAxis.ActualMaximum * 0.8);

                Model.InvalidatePlot(true);
            }
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnZoomOutClicked(object sender, RoutedEventArgs e)
        {
            //Model.DefaultXAxis.Zoom(
            //        Model.DefaultXAxis.ActualMinimum * 1.2,
            //        Model.DefaultXAxis.ActualMaximum * 1.2);

            //Model.InvalidatePlot(true);
        }

        private void OnFit(object sender, RoutedCommand e)
        {
            Model.ResetAllAxes();
            Model.InvalidatePlot(true);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            try
            {
                base.OnRender(drawingContext);
            }
            catch (Exception)
            {
              
            }
        }
    }
}
