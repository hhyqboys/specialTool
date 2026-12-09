using OxyPlot;
using OxyPlot.Series;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.Mvvm.Commands;
using System.Windows.Input;


namespace Sumarte.MotorStudio.ViewModels
{
    public class DrawSignaViewMolde : ViewModel<DrawSignaMolde>
    {


        public String Name
        {
            get => _name;
            set
            {
                _name = value;
                OnPropertyChanged(nameof(Name));
            }
        }
        public bool Draw
        {
            get => _draw;
            set
            {
                _draw = value;
                OnMessageReceived?.Invoke(this);
                OnPropertyChanged(nameof(Draw));
            }
        }
        public string Time
        {
            get => _time;
            set
            {
                _time = value;
                OnPropertyChanged(nameof(Time));
            }
        }
        public string FileName
        {
            get => _fileName;
            set
            {
                _fileName = value;
                OnPropertyChanged(nameof(FileName));
            }
        }
        public LineSeries lineSeries
        {
            get => _lineSeries;
            set
            {
                _lineSeries = value;
            }
        }
        public String FilePath
        {
            get => _filePath;
            set
            {
                _filePath = value;
                OnPropertyChanged(nameof(FilePath));
            }
        }


        public Action<DrawSignaViewMolde> OnMessageReceived;
        public Action<string> OnDeleteFileReceived;
        private String _filePath;
        private string _name = string.Empty;
        private string _time = string.Empty;
        private string _fileName = string.Empty;
        private bool _draw = false;
        private LineSeries _lineSeries = new LineSeries
        {
            Decimator = OxyPlot.Decimator.Decimate,  // 或 Decimator.UseLargestTriangleThreeBuckets()
            MinimumSegmentLength = 2 , 
            StrokeThickness = 1,              // 细线，避免粗线增加像素填充
            MarkerType = MarkerType.None,      // 禁用标记点（最耗性能）
            LineStyle = LineStyle.Solid,       // 避免虚线
            InterpolationAlgorithm = null,     // 禁用平滑插值
        };

        public ICommand DeleteFileCommand => new SyncCommand(sender =>
        {
            OnDeleteFileReceived?.Invoke(FilePath);
        });

        public DrawSignaViewMolde(String name,String filePath, bool draw,string time,string fileName)
        {
            Name = name;
            Draw = draw;
            FilePath = filePath;
            Time = time;
            FileName = fileName;
        }
    }
}
