using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Shared.Utilities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Projects;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.Resolver;
using PropertyControlResolver = FlowBlox.UICore.Avalonia.Resolver.PropertyControlResolver;
using ProjectInputConfigurationItem = FlowBlox.UICore.ViewModels.ProjectInputConfigurationItemBase;
using FlowBlox.UICore.Avalonia.Views.ProjectExecution;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Utilities;
using Newtonsoft.Json.Linq;
using Texts = FlowBlox.UICore.Shared.Resources.ProjectLauncherTexts;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ProjectExecutionWindow : Window
{
    private readonly ProjectShortcut _shortcut;
    private readonly ProjectExecutions _executions;
    private readonly ProjectInputConfigurations _inputConfigurations = ProjectInputConfigurations.Instance;
    private readonly FlowBloxProject? _project;
    private readonly List<FieldElement> _fields = new();
    private readonly List<IDisposable> _editorLifetimes = new();
    private readonly Dictionary<FieldElement, Image> _fieldStatusImages = new();
    private readonly IReadOnlyList<ProjectOutputDirectoryChoice> _outputDirectories = Array.Empty<ProjectOutputDirectoryChoice>();
    private readonly Dictionary<string, string> _initialValues = new(StringComparer.OrdinalIgnoreCase);
    private readonly ObservableCollection<FlowBloxTaskOptionOverrideViewModel> _options = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private ProjectExecutionEntry? _entry;
    private string _inputDirectory = string.Empty;
    private string _outputDirectory = string.Empty;
    private bool _completionShown;
    private bool _isLaunching;
    private bool _refreshingConfigurations;

    public ProjectExecutionWindow(
        ProjectShortcut shortcut,
        FlowBloxProject project,
        ProjectExecutions? executions = null,
        IEnumerable<string>? projectNames = null,
        ProjectInputConfigurations? inputConfigurations = null)
    {
        InitializeComponent();
        _shortcut = shortcut;
        _executions = executions ?? ProjectExecutions.Instance;
        _inputConfigurations = inputConfigurations ?? ProjectInputConfigurations.Instance;
        _project = project;
        _outputDirectories = ProjectOutputDirectoryChoice.Create(
            (projectNames ?? Enumerable.Empty<string>()).Append(project.ProjectName));
        ProjectHeader.Title = project.ProjectName;
        ProjectHeader.Description = project.ProjectDescription;
        ProjectNoticeText.Markdown = project.Notice ?? string.Empty;
        ProjectNoticeText.Engine = new Markdown.Avalonia.Markdown { HyperlinkCommand = new RelayCommand(OpenNoticeLink) };
        ProjectNoticeExpander.IsVisible = !(string.IsNullOrWhiteSpace(project.Notice));
        OptionsGrid.ItemsSource = _options;
        BuildFields();
        InitializeInputConfigurations();
        InitializeMonitoring();
        UpdateExecuteAvailability();
    }

    public ProjectExecutionWindow(ProjectExecutionEntry entry, ProjectExecutions? executions = null)
    {
        InitializeComponent();
        _shortcut = entry.Project;
        _executions = executions ?? ProjectExecutions.Instance;
        _entry = entry;
        ProjectHeader.Title = entry.Project.Name;
        ProjectHeader.Description = ReadProjectDescription(entry);
        foreach (var pair in entry.Request.OptionOverrides)
        {
            var option = new FlowBloxTaskOptionOverrideViewModel { OptionKey = pair.Key, StringValue = pair.Value };
            option.SetAvailableOptionKeys(new[] { pair.Key });
            _options.Add(option);
        }
        OptionsGrid.ItemsSource = _options;
        SetConfigurationReadOnly();
        OptionOverridesExpander.IsExpanded = _options.Count > 0;
        ExecuteButton.IsVisible = false;
        InitializeMonitoring();
    }

    private void InitializeMonitoring()
    {
        NoParametersHint.IsVisible = FieldsPanel.Children.Count == 0;
        InputDirectoryButton.Command = new RelayCommand(async () => await OpenDirectoryAsync(_inputDirectory, synchronizeInputFiles: true));
        OutputDirectoryButton.Command = new RelayCommand(async () => await OpenDirectoryAsync(_outputDirectory));
        _options.CollectionChanged += (_, _) =>
        {
            NoOverridesHint.IsVisible = _options.Count == 0;
            OptionsGrid.IsVisible = _options.Count > 0;
        };
        NoOverridesHint.IsVisible = _options.Count == 0;
        OptionsGrid.IsVisible = _options.Count > 0;
        Closing += (_, args) => args.Cancel = _isLaunching;
        _timer.Tick += Timer_Tick;
        Opened += (_, _) =>
        {
            if (_entry?.IsRunning == true)
                _timer.Start();
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            DisposeEditors();
            foreach (var field in _fields)
                field.PropertyChanged -= InputField_PropertyChanged;
        };
        RefreshState();
    }

    private void BuildFields()
    {
        var resolver = new PropertyControlResolver(this);
        _editorLifetimes.Add(resolver);
        var property = typeof(FieldElement).GetProperty(nameof(FieldElement.StringValue))!;
        var inputMetadata = ProjectMetadataReader.Read(_project!).InputFields
            .ToDictionary(field => field.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var field in (_project!.UserFields ?? Enumerable.Empty<FieldElement>())
                     .Where(field => field.IsUserInputField())
                     .OrderBy(field => field.Index))
        {
            field.StringValue = string.Empty;
            _fields.Add(field);
            _initialValues[field.Name] = inputMetadata[field.Name].DefaultValue ?? string.Empty;
            Control editor;
            if (field.DisplayMode == FieldDisplayMode.List && !field.IsPassword
                && field.GetValueDropDownMode() != DropDownMode.SelectionOnly)
            {
                var list = new FieldListEditor(field, this, AddOutputDirectoryButton);
                _editorLifetimes.Add(list);
                editor = list;
            }
            else
            {
                var context = new PropertyControlBindingContext(field);
                _editorLifetimes.Add(context);
                var model = resolver.Resolve(property, field, false, null, context);
                editor = AddOutputDirectoryButton(field, new PropertyEditorHost((PropertyEditorDescriptor)model.Control));
            }
            AddField(field.Name, editor, field);
            field.PropertyChanged += InputField_PropertyChanged;
        }
    }

    private void DisposeEditors()
    {
        foreach (var lifetime in _editorLifetimes)
            lifetime.Dispose();
        _editorLifetimes.Clear();
    }

    private Control AddOutputDirectoryButton(FieldElement field, Control editor)
    {
        if (field.LoVType == LoVType.PossibleValues)
            return editor;

        var button = new Button
        {
            Classes = { "icon-action" },
            Content = ActionImage.Create("Execution.Image.OutputDirectory", 14),
            Margin = new Thickness(4, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        var tooltip = FlowBloxResourceUtil.GetLocalizedString("ProjectOutputDirectoryChoice_Select", typeof(Core.FlowBloxTexts));
        ToolTip.SetTip(button, tooltip);
        AutomationProperties.SetName(button, tooltip);
        button.Click += async (_, _) => await SelectOutputDirectoryAsync(field);
        var panel = new DockPanel();
        DockPanel.SetDock(button, Dock.Right);
        panel.Children.Add(button);
        panel.Children.Add(editor);
        return panel;
    }

    private async Task SelectOutputDirectoryAsync(FieldElement field)
    {
        var dialog = new MultiValueSelectionDialog(
            FlowBloxResourceUtil.GetLocalizedString("ProjectOutputDirectoryChoice_Select", typeof(Core.FlowBloxTexts)),
            FlowBloxResourceUtil.GetLocalizedString("ProjectOutputDirectoryChoice_Description", typeof(Core.FlowBloxTexts)),
            new GenericSelectionHandler<ProjectOutputDirectoryChoice>(_outputDirectories, choice => choice.DisplayName))
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        if (!await dialog.ShowDialog<bool>(this) || dialog.SelectedItem?.Value is not ProjectOutputDirectoryChoice choice)
            return;

        field.StringValue = choice.Value;
        FlowBloxComponentHelper.RaisePropertyChanged(field, nameof(FieldElement.StringValue));
    }

    private void InputField_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(FieldElement.StringValue)
            || e.PropertyName == nameof(FieldElement.DefaultValue))
            UpdateExecuteAvailability();
    }

    private void UpdateExecuteAvailability()
    {
        foreach (var pair in _fieldStatusImages)
        {
            UpdateImage(pair.Value, pair.Key.ValueStatusIcon);
            ToolTip.SetTip(pair.Value, pair.Key.ValueStatusDescription);
            AutomationProperties.SetName(pair.Value, pair.Key.ValueStatusDescription);
        }

        ExecuteButton.IsEnabled = !_isLaunching && _entry == null && _fields
            .Where(field => field.IsRequiredAtRuntimeStartup)
            .All(field => !string.IsNullOrWhiteSpace(field.StringValue));
    }

    private void AddField(string name, Control editor, FieldElement? field = null)
    {
        var header = new DockPanel();
        if (field != null)
        {
            var icon = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 5, 0) };
            UpdateImage(icon, field.Icon16);
            DockPanel.SetDock(icon, Dock.Left);
            header.Children.Add(icon);
            var status = new Image { Width = 8, Height = 8, Margin = new Thickness(8, 0, 2, 0) };
            DockPanel.SetDock(status, Dock.Right);
            header.Children.Add(status);
            _fieldStatusImages[field] = status;
            if (field.IsRequiredAtRuntimeStartup)
            {
                var requiredText = FlowBloxResourceUtil.GetLocalizedString("FieldElement_RequiredInput", typeof(Core.FlowBloxTexts));
                ToolTip.SetTip(icon, requiredText);
                AutomationProperties.SetHelpText(editor, requiredText);
                AutomationProperties.SetIsRequiredForForm(editor, true);
            }
        }
        header.Children.Add(new TextBlock { Text = name });
        FieldsPanel.Children.Add(new Border { Classes = { "option-label" }, Child = header });
        editor.Margin = new Thickness(0, 0, 0, 6);
        FieldsPanel.Children.Add(editor);
    }

    private static void UpdateImage(Image image, object source)
    {
        (image.Source as IDisposable)?.Dispose();
        image.Source = new Converters.CoreImageConverter().Convert(source, typeof(IImage), null,
            System.Globalization.CultureInfo.InvariantCulture) as IImage;
    }

    private void InitializeInputConfigurations(Guid? selectedId = null)
    {
        var configurations = _inputConfigurations.GetForProject(_shortcut)
            .Select(configuration => new ProjectInputConfigurationItem(configuration, _fields))
            .ToList();
        _refreshingConfigurations = true;
        try
        {
            ConfigurationList.ItemsSource = configurations;
            InputConfigurationsExpander.IsVisible = configurations.Count > 0;
            ClearInputsButton.IsVisible = _fields.Count > 0;
            ConfigurationList.SelectedItem = configurations.FirstOrDefault(item => item.Configuration.Id == selectedId);
        }
        finally
        {
            _refreshingConfigurations = false;
        }
    }

    private void ConfigurationList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshingConfigurations || _project == null || _entry != null || ConfigurationList.SelectedItem is not ProjectInputConfigurationItem item)
            return;

        ResetConfiguration();
        var values = new Dictionary<string, string>(item.Configuration.Request.UserFields, StringComparer.OrdinalIgnoreCase);
        foreach (var field in _fields)
        {
            if (values.TryGetValue(field.Name, out var value))
            {
                field.StringValue = value;
                FlowBloxComponentHelper.RaisePropertyChanged(field, nameof(FieldElement.StringValue));
            }
        }
        foreach (var pair in item.Configuration.Request.OptionOverrides)
            AddOption(pair.Key, pair.Value);

        RefreshDirectories();
        UpdateExecuteAvailability();
    }

    private void ClearInputs_Click(object sender, RoutedEventArgs e)
    {
        ConfigurationList.SelectedItem = null;
        ResetConfiguration();
    }

    private async void SaveConfiguration_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _entry != null)
            return;

        try
        {
            OptionsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            OptionsGrid.CommitEdit(DataGridEditingUnit.Row, true);
            var name = await EditConfigurationNameAsync(string.Empty);
            if (name == null)
                return;

            var configuration = new ProjectInputConfiguration
            {
                Name = name,
                Project = _shortcut,
                Request = new RunnerRequest
                {
                    UserFields = _fields.ToDictionary(field => field.Name, field => field.StringValue ?? string.Empty, StringComparer.OrdinalIgnoreCase),
                    PasswordFieldNames = _fields.Where(field => field.IsPassword).Select(field => field.Name).ToList(),
                    OptionOverrides = _options.Where(option => !string.IsNullOrWhiteSpace(option.OptionKey))
                        .ToDictionary(option => option.OptionKey, option => option.StringValue ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                }
            };
            _inputConfigurations.Save(configuration);
            InitializeInputConfigurations(configuration.Id);
        }
        catch (Exception exception)
        {
            await ShowErrorAsync(exception);
        }
    }

    private async void RenameConfiguration_Click(object sender, RoutedEventArgs e)
    {
        if (_entry != null || sender is not MenuItem menu || menu.Tag is not ProjectInputConfigurationItem item
            || item.Configuration.IsReadOnly)
            return;

        try
        {
            var name = await EditConfigurationNameAsync(item.Name);
            if (name == null)
                return;

            var selectedId = (ConfigurationList.SelectedItem as ProjectInputConfigurationItem)?.Configuration.Id;
            _inputConfigurations.Rename(_shortcut, item.Configuration.Id, name);
            InitializeInputConfigurations(selectedId);
        }
        catch (Exception exception)
        {
            await ShowErrorAsync(exception);
        }
    }

    private async Task<string?> EditConfigurationNameAsync(string value)
    {
        var dialog = new EditValueWindow(value, false, false)
        {
            Title = Text("ConfigurationName"),
            Description = Text("ConfigurationNameDescription")
        };
        return await dialog.ShowDialog<bool>(this) ? dialog.GetValue().Trim() : null;
    }

    private void ResetConfiguration()
    {
        OptionsGrid.CancelEdit(DataGridEditingUnit.Cell);
        OptionsGrid.CancelEdit(DataGridEditingUnit.Row);
        _options.Clear();
        foreach (var field in _fields)
        {
            field.StringValue = _initialValues[field.Name];
            FlowBloxComponentHelper.RaisePropertyChanged(field, nameof(FieldElement.StringValue));
        }
        RefreshDirectories();
        UpdateExecuteAvailability();
    }

    private async void Execute_Click(object sender, RoutedEventArgs e)
    {
        if (!ExecuteButton.IsEnabled || _entry != null || _isLaunching)
            return;
        _isLaunching = true;
        Configuration.IsEnabled = false;
        UpdateExecuteAvailability();
        try
        {
            OptionsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            OptionsGrid.CommitEdit(DataGridEditingUnit.Row, true);
            var values = _fields.ToDictionary(x => x.Name, x => x.StringValue ?? string.Empty,
                StringComparer.OrdinalIgnoreCase);
            var missing = _fields.FirstOrDefault(x => x.IsRequiredAtRuntimeStartup && string.IsNullOrWhiteSpace(values[x.Name]));
            if (missing != null)
                throw new InvalidOperationException(string.Format(Text("Required"), missing.Name));
            var overrides = _options.Where(x => !string.IsNullOrWhiteSpace(x.OptionKey)).ToList();
            if (overrides.GroupBy(x => x.OptionKey, StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
                throw new InvalidOperationException(Text("DuplicateOption"));

            var request = new RunnerRequest
            {
                UserFields = values,
                OptionOverrides = overrides.ToDictionary(x => x.OptionKey, x => x.StringValue ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            };
            RefreshDirectories();
            _entry = await Task.Run(() => _executions.Start(_shortcut, _project!, request, _inputDirectory, _outputDirectory));
            SetConfigurationReadOnly();
            ExecuteButton.IsVisible = false;
            RefreshState();
            if (_entry.IsRunning)
                _timer.Start();
        }
        catch (Exception exception)
        {
            await ShowErrorAsync(exception);
        }
        finally
        {
            _isLaunching = false;
            Configuration.IsEnabled = true;
            UpdateExecuteAvailability();
        }
    }

    private void AddOption_Click(object sender, RoutedEventArgs e)
    {
        if (_entry != null || _isLaunching)
            return;

        AddOption(string.Empty, string.Empty);
        OptionsGrid.SelectedItem = _options.Last();
    }

    private void SetConfigurationReadOnly()
    {
        DisposeEditors();
        FieldsPanel.Children.Clear();
        _fieldStatusImages.Clear();
        foreach (var pair in _entry!.Request.UserFields)
        {
            var isPassword = _entry.Request.PasswordFieldNames == null
                || _entry.Request.PasswordFieldNames.Contains(pair.Key, StringComparer.OrdinalIgnoreCase);
            Control editor = isPassword
                ? new PasswordValueEditor { Text = pair.Value ?? string.Empty, IsReadOnly = true }
                : new TextBox { Text = pair.Value, IsReadOnly = true };
            AddField(pair.Key, editor);
        }
        OptionsGrid.IsReadOnly = true;
        AddOptionButton.IsEnabled = false;
        RemoveOptionButton.IsEnabled = false;
        ClearInputsButton.IsEnabled = false;
        InputConfigurationsExpander.IsEnabled = false;
        SaveConfigurationButton.IsEnabled = false;
    }

    private void AddOption(string key, string value)
    {
        var option = new FlowBloxTaskOptionOverrideViewModel { OptionKey = key, StringValue = value };
        option.SetAvailableOptionKeys(FlowBloxOptions.GetOptionInstance().OptionCollection.Keys);
        option.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(option.OptionKey) && !string.IsNullOrWhiteSpace(option.OptionKey))
                ToolTip.SetTip(OptionsGrid, FlowBloxOptions.GetOptionInstance().GetOption(option.OptionKey)?.Description
                    ?? Text("OptionTooltip"));
            RefreshDirectories();
        };
        _options.Add(option);
        OptionOverridesExpander.IsExpanded = true;
    }

    private void RemoveOption_Click(object sender, RoutedEventArgs e)
    {
        if (_entry != null || _isLaunching)
            return;

        foreach (var option in OptionsGrid.SelectedItems.OfType<FlowBloxTaskOptionOverrideViewModel>().ToList())
            _options.Remove(option);
        RefreshDirectories();
    }

    private void OptionsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        RemoveOptionButton.IsEnabled = _entry == null && !_isLaunching && OptionsGrid.SelectedItems.Count > 0;

    private async void Timer_Tick(object? sender, EventArgs e)
    {
        try
        {
            RefreshState();
        }
        catch (Exception exception)
        {
            _timer.Stop();
            await ShowErrorAsync(exception);
        }
    }

    private void RefreshState()
    {
        _executions.Refresh();
        if (_entry != null)
        {
            NotStartedHint.IsVisible = false;
            _entry = _executions.GetAll().FirstOrDefault(x => x.Id == _entry.Id) ?? _entry;
            StartedBox.IsVisible = true;
            StatusText.Text = string.Format(Text("ExecutionStarted"), _entry.StartedUtc.ToLocalTime());
            RunnerProcessText.Text = string.Format(Text("ProcessId"), _entry.ProcessId);
            RunnerProcessText.IsVisible = _entry.ProcessId.HasValue;
            TerminateButton.IsVisible = _executions.CanTerminate(_entry);
            RunningIndicator.IsVisible = _entry.IsRunning;
            CompletionBox.IsVisible = !(_entry.IsRunning);
            if (!_entry.IsRunning)
            {
                _timer.Stop();
                RefreshCompletion();
                if (!_completionShown)
                {
                    OutputsView.SetOutputs(ProjectExecutions.ReadOutputs(_entry));
                    if (_entry.Response?.Success == true)
                        ExecutionTabs.SelectedItem = ResultsTab;
                    _completionShown = true;
                }
            }
        }
        RefreshDirectories();
    }

    private void RefreshCompletion()
    {
        var succeeded = _entry!.Response?.Success == true;
        CompletionBox.Classes.Set("success", succeeded);
        CompletionBox.Classes.Set("error", !succeeded);
        CompletionTitle.Text = Text(succeeded ? "Succeeded" : "Failed");
        var messages = new[]
        {
            _entry.Response?.AbortMessage,
            _entry.Response?.ErrorMessage,
            _entry.Response?.CancellationReason,
            _entry.Response?.Exception,
            _entry.Response?.AbortException,
            _entry.LaunchError
        }.Where(message => !string.IsNullOrWhiteSpace(message)).Distinct(StringComparer.Ordinal);
        CompletionMessage.Text = string.Join(Environment.NewLine, messages);
        CompletionMessage.IsVisible = !(string.IsNullOrEmpty(CompletionMessage.Text));
        var hasLogfile = File.Exists(_entry.Response?.LogfilePath);
        LogLinkContainer.IsVisible = hasLogfile;
        ToolTip.SetTip(LogLink, _entry.Response?.LogfilePath);
        LogUnavailableText.IsVisible = !(hasLogfile);
        WarningMessages.Text = string.Join(Environment.NewLine, (_entry.Response?.Warnings ?? new())
            .Where(message => !string.IsNullOrWhiteSpace(message)).Distinct(StringComparer.Ordinal));
        WarningsExpander.IsVisible = !(string.IsNullOrEmpty(WarningMessages.Text));
    }

    private void RefreshDirectories()
    {
        _inputDirectory = _entry?.InputDirectory ?? _project?.ProjectInputDirectory ?? string.Empty;
        _outputDirectory = _entry?.OutputDirectory ?? _project?.ProjectOutputDirectory ?? string.Empty;
        if (_entry == null && _project != null)
        {
            var inputOverride = _options.FirstOrDefault(x => x.OptionKey == OptionsConstants.PathsInputDir);
            var outputOverride = _options.FirstOrDefault(x => x.OptionKey == OptionsConstants.PathsOutputDir);
            if (inputOverride != null)
                _inputDirectory = Path.Combine(IOUtil.NormalizeDirectorySeparators(Environment.ExpandEnvironmentVariables(inputOverride.StringValue ?? string.Empty)),
                    IOUtil.GetValidFileName(_project.ProjectName).Trim());
            if (outputOverride != null)
                _outputDirectory = Path.Combine(IOUtil.NormalizeDirectorySeparators(Environment.ExpandEnvironmentVariables(outputOverride.StringValue ?? string.Empty)),
                    IOUtil.GetValidFileName(_project.ProjectName).Trim());
        }
        InputDirectoryButton.IsEnabled = !string.IsNullOrWhiteSpace(_inputDirectory);
        OutputDirectoryButton.IsEnabled = !string.IsNullOrWhiteSpace(_outputDirectory);
        InputPath.Text = _inputDirectory;
        OutputPath.Text = _outputDirectory;
        ResetArtifactsButton.IsEnabled = !string.IsNullOrWhiteSpace(_outputDirectory)
            && !_executions.IsArtifactDirectoryInUse(_outputDirectory);
    }

    private async void OpenArtifacts_Click(object sender, RoutedEventArgs e) => await OpenDirectoryAsync(_outputDirectory);

    private async void ResetArtifacts_Click(object sender, RoutedEventArgs e)
    {
        if (await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
            string.Format(Text("ConfirmResetArtifacts"), _outputDirectory), Text("Title"), FlowBloxMessageBoxTypes.Question) != FlowBloxMessageBoxDialogResult.Yes)
            return;

        try
        {
            _executions.ClearArtifacts(_outputDirectory);
            RefreshState();
        }
        catch (Exception exception)
        {
            await ShowErrorAsync(exception);
        }
    }

    private async Task OpenDirectoryAsync(string path, bool synchronizeInputFiles = false)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            if (synchronizeInputFiles)
                path = FlowBloxInputFileHelper.PrepareInputDirectory(_project, path);
            else
                Directory.CreateDirectory(path);
            DesktopFileSystem.OpenDirectory(path);
        }
        catch (Exception exception)
        {
            if (synchronizeInputFiles)
                InputDirectoryErrorReporter.Show(exception, path);
            else
                await ShowErrorAsync(exception);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private async void Terminate_Click(object sender, RoutedEventArgs e)
    {
        if (_entry == null)
            return;

        TerminateButton.IsEnabled = false;
        try
        {
            await Task.Run(() => _executions.Terminate(_entry.Id));
            RefreshState();
        }
        catch (Exception exception)
        {
            await ShowErrorAsync(exception);
        }
        finally
        {
            TerminateButton.IsEnabled = true;
        }
    }

    private async void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (File.Exists(_entry?.Response?.LogfilePath))
                await DesktopFileEditor.OpenAsync(_entry.Response.LogfilePath);
        }
        catch (Exception exception)
        {
            await ShowErrorAsync(exception);
        }
    }

    private async Task ShowErrorAsync(Exception exception)
    {
        FlowBloxLogManager.Instance.GetLogger().Error("Project launcher operation failed.", exception);
        await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
            string.Format(Text("Error"), exception.Message), Text("Title"), FlowBloxMessageBoxTypes.Error);
    }

    private static string ReadProjectDescription(ProjectExecutionEntry entry)
    {
        if (!string.IsNullOrWhiteSpace(entry.ProjectDescription))
            return entry.ProjectDescription;

        var file = File.Exists(entry.Request.ProjectFile) ? entry.Request.ProjectFile : entry.Project.ProjectFile;
        if (!File.Exists(file))
            return string.Empty;

        try
        {
            return JObject.Parse(File.ReadAllText(file)).Value<string>(nameof(FlowBloxProject.ProjectDescription)) ?? string.Empty;
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to read the execution's project description.", exception);
            return string.Empty;
        }
    }

    private static void OpenNoticeLink(object parameter)
    {
        if (!Uri.TryCreate(parameter?.ToString(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            return;

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to open an execution notice hyperlink.", exception);
        }
    }

    private static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(Texts));
}
