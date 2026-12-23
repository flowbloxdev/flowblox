using FlowBlox.Core.Util.Projects.SubFlows;
﻿using FlowBlox.UICore.ViewModels;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using Texts = FlowBlox.UICore.Resources.ProjectLauncher;

namespace FlowBlox.UICore.Views
{
    public partial class PSProjectsWindow : MetroWindow
    {
        private readonly ProjectSpaceFavorites _favorites;
        private void FavoriteButton_PreviewMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
        }
        private void FavoriteButton_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateFavoriteButton((ToggleButton)sender);
        }

        private void FavoriteButton_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            UpdateFavoriteButton((ToggleButton)sender);
        }

        private void UpdateFavoriteButton(ToggleButton button)
        {
            if (button.DataContext is not FbProjectResult project)
                return;
            try
            {
                button.IsChecked = _favorites.Contains(ProjectShortcut.CurrentApiEndpoint, project.Guid);
            }
            catch (Exception exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Failed to read Project Space favorites.", exception);
            }
        }

        private void FavoriteButton_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            var button = (ToggleButton)sender;
            if (button.DataContext is not FbProjectResult project)
                return;
            try
            {
                _favorites.SetFavorite(
                    ProjectShortcut.CurrentApiEndpoint, project.Guid, project.Name, button.IsChecked == true);
            }
            catch (Exception exception)
            {
                button.IsChecked = button.IsChecked != true;
                FlowBloxLogManager.Instance.GetLogger().Error("Failed to save a Project Space favorite.", exception);
                FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance
                    .GetService<FlowBlox.UICore.Interfaces.IFlowBloxMessageBoxService>()
                    .ShowMessageBox(string.Format(
                        FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("Error", typeof(Texts)), exception.Message),
                        FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("Title", typeof(Texts)),
                        FlowBlox.UICore.Enums.FlowBloxMessageBoxTypes.Error);
            }
        }

        public PSProjectsWindow() : this(loadRemoteData: true)
        {
        }

        public PSProjectsWindow(bool loadRemoteData, ProjectSpaceFavorites? favorites = null, bool allowProjectOpen = true)
        {
            InitializeComponent();
            _favorites = favorites ?? ProjectSpaceFavorites.Instance;
            DataContext = new PSProjectsViewModel(this, loadRemoteData, allowProjectOpen);
            SubFlowsControl.ViewModel.AllowProjectOpen = allowProjectOpen;
            var model = (PSProjectsViewModel)DataContext;
            model.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(model.OpeningVersion))
                    SubFlowsControl.SetProjectSpace(model.SelectedProject == null ? null : new SubFlowReference
                    {
                        ProjectGuid = model.SelectedProject.Guid,
                        Version = model.OpeningVersion?.VersionNumber,
                        Endpoint = FlowBlox.Core.Models.Project.Launcher.ProjectShortcut.CurrentApiEndpoint
                    });
            };
            SubFlowsControl.OpenProject = project =>
            {
                Tag = new ViewModels.PSProjects.PSProjectSelection(project.SpaceProject,
                    project.ResolvedVersion is int version ? new FbProjectVersionResult { VersionNumber = version } : null);
                DialogResult = true;
                Close();
                return Task.CompletedTask;
            };
        }

        private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is PSProjectsViewModel vm)
                vm.SearchCommand.Execute(null);
        }

        private void ProjectCards_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var list = sender as ListBox;
            var source = e.OriginalSource as DependencyObject;
            if (list == null || source == null)
                return;

            if (ItemsControl.ContainerFromElement(list, source) is ListBoxItem)
                e.Handled = TryOpenSelectedProject();
        }

        private void ProjectCards_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                e.Handled = TryOpenSelectedProject();
        }

        private bool TryOpenSelectedProject()
        {
            var viewModel = DataContext as PSProjectsViewModel;
            if (viewModel == null || !viewModel.OpenProjectCommand.CanExecute(null))
                return false;

            viewModel.OpenProjectCommand.Execute(null);
            return true;
        }
    }
}
