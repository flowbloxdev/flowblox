using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Shared.Interfaces;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeProjectSpaceAsync(Action<bool, string> check, string directory)
    {
        await using var server = new AccountApiServer(string.Empty);
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl);
        var previousEndpoint = option.PersistentValue;
        option.PersistentValue = server.Endpoint;
        try
        {
            var favorites = new ProjectSpaceFavorites(Path.Combine(directory, "native-project-favorites.json"));
            var cached = new Native.PSProjectsWindow(loadRemoteData: false, favorites);
            var selection = cached.ShowDialog<bool>(_window);
            try
            {
                var version = new FbProjectVersionResult { VersionNumber = 3, Comment = "Synthetic cached version" };
                var project = new FbProjectResult
                {
                    Guid = "00000000-0000-0000-0000-000000000456",
                    Name = "Synthetic cached project",
                    Versions = [version]
                };
                cached.ViewModel.SearchResults = [project];
                cached.UpdateLayout();
                check(!cached.FindControl<Button>("OpenButton").IsEffectivelyEnabled,
                    "Native Project Space keeps opening disabled until a project is selected");
                cached.FindControl<ListBox>("ProjectCards").SelectedItem = project;
                await Task.Delay(50);
                var favorite = cached.GetVisualDescendants().OfType<ToggleButton>().Single(button => button.Name == "FavoriteButton");
                favorite.IsChecked = true;
                favorite.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                check(cached.IsVisible && favorites.Contains(server.Endpoint, project.Guid),
                    "Toggling a native project-card favorite updates its scoped store without opening or closing the project selector");
                cached.FindControl<TabItem>("VersionsTab").IsSelected = true;
                cached.UpdateLayout();
                cached.FindControl<DataGrid>("VersionsGrid").SelectedItem = version;
                await WaitNativePropertyAsync(() => cached.FindControl<Button>("OpenVersionButton").IsEffectivelyEnabled);
                cached.UpdateLayout();
                SaveNativeOptionsImage(cached, Path.Combine(directory, "native-project-space-version.png"));
                InvokeOptionsButton(cached.FindControl<Button>("OpenVersionButton"));
                check(await selection && ReferenceEquals(cached.Selection.Project, project) && ReferenceEquals(cached.Selection.Version, version),
                    "Native Project Space version selection returns the exact selected project and version through the existing result contract");
            }
            finally
            {
                if (cached.IsVisible)
                    cached.Close(false);
            }

            var remoteResult = FlowBloxServiceLocator.Instance.GetService<IProjectSpaceDialogs>().SelectProjectAsync();
            var remote = await WaitNativeOwnedAsync<Native.PSProjectsWindow>(_window);
            try
            {
                await WaitNativePropertyAsync(() => remote.ViewModel.SearchResults.Count == 1 && remote.ViewModel.CreatorNames.ContainsKey(1));
                check(remote.GetVisualDescendants().OfType<TextBlock>().Any(label => label.Text == "synthetic"),
                    "Native Project Space loads remote project cards and asynchronously resolves their creator display name");
                remote.ViewModel.ClassificationFilter = FbProjectClassification.Function;
                remote.FindControl<TextBox>("SearchInput").Text = "synthetic";
                await Task.Delay(25);
                remote.FindControl<TextBox>("SearchInput").RaiseEvent(new KeyEventArgs
                {
                    RoutedEvent = global::Avalonia.Input.InputElement.KeyDownEvent,
                    Key = Key.Enter
                });
                await WaitNativePropertyAsync(() => server.Targets.TryGetValue("projects.php", out var target) &&
                    target.Contains("classification=Function") && target.Contains("searchForName=synthetic"));
                remote.FindControl<ListBox>("ProjectCards").SelectedItem = remote.ViewModel.SearchResults.Single();
                await Task.Delay(25);
                InvokeOptionsButton(remote.FindControl<Button>("OpenButton"));
                var opened = await remoteResult.WaitAsync(TimeSpan.FromSeconds(5));
                check(opened?.Project.Name == "Synthetic Project" && !opened.HasVersion,
                    "Native Project Space search submits the shared name/classification filters and opens the selected working project without a stable version");
            }
            finally
            {
                if (remote.IsVisible)
                    remote.Close(false);
            }
        }
        finally
        {
            option.PersistentValue = previousEndpoint;
        }
    }
}
