using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ExternalProjectExecutionConfirmationWindow : Window
{
    private readonly string _projectFile;
    private readonly Action<string>? _reviewProject;

    public ExternalProjectExecutionConfirmationWindow(
        string projectFile,
        string reason,
        IReadOnlyDictionary<string, string>? inputParameters = null,
        bool allowRememberApproval = true,
        string? projectSpaceGuid = null,
        int? projectSpaceVersion = null,
        Action<string>? reviewProject = null)
    {
        InitializeComponent();
        _projectFile = projectFile ?? string.Empty;
        _reviewProject = reviewProject;
        AlwaysAllowButton.IsVisible = allowRememberApproval;
        ReasonText.Text = reason;
        InputParametersGrid.ItemsSource = inputParameters?
            .OrderBy(parameter => parameter.Key, StringComparer.OrdinalIgnoreCase).ToList();
        ProjectFileText.Text = string.IsNullOrWhiteSpace(_projectFile)
            ? AssistantTexts.Get("Message_ExternalProjectExecution_ActiveSkillProject")
            : string.Format(AssistantTexts.Get("Message_ExternalProjectExecution_ProjectFile"), _projectFile);
        if (!string.IsNullOrWhiteSpace(projectSpaceGuid))
        {
            var guidLabel = FlowBloxResourceUtil.GetLocalizedString("ExecuteProjectFlowBlock_ProjectSpaceGuid", typeof(Core.FlowBloxTexts));
            ProjectFileText.Text = $"{Path.GetFileNameWithoutExtension(_projectFile)}\n{guidLabel}: {projectSpaceGuid}";
            if (projectSpaceVersion.HasValue)
            {
                var versionLabel = FlowBloxResourceUtil.GetLocalizedString("ExecuteProjectFlowBlock_ProjectSpaceVersion", typeof(Core.FlowBloxTexts));
                ProjectFileText.Text += $"\n{versionLabel}: {projectSpaceVersion}";
            }
        }
        ReviewButton.IsEnabled = reviewProject != null && File.Exists(_projectFile);
    }

    public bool RememberProjectApproval { get; private set; }

    private async void ViewParameterContent_Click(object? sender, RoutedEventArgs e)
    {
        var control = sender as Control;
        if (control?.DataContext is not KeyValuePair<string, string> parameter)
            return;
        var view = new DisplayContentView(parameter.Value)
        {
            Title = parameter.Key,
            Icon = Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        await view.ShowDialog<bool>(this);
    }

    private void Review_Click(object? sender, RoutedEventArgs e)
    {
        if (File.Exists(_projectFile))
            _reviewProject?.Invoke(_projectFile);
    }

    private void AlwaysAllow_Click(object? sender, RoutedEventArgs e)
    {
        if (!AlwaysAllowButton.IsVisible)
            return;
        RememberProjectApproval = true;
        Close(true);
    }

    private void Execute_Click(object? sender, RoutedEventArgs e) => Close(true);

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);
}
