using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.ViewModels;
using System.Windows.Controls;
using System.Windows.Input;

namespace FlowBlox.UICore.Views
{
    public partial class ProblemsViewControl : UserControl
    {
        public ProblemsViewControl()
        {
            InitializeComponent();
            DataContext = new ProblemsViewModel(OpenDetails);
        }

        private ProblemsViewModel ViewModel => DataContext as ProblemsViewModel;

        private void OpenDetails(ProblemTrace problemTrace)
        {
            var window = new ProblemTraceWindow(problemTrace);
            var service = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance
                .GetService<FlowBlox.UICore.Interfaces.IDialogService>();
            if (service != null)
                service.ShowWPFDialog(window, true);
            else
                window.ShowDialog();
        }

        public void Append(ProblemTrace problemTrace)
        {
            ViewModel?.Append(problemTrace);
        }

        private void ProblemTraceListView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ViewModel?.OpenProblemTraceCommand.CanExecute(null) == true)
                ViewModel.OpenProblemTraceCommand.Execute(null);
        }
    }
}
