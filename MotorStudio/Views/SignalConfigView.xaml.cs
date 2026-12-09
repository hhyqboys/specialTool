using Sumarte.MotorStudio.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Sumarte.MotorStudio.Views
{
    /// <summary>
    /// SignalConfigView.xaml 的交互逻辑
    /// </summary>
    public partial class SignalConfigView : UserControl
    {
        public SignalConfigView()
        {
            InitializeComponent();
        }
        /// <summary>
        /// 启用拖拽功能
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        public void ListView_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && sender is ListView listView)
            {
                var thumb = e.OriginalSource as Thumb;
                if (thumb != null && thumb.Name == "DragThumb")
                {
                    // 获取源项
                    var sourceItem = FindParent<ListViewItem>(thumb);
                    if (sourceItem?.Content is SignalViewModel sourceModel)
                    {
                        // 启动拖拽
                        var dragData = new DataObject("SignalViewModel", sourceModel);
                        DragDrop.DoDragDrop(sourceItem, dragData, DragDropEffects.Move);
                    }
                }
            }
        }
        /// <summary>
        /// 拖拽进入时的处理
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ListView_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
        /// <summary>
        /// 拖拽结束时的处理
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ListView_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent("SignalViewModel") && sender is ListView listView)
            {
                var sourceModel = e.Data.GetData("SignalViewModel") as SignalViewModel;
                if (sourceModel == null)
                {
                    e.Handled = true;
                    return;
                }

                // 获取鼠标在 ListView 中的相对位置
                Point dropPosition = e.GetPosition(listView);

                // 优先使用 HitTest 命中检测
                HitTestResult hitResult = VisualTreeHelper.HitTest(listView, dropPosition);
                var targetItem = FindParent<ListViewItem>(hitResult?.VisualHit as DependencyObject);
                int targetIndex = -1;

                if (targetItem != null)
                {
                    // 直接从容器获取索引（0-based）
                    targetIndex = listView.ItemContainerGenerator.IndexFromContainer(targetItem);
                }
                else
                {
                    // Fallback：校正滚动偏移后的坐标遍历
                    var scrollViewer = FindScrollViewer(listView);
                    double scrollOffset = scrollViewer?.VerticalOffset ?? 0;
                    double adjustedY = dropPosition.Y + scrollOffset;

                    var generator = listView.ItemContainerGenerator;
                    double cumulativeHeight = 0;  // 累积高度，用于行间隙判断
                    for (int i = 0; i < generator.Items.Count; i++)
                    {
                        var container = generator.ContainerFromIndex(i) as ListViewItem;
                        if (container != null)
                        {
                            double itemHeight = container.ActualHeight;
                            if (adjustedY >= cumulativeHeight && adjustedY < cumulativeHeight + itemHeight)
                            {
                                targetIndex = i;
                                break;
                            }
                            cumulativeHeight += itemHeight;
                        }
                    }

                    // 未命中：默认末尾（若 adjustedY > 总高度）
                    if (targetIndex < 0)
                    {
                        targetIndex = generator.Items.Count;
                    }
                }

                // 执行移动（targetIndex 为 0-based，若 ViewModel 需 1-based，则 +1）
                if (listView.DataContext is MonitorViewModel viewModel && targetIndex >= 0)
                {
                    // 根据 ViewModel 需求调整：若为 1-based，targetIndex++;
                    viewModel.MoveSignalItem(sourceModel, targetIndex);
                }

                e.Handled = true;
            }
        }

        /// <summary>
        /// 辅助方法：查找 ListView 的 ScrollViewer（递归遍历视觉树）
        /// </summary>
        private ScrollViewer FindScrollViewer(DependencyObject parent)
        {
            if (parent == null) return null;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is ScrollViewer scrollViewer)
                {
                    return scrollViewer;
                }
                var found = FindScrollViewer(child);
                if (found != null) return found;
            }
            return null;
        }
        /// <summary>
        /// 查找父级元素
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="child"></param>
        /// <returns></returns>
        private static T FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            var parent = VisualTreeHelper.GetParent(child);
            while (parent != null && !(parent is T))
            {
                parent = VisualTreeHelper.GetParent(parent);
            }
            return parent as T;
        }
        /// <summary>
        /// 拖动时改变鼠标光标
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void Thumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            // 可添加视觉效果，如高亮
        }
    }
}
