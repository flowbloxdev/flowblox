using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.UICore.Models.Dashboard;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ManageDashboardWindow : Window
{
    public ManageDashboardWindow() : this(Array.Empty<DashboardSectionVisibility>())
    {
    }

    public ManageDashboardWindow(IReadOnlyList<DashboardSectionVisibility> sections)
    {
        InitializeComponent();
        DataContext = sections;
    }

    private void Back_Click(object? sender, RoutedEventArgs args) => Close(false);

    private void Save_Click(object? sender, RoutedEventArgs args) => Close(true);
}
