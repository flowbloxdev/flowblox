using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.UICore.ViewModels;
using System.Reflection;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        DataContext = new AboutViewModel(Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly());
    }

    private void Back_Click(object? sender, RoutedEventArgs args) => Close();
}
