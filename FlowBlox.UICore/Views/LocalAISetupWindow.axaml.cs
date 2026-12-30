using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.ViewModels.LocalAI;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class LocalAISetupWindow : Window
{
    public LocalAISetupWindow(FlowBloxProject project, BaseFlowBlock block)
    {
        InitializeComponent();
        ViewModel = new LocalAISetupViewModel(project, block,
            FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>());
        DataContext = ViewModel;
        Closing += (_, args) => args.Cancel = ViewModel.IsBusy;
        Opened += (_, _) =>
        {
            var area = Screens.ScreenFromWindow(this)?.WorkingArea;
            if (area.HasValue)
            {
                Width = Math.Min(Width, area.Value.Width / DesktopScaling - 40);
                Height = Math.Min(Height, area.Value.Height / DesktopScaling - 60);
            }
        };
    }

    public LocalAISetupViewModel ViewModel { get; }

    private async void Configure_Click(object? sender, RoutedEventArgs e)
    {
        await ViewModel.ConfigureAsync();
        if (ViewModel.IsCompleted && Owner is PropertyWindow properties)
            await properties.ViewModel.RefreshAfterAssistantAsync();
    }

    private void Back_Click(object? sender, RoutedEventArgs e) => Close(ViewModel.IsCompleted);
}
