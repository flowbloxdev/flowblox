using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Runner.Serialization;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeProjectExecutionAsync(Action<bool, string> check, string directory)
    {
        var location = Path.Combine(directory, "execution-configuration-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(location);
        var project = new FlowBloxProject
        {
            ProjectName = "Synthetic execution",
            ProjectDescription = "Isolated native input configuration",
            Notice = "# Setup\n\n- **Preserve Markdown**",
            UserFields = new List<FieldElement>()
        };
        foreach (var name in new[] { "Required", "Secret", "Items" })
        {
            var field = new FieldElement(FieldTypes.Text)
            {
                Name = name,
                UserField = true,
                UserFieldType = UserFieldTypes.Input,
                IsRequiredAtRuntimeStartup = name == "Required",
                IsPassword = name == "Secret",
                DisplayMode = name == "Items" ? FieldDisplayMode.List : FieldDisplayMode.SingleLine,
                ListSeparator = ";"
            };
            project.FlowBloxRegistry.Register(field);
            project.UserFields.Add(field);
        }
        var shortcut = new ProjectShortcut { Name = project.ProjectName, ProjectFile = Path.Combine(location, "synthetic.fbprj") };
        var configurations = new ProjectInputConfigurations(Path.Combine(location, "configurations.json"));
        var executions = new ProjectExecutions(Path.Combine(location, "history.json"));
        var window = new Native.ProjectExecutionWindow(shortcut, project, executions, inputConfigurations: configurations);
        var completion = window.ShowDialog<bool>(_window);
        try
        {
            await WaitNativePropertyAsync(() => window.GetVisualDescendants().OfType<PropertyEditorHost>().Any());
            check(!window.FindControl<Button>("ExecuteButton").IsEffectivelyEnabled &&
                  window.FindControl<Expander>("ProjectNoticeExpander").IsVisible,
                "Native execution configuration blocks missing required input and retains the project notice");
            var requiredHost = window.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Single(host => ReferenceEquals(host.Editor.Target, project.UserFields[0]));
            var input = requiredHost.GetVisualDescendants().OfType<AvaloniaEditTextBoxFactory>().Single();
            input.Text = "Configured Ada";
            await WaitNativePropertyAsync(() => window.FindControl<Button>("ExecuteButton").IsEffectivelyEnabled);
            var secretHost = window.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Single(host => ReferenceEquals(host.Editor.Target, project.UserFields[1]));
            secretHost.GetVisualDescendants().OfType<TextBox>().Single().Text = "synthetic-input-secret";
            await WaitNativePropertyAsync(() => project.UserFields[1].StringValue == "synthetic-input-secret");
            ClickOptionsButton(window, "SaveConfigurationButton");
            var nameDialog = (Native.EditValueWindow)await WaitForOptionsChildAsync(window);
            nameDialog.FindControl<TextBox>("ValueTextBox").Text = "Saved inputs";
            ClickOptionsButton(nameDialog, "SaveButton");
            await WaitNativePropertyAsync(() => configurations.GetForProject(shortcut).Count == 1);
            var saved = configurations.GetForProject(shortcut).Single();
            check(saved.Request.UserFields["Required"] == "Configured Ada" &&
                  saved.Request.UserFields["Secret"] == "synthetic-input-secret" &&
                  saved.Request.PasswordFieldNames.Contains("Secret") &&
                  !File.ReadAllText(Path.Combine(location, "configurations.json")).Contains("synthetic-input-secret"),
                "Native saved input configuration retains field identities and protected password storage");
            ClickOptionsButton(window, "ClearInputsButton");
            await WaitNativePropertyAsync(() => !window.FindControl<Button>("ExecuteButton").IsEffectivelyEnabled);
            window.FindControl<ListBox>("ConfigurationList").SelectedIndex = 0;
            await WaitNativePropertyAsync(() => project.UserFields[0].StringValue == "Configured Ada");
            check(window.FindControl<Button>("ExecuteButton").IsEffectivelyEnabled &&
                  project.UserFields[1].StringValue == "synthetic-input-secret",
                "Clearing and selecting a saved configuration restores input values and execution availability");
            await Task.Delay(100);
            window.UpdateLayout();
            var list = window.GetVisualDescendants().Single(control => control.GetType().Name == "FieldListEditor");
            var listEditor = list.GetVisualDescendants().OfType<AvaloniaEditTextBoxFactory>().First();
            listEditor.Text = "one;two";
            await WaitNativePropertyAsync(() => project.UserFields[2].StringValue == "one;two" &&
                list.GetVisualDescendants().OfType<AvaloniaEditTextBoxFactory>().Count() == 2);
            check(project.UserFields[2].StringValue == "one;two",
                "Native list input distributes pasted values through the original serialized-list rules");
            await Task.Delay(100);
            window.UpdateLayout();
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-execution-inputs.png"));
            check(!requiredHost.GetVisualDescendants().OfType<ComboBox>().Any(combo => combo.IsEffectivelyVisible) &&
                  requiredHost.Bounds.Width > 500,
                $"Free input fields hide empty suggestion dropdowns and use the width beside the compact configuration sidebar (width={requiredHost.Bounds.Width}, visible dropdowns={requiredHost.GetVisualDescendants().OfType<ComboBox>().Count(combo => combo.IsEffectivelyVisible)})");
            ClickOptionsButton(window, "CloseButton");
            await completion;
        }
        finally
        {
            foreach (var child in window.OwnedWindows.ToArray())
                child.Close(false);
            window.Close(false);
        }

        location = Path.Combine(directory, "execution-monitor-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(location);
        var responsePath = Path.Combine(location, "response.json");
        var historyPath = Path.Combine(location, "history.json");
        var entry = new ProjectExecutionEntry
        {
            Id = Guid.NewGuid(),
            Project = shortcut,
            ProjectDescription = "Synthetic monitor",
            StartedUtc = DateTime.UtcNow,
            ResponseFile = responsePath,
            Request = new RunnerRequest
            {
                UserFields = new() { ["Secret"] = "synthetic-history-secret", ["Text"] = "plain history" },
                PasswordFieldNames = ["Secret"],
                OptionOverrides = new() { [OptionsConstants.PathsOutputDir] = location }
            }
        };
        new LauncherJsonStore<ProjectExecutionEntry>(historyPath).Update(entries => entries.Add(entry));
        window = new Native.ProjectExecutionWindow(entry, new ProjectExecutions(historyPath));
        completion = window.ShowDialog<bool>(_window);
        try
        {
            await Task.Delay(100);
            var editors = window.FindControl<StackPanel>("FieldsPanel").Children.OfType<TextBox>().ToArray();
            check(window.FindControl<ProgressBar>("RunningIndicator").IsVisible &&
                  !window.FindControl<Button>("ExecuteButton").IsVisible &&
                  editors.All(editor => editor.IsReadOnly) && editors[0].PasswordChar != '\0' &&
                  editors[1].PasswordChar == '\0' && window.FindControl<DataGrid>("OptionsGrid").IsReadOnly,
                "Running history is read-only and masks only explicitly protected inputs");
            var password = (Native.PasswordValueEditor)editors[0];
            ((ToggleButton)password.InnerRightContent).SetCurrentValue(ToggleButton.IsCheckedProperty, false);
            check(password.RevealPassword && password.IsReadOnly && entry.Request.PasswordFieldNames.SequenceEqual(new[] { "Secret" }),
                "History password reveal stays available without changing read-only state or password metadata");
            RunnerJson.WriteFile(responsePath, new RunnerResponse
            {
                Success = true,
                FinishedUtc = DateTime.UtcNow,
                Warnings = ["Synthetic warning"],
                Outputs = new() { ["Answer"] = [new() { Values = new() { ["Text"] = "finished\noutput" } }] }
            });
            var completionBox = window.FindControl<Border>("CompletionBox");
            for (var attempt = 0; attempt < 60 && !completionBox.IsVisible; attempt++)
                await Task.Delay(100);
            check(completionBox.IsVisible && !window.FindControl<ProgressBar>("RunningIndicator").IsVisible &&
                  window.FindControl<Border>("CompletionBox").Classes.Contains("success") &&
                  window.FindControl<TabControl>("ExecutionTabs").SelectedItem == window.FindControl<TabItem>("ResultsTab") &&
                  window.FindControl<Expander>("WarningsExpander").IsVisible &&
                  window.FindControl<TextBlock>("LogUnavailableText").IsVisible,
                "Polling a completed response switches to native results and renders completion, warnings and missing-log guidance");
            await Task.Delay(100);
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-execution-completed.png"));
            ClickOptionsButton(window, "CloseButton");
            await completion;
        }
        finally
        {
            window.Close(false);
        }
    }
}
