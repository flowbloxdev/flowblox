using System.Windows.Controls;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Views
{
    public partial class AIAssistantControl : UserControl
    {
        public event EventHandler? ConfigurationRequested;

        public AIAssistantControl()
        {
            InitializeComponent();
            SettingsButton.Click += (_, _) => ConfigurationRequested?.Invoke(this, EventArgs.Empty);
        }

        private void QuickStartButton_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (DataContext is AIAssistantViewModel viewModel)
                FlowBloxServiceLocator.Instance.GetService<IQuickStartViewService>()
                    ?.ShowForForced(viewModel.ChatViewModel, owner: System.Windows.Window.GetWindow(this));
        }
    }
}
