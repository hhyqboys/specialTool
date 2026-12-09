using System;
using System.Collections.Generic;
using System.ComponentModel;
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
    /// Interaction logic for MotorView.xaml
    /// </summary>
    public partial class McuView : UserControl
    {
        public McuView()
        {
            InitializeComponent();
        }

        private void McuLoaded(object sender, RoutedEventArgs e)
        {
            /* Trigger binding update. */
            var dataContext = DataContext;
            DataContext = null;
            DataContext = dataContext;
        }
    }
}
