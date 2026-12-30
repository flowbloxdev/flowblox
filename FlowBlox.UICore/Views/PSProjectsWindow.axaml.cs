using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.ViewModels;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.SubFlows;
using FlowBlox.UICore.ViewModels.PSProjects;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class PSProjectsWindow : Window
{
    private readonly ProjectSpaceFavorites _favorites;

    public PSProjectsWindow(bool loadRemoteData = true, ProjectSpaceFavorites? favorites = null)
    {
        InitializeComponent();
        _favorites = favorites ?? ProjectSpaceFavorites.Instance;
        ViewModel = new PSProjectsViewModel(this, Complete, loadRemoteData);
        DataContext = ViewModel;
        ViewModel.PropertyChanged += ModelChanged;
        SubFlowsControl.CanLoad = () => SubFlowsTab.IsSelected;
        SubFlowsControl.OpenProject = project =>
        {
            Complete(new PSProjectSelection(project.SpaceProject,
                project.Reference.Version is int version ? new FbProjectVersionResult { VersionNumber = version } : null));
            return Task.CompletedTask;
        };
        SubFlowsControl.ShowDescription = async description =>
            await new DisplayContentView(description) { Icon = Icon, WindowStartupLocation = WindowStartupLocation.CenterOwner }.ShowDialog<bool>(this);
        SubFlowsControl.ShowNotice = async project =>
            await new ProjectNoticeWindow(project) { Icon = Icon, WindowStartupLocation = WindowStartupLocation.CenterOwner }.ShowDialog<bool>(this);
    }

    public PSProjectsViewModel ViewModel { get; }
    public PSProjectSelection? Selection { get; private set; }

    private void Complete(PSProjectSelection selection)
    {
        Selection = selection;
        Tag = selection;
        Close(true);
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ViewModel.SelectedProject))
            SubFlowsControl.SetProjectSpace(ViewModel.SelectedProject == null ? null : new SubFlowReference
            {
                ProjectGuid = ViewModel.SelectedProject.Guid,
                Endpoint = ProjectShortcut.CurrentApiEndpoint
            });
    }

    private void Search_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        ViewModel.SearchCommand.Execute(null);
        e.Handled = true;
    }

    private void Projects_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !IsFavoriteSource(e.Source))
            e.Handled = TryOpenProject();
    }

    private void Project_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (!IsFavoriteSource(e.Source))
            e.Handled = TryOpenProject();
    }

    private bool TryOpenProject()
    {
        if (!ViewModel.OpenProjectCommand.CanExecute(null))
            return false;
        ViewModel.OpenProjectCommand.Execute(null);
        return true;
    }

    private static bool IsFavoriteSource(object? source)
    {
        var control = source as Control;
        return control is ToggleButton || control?.GetVisualAncestors().OfType<ToggleButton>().Any() == true;
    }

    private void Favorite_Loaded(object? sender, RoutedEventArgs e) => UpdateFavorite(sender as ToggleButton);

    private void Favorite_DataContextChanged(object? sender, EventArgs e) => UpdateFavorite(sender as ToggleButton);

    private void UpdateFavorite(ToggleButton? button)
    {
        if (button?.DataContext is not FbProjectResult project || _favorites == null)
            return;
        try
        {
            button.IsChecked = _favorites.Contains(ProjectShortcut.CurrentApiEndpoint, project.Guid);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to read Project Space favorites.", exception);
            button.IsChecked = false;
        }
    }

    private void Favorite_DoubleTapped(object? sender, TappedEventArgs e) => e.Handled = true;

    private async void Favorite_Click(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var button = sender as ToggleButton;
        if (button?.DataContext is not FbProjectResult project)
            return;
        try
        {
            _favorites.SetFavorite(ProjectShortcut.CurrentApiEndpoint, project.Guid, project.Name, button.IsChecked == true);
        }
        catch (Exception exception)
        {
            button.IsChecked = button.IsChecked != true;
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to save a Project Space favorite.", exception);
            await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
                string.Format(FlowBloxResourceUtil.GetLocalizedString("Error", typeof(ProjectLauncherTexts)), exception.Message),
                Title, FlowBloxMessageBoxTypes.Error);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        ViewModel.PropertyChanged -= ModelChanged;
        SubFlowsControl.Dispose();
        base.OnClosed(e);
    }
}
