using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Sumarte.Mvvm.Controls
{
    public enum OperationType
    {
        AddSubtract,
        MultiplyDivide
    }

    public partial class Spinner : UserControl
    {
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(double), typeof(Spinner),
                new PropertyMetadata(0.0));

        public static readonly DependencyProperty StepProperty =
            DependencyProperty.Register("Step", typeof(double), typeof(Spinner),
                new PropertyMetadata(1.0));

        public static readonly DependencyProperty FmtProperty =
            DependencyProperty.Register("Format", typeof(int), typeof(Spinner),
                new PropertyMetadata(1, OnFormatChanged));

        public static readonly DependencyProperty WProperty =
            DependencyProperty.Register("Wide", typeof(int), typeof(Spinner),
                new PropertyMetadata(1));
        public static readonly DependencyProperty StringFormatProperty =
            DependencyProperty.Register("StringFormat", typeof(string), typeof(Spinner),
                new PropertyMetadata("F1"));

        public static readonly DependencyProperty OperationProperty =
            DependencyProperty.Register("Operation", typeof(OperationType), typeof(Spinner),
                new PropertyMetadata(OperationType.AddSubtract));

        public static readonly DependencyProperty IsReadOnlyProperty =
        DependencyProperty.Register("IsReadOnly", typeof(bool), typeof(Spinner),
            new PropertyMetadata(false, OnIsReadOnlyChanged));

        public double Value
        {
            get => Math.Round((double)GetValue(ValueProperty), Format);
            set => SetValue(ValueProperty, Math.Round(value, Format));
        }

        public double Step
        {
            get => (double)GetValue(StepProperty);
            set => SetValue(StepProperty, value);
        }

        public int Format
        {
            get => (int)GetValue(FmtProperty);
            set => SetValue(FmtProperty, value);
        }

        public int Wide
        {
            get => (int)GetValue(WProperty);
            set => SetValue(WProperty, value);
        }
        public string StringFormat
        {
            get => (string)GetValue(StringFormatProperty);
            set => SetValue(StringFormatProperty, value);
        }

        public OperationType Operation
        {
            get => (OperationType)GetValue(OperationProperty);
            set => SetValue(OperationProperty, value);
        }

        public bool IsReadOnly
        {
            get => (bool)GetValue(IsReadOnlyProperty);
            set => SetValue(IsReadOnlyProperty, value);
        }

        public Spinner()
        {
            InitializeComponent();
            UpdateTextBoxBinding();
        }

        private void UpdateTextBoxBinding()
        {
            var binding = txtValue.GetBindingExpression(TextBox.TextProperty)?.ParentBinding;
            if (binding != null)
            {
                Binding newBinding = new Binding
                {
                    Path = binding.Path,
                    ElementName = "RootControl",
                    Mode = binding.Mode,
                    StringFormat = StringFormat, 
                };
                txtValue.SetBinding(TextBox.TextProperty, newBinding);
                }
        }

        private static void OnFormatChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var spinner = (Spinner)d;
            int newFormat = (int)e.NewValue;

            spinner.StringFormat = newFormat >= 0 ? $"F{newFormat}" : "F0";

            spinner.UpdateTextBoxBinding();
        }

        private static void OnIsReadOnlyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var spinner = (Spinner)d;
            spinner.UpdateTextBoxBinding();
        }

        private void OnUpClicked(object sender, RoutedEventArgs e)
        {
            if (Operation == OperationType.AddSubtract)
            {
                Value += Step;
            }
            else if (Operation == OperationType.MultiplyDivide)
            {
                if (Value == 0.0)
                {
                    Value = 1;
                }
                else
                {
                    Value *= Step;
                }
            }
        }

        private void OnDownClicked(object sender, RoutedEventArgs e)
        {
            if (Operation == OperationType.AddSubtract)
            {
                Value -= Step;
            }
            else if (Operation == OperationType.MultiplyDivide)
            {
                if (Step != 0)
                {
                    Value /= Step;
                }
            }
        }
    }
}