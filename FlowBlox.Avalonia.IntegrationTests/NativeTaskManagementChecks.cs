using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Runner.Serialization;
using FlowBlox.Core.TaskManagement;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Avalonia.Controls;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeTaskManagementAsync(Action<bool, string> check, string directory)
    {
        var location = Path.Combine(directory, "task-workflow");
        Directory.CreateDirectory(location);
        var project = new FlowBloxProject { ProjectName = "Synthetic scheduled project", UserFields = new List<FieldElement>() };
        var field = new FieldElement(FieldTypes.Text)
        {
            Name = "Name",
            UserField = true,
            UserFieldType = UserFieldTypes.Input,
            DefaultValue = "Initial"
        };
        project.FlowBloxRegistry.Register(field);
        project.UserFields.Add(field);
        var projectFile = Path.Combine(location, "scheduled.fbprj");
        project.Save(projectFile);
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsScheduledTasksDir);
        var previousDirectory = option.PersistentValue;
        option.PersistentValue = location;
        var scheduler = new MemoryTaskManagementService();
        var window = new Native.FlowBloxTaskManagementWindow(scheduler, () => Task.FromResult(projectFile));
        var completion = window.ShowDialog<bool>(_window);
        try
        {
            InvokeOptionsButton(window.FindControl<Button>("AddFileButton"));
            await WaitNativePropertyAsync(() => window.ViewModel.Tasks.Count == 1);
            check(!window.FindControl<Button>("RunButton").IsEffectivelyEnabled &&
                  window.FindControl<Button>("ApplyButton").IsEffectivelyEnabled,
                "A native task created from a selected project remains dirty and cannot run before Apply");
            window.FindControl<ComboBox>("SchedulePicker").SelectedItem = FlowBloxTaskScheduleType.Interval;
            await Task.Delay(25);
            window.UpdateLayout();
            var start = window.FindControl<DateTimeEditor>("StartAtEditor");
            start.GetVisualDescendants().OfType<CalendarDatePicker>().Single().SelectedDate = new DateTime(2031, 2, 3);
            start.GetVisualDescendants().OfType<TimePicker>().Single().SelectedTime = new TimeSpan(14, 35, 0);
            window.FindControl<NumericUpDown>("IntervalEditor").Value = 15;
            await Task.Delay(25);
            check(window.ViewModel.SelectedTask.StartAt == new DateTime(2031, 2, 3, 14, 35, 0) &&
                  window.ViewModel.SelectedTask.IntervalMinutes == 15,
                "Native scheduling retains date and time together and enables the interval editor for interval schedules");
            window.FindControl<TabControl>("DetailsTabs").SelectedIndex = 1;
            await WaitNativePropertyAsync(() => window.ViewModel.InputParameters.Count == 1);
            await WaitNativePropertyAsync(() => window.GetVisualDescendants().OfType<TextBox>()
                .Any(text => ReferenceEquals(text.DataContext, window.ViewModel.InputParameters.Single())));
            var input = window.GetVisualDescendants().OfType<TextBox>().Single(text => ReferenceEquals(text.DataContext, window.ViewModel.InputParameters.Single()));
            input.Text = "Scheduled Ada";
            await Task.Delay(25);
            InvokeOptionsButton(window.FindControl<Button>("ApplyButton"));
            var message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(window);
            ClickOptionsButton(message, "AcceptButton");
            await WaitNativePropertyAsync(() => !window.ViewModel.IsBusy);
            var saved = scheduler.Tasks.Single();
            var request = RunnerJson.ReadFile<RunnerRequest>(saved.RequestFilePath);
            check(window.IsVisible && !completion.IsCompleted && !window.ViewModel.IsDirty &&
                  request.UserFields["Name"] == "Scheduled Ada" && saved.Interval == TimeSpan.FromMinutes(15),
                "Native task Apply writes the original runner request and scheduler configuration while keeping the window open");
            InvokeOptionsButton(window.FindControl<Button>("RunButton"));
            await WaitNativePropertyAsync(() => window.ViewModel.SelectedTask.IsRunning);
            InvokeOptionsButton(window.FindControl<Button>("StopButton"));
            await WaitNativePropertyAsync(() => !window.ViewModel.SelectedTask.IsRunning);
            check(scheduler.Runs == 1 && scheduler.Stops == 1 && window.FindControl<Button>("RunButton").IsEffectivelyEnabled,
                "Native task Run and Stop update command state through the existing scheduler service without starting a real process");

            window.FindControl<TabControl>("DetailsTabs").SelectedIndex = 2;
            InvokeOptionsButton(window.FindControl<Button>("AddOptionButton"));
            var entry = window.ViewModel.SelectedOptionOverride;
            var options = window.FindControl<DataGrid>("OptionsGrid");
            await WaitNativePropertyAsync(() => options.IsEffectivelyVisible);
            options.SelectedItem = entry;
            options.CurrentColumn = options.Columns[1];
            options.ScrollIntoView(entry, options.CurrentColumn);
            window.UpdateLayout();
            options.Focus();
            options.BeginEdit();
            await WaitNativePropertyAsync(() => options.GetVisualDescendants().OfType<TextBox>()
                .Any(text => ReferenceEquals(text.DataContext, entry) && text.IsEffectivelyVisible));
            var editor = options.GetVisualDescendants().OfType<TextBox>().Single(text => ReferenceEquals(text.DataContext, entry) && text.IsEffectivelyVisible);
            editor.Text = "Synthetic override";
            options.CommitEdit();
            InvokeOptionsButton(window.FindControl<Button>("ApplyButton"));
            message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(window);
            ClickOptionsButton(message, "AcceptButton");
            await WaitNativePropertyAsync(() => !window.ViewModel.IsBusy);
            request = RunnerJson.ReadFile<RunnerRequest>(scheduler.Tasks.Single().RequestFilePath);
            check(request.OptionOverrides[entry.OptionKey] == "Synthetic override" &&
                  request.OptionOverrides.ContainsKey(OptionsConstants.PathsRuntimeLogDir),
                "Native option-grid edits persist with the task's required runtime-log override through the original request writer");
            var sessionDirectory = Path.Combine(scheduler.Tasks.Single().TaskDirectory, "logs", "synthetic-session");
            Directory.CreateDirectory(sessionDirectory);
            File.WriteAllText(Path.Combine(sessionDirectory, "runtime.log"), "Synthetic task log");
            RunnerJson.WriteFile(Path.Combine(sessionDirectory, "flowblox_response.json"), new RunnerResponse { Success = true });
            window.FindControl<Expander>("SessionsExpander").IsExpanded = true;
            InvokeOptionsButton(window.FindControl<Button>("RefreshSessionsButton"));
            check(window.ViewModel.Sessions.Single().Status == FlowBloxScheduledSessionStatus.Successful,
                "Native task sessions read the existing runner response and present its successful status");
            window.UpdateLayout();
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-task-management.png"));
        }
        finally
        {
            if (window.IsVisible)
                window.Close();
            option.PersistentValue = previousDirectory;
        }
        await CheckNativeProjectSpaceTaskAsync(check, directory);
    }

    private async Task CheckNativeProjectSpaceTaskAsync(Action<bool, string> check, string directory)
    {
        await using var server = new AccountApiServer(string.Empty);
        var options = FlowBloxOptions.GetOptionInstance();
        var endpoint = options.GetOption(OptionsConstants.ApiProjectServiceBaseUrl);
        var taskDirectory = options.GetOption(OptionsConstants.PathsScheduledTasksDir);
        var previousEndpoint = endpoint.PersistentValue;
        var previousDirectory = taskDirectory.PersistentValue;
        endpoint.PersistentValue = server.Endpoint;
        taskDirectory.PersistentValue = Path.Combine(directory, "project-space-task");
        var scheduler = new MemoryTaskManagementService();
        var window = new Native.FlowBloxTaskManagementWindow(scheduler);
        var completion = window.ShowDialog<bool>(_window);
        try
        {
            InvokeOptionsButton(window.FindControl<Button>("AddProjectSpaceButton"));
            var picker = await WaitNativeOwnedAsync<Native.PSProjectsWindow>(window);
            var ownedByTask = ReferenceEquals(picker.Owner, window);
            await WaitNativePropertyAsync(() => picker.ViewModel.SearchResults.Count == 1);
            picker.FindControl<ListBox>("ProjectCards").SelectedIndex = 0;
            InvokeOptionsButton(picker.FindControl<Button>("OpenButton"));
            await WaitNativePropertyAsync(() => window.ViewModel.Tasks.Count == 1);
            check(window.ViewModel.SelectedTask.ProjectSpaceGuid == "00000000-0000-0000-0000-000000000123" &&
                  window.ViewModel.SelectedTask.ProjectSpaceVersion == null && ownedByTask,
                "Native task creation owns the native Project Space selector and retains its exact working-project reference");
            InvokeOptionsButton(window.FindControl<Button>("ApplyButton"));
            var message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(window);
            ClickOptionsButton(message, "AcceptButton");
            await WaitNativePropertyAsync(() => !window.ViewModel.IsBusy);
            var saved = scheduler.Tasks.Single();
            var request = RunnerJson.ReadFile<RunnerRequest>(saved.RequestFilePath);
            check(request.ProjectSpaceGuid == saved.ProjectSpaceGuid && string.IsNullOrEmpty(request.ProjectFile),
                "Native Project Space task Apply preserves the remote runner reference without converting it into a local project path");
            InvokeOptionsButton(window.FindControl<Button>("RemoveButton"));
            InvokeOptionsButton(window.FindControl<Button>("ApplyButton"));
            message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(window);
            ClickOptionsButton(message, "AcceptButton");
            await WaitNativePropertyAsync(() => !window.ViewModel.IsBusy);
            check(scheduler.Tasks.Count == 0 && window.ViewModel.Tasks.Count == 0 && !window.FindControl<Button>("RunButton").IsEffectivelyEnabled,
                "Native task removal is applied to the scheduler and clears selection-dependent commands");
        }
        finally
        {
            if (window.IsVisible)
                window.Close();
            endpoint.PersistentValue = previousEndpoint;
            taskDirectory.PersistentValue = previousDirectory;
        }
    }
}
