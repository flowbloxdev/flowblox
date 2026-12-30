using Avalonia.Controls;
using Avalonia.Input;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ExampleProjectsWindow : Window
{
    public ExampleProjectsWindow(bool loadProjects = true)
    {
        InitializeComponent();
        ViewModel = new ExampleProjectsViewModel((result, path) =>
        {
            Tag = path;
            Close(result);
        }, loadProjects);
        DataContext = ViewModel;
    }

    public ExampleProjectsViewModel ViewModel { get; }

    private void ProjectsDoubleTapped(object? sender, TappedEventArgs args)
    {
        if (ViewModel.OpenCommand.CanExecute(null))
            ViewModel.OpenCommand.Execute(null);
    }
}
