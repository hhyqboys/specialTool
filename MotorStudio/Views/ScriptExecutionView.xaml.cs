using Sumarte.MotorStudio.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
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

namespace Sumarte.MotorStudio.Views
{
    /// <summary>
    /// ScriptExecutionView.xaml 的交互逻辑
    /// </summary>
    public partial class ScriptExecutionView : UserControl
    {
        public ScriptExecutionView()
        {
            InitializeComponent();

            this.Loaded += ScriptExecutionView_Loaded;
            this.Unloaded += ScriptExecutionView_Unloaded;
        }

        private void Caret_PositionChanged(object? sender, EventArgs e)
        {
            if (PART_TextEditor == null) return;

            UpdateCaretPositionDisplay();

        }
        private void UpdateCaretPositionDisplay()
        {
            if (PART_TextEditor == null || PART_TextEditor.Document == null)
            {
                txtCaretPosition.Text = "行: —  列: —  偏移: —";
                return;
            }

            int offset = PART_TextEditor.CaretOffset;
            int line = PART_TextEditor.TextArea.Caret.Line;     // 从 1 开始
            int column = PART_TextEditor.TextArea.Caret.Column;   // 从 1 开始（逻辑列）

            if(DataContext is ScriptExecutionViewModel viewModel)
            {
                viewModel.offset = offset;
            }

            // 可选：使用 VisualColumn（处理 Tab、全角字符更准确）
            // int visualColumn = PART_TextEditor.TextArea.Caret.Position.VisualColumn;

            txtCaretPosition.Text = $"行: {line,4}  列: {column,4}  偏移: {offset,6}";

            // 可选：显示文档总信息
            int totalLines = PART_TextEditor.Document.LineCount;
            int totalLength = PART_TextEditor.Document.TextLength;
            int lineCount = PART_TextEditor.Document.LineCount;
            // 计算所有换行符占用的字符数
            int newlineCharCount = 0;
            for (int i = 1; i <= lineCount; i++)
            {
                var _line = PART_TextEditor.Document.GetLineByNumber(i);
                // 每行结束后的换行符长度（最后一行为 0）
                if (i < lineCount)
                {
                    newlineCharCount += _line.DelimiterLength;   // 通常为 1 或 2
                }
            }
            int visibleCharCount = totalLength - newlineCharCount;
            txtDocumentInfo.Text = $"总行: {lineCount,4}   " +
                           $"总字符: {totalLength,6}（含换行符）   " +
                           $"可见字符: {visibleCharCount,6}";
        }

        private void ScriptExecutionView_Loaded(object sender, RoutedEventArgs e)
        {
            // 可选：控件加载完成后订阅光标事件
            if (PART_TextEditor != null)
            {
                PART_TextEditor.TextArea.Caret.PositionChanged += Caret_PositionChanged;
                // 初始显示一次
                UpdateCaretPositionDisplay();
                // 可选：文档改变时也更新（例如总行数）
                PART_TextEditor.Document.Changed += (s, args) => UpdateCaretPositionDisplay();
            }
        }

        private void ScriptExecutionView_Unloaded(object sender, RoutedEventArgs e)
        {
            // 清理逻辑在这里执行
            if (PART_TextEditor != null)
            {
                PART_TextEditor.TextArea.Caret.PositionChanged -= Caret_PositionChanged;
                if (PART_TextEditor.Document != null)
                {
                    PART_TextEditor.Document.Changed -= (s, args) => UpdateCaretPositionDisplay();
                }
            }
        }

    }
}
