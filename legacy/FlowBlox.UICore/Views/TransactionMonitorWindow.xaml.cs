using FlowBlox.UICore.ViewModels;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Input;

namespace FlowBlox.UICore.Views
{
    public partial class TransactionMonitorWindow : MetroWindow
    {
        private readonly TransactionMonitorViewModel _viewModel;

        public TransactionMonitorWindow()
        {
            InitializeComponent();
            _viewModel = new TransactionMonitorViewModel(DispatchRefresh);
            DataContext = _viewModel;
            Closed += (_, _) => _viewModel.Dispose();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e) => Close();

        private void DispatchRefresh(Action refresh)
        {
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                return;
            if (Dispatcher.CheckAccess())
                refresh();
            else
                Dispatcher.BeginInvoke(refresh);
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape)
                return;

            e.Handled = true;
            Close();
        }
    }
}
