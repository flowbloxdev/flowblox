using FlowBlox.Core.Util.Projects.SubFlows;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Utilities;
using System.ComponentModel;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowVersionRow : INotifyPropertyChanged
{
    private readonly Action<SubFlowVersionRow, ProjectSpaceDependencyOverride?> _apply;
    private readonly ProjectSpaceVersionSource? _configuredVersionSource;
    private ProjectSpaceDependencyOverride? _selected;
    private string _syncStatus = string.Empty;

    internal SubFlowVersionRow(
        SubFlowProject parent,
        SubFlowProject project,
        SubFlowReference reference,
        string creator,
        bool owned,
        string? localWorkingFile,
        Action<SubFlowVersionRow, ProjectSpaceDependencyOverride?> apply)
    {
        _apply = apply;
        Key = reference.OverrideKey;
        Name = project.Name;
        Parent = parent.Name;
        BlockName = reference.BlockName;
        Creator = creator;
        _configuredVersionSource = reference.VersionSource;
        ConfiguredSource = GetConfiguredSource(reference);
        ConfiguredVersion = reference.VersionSource == ProjectSpaceVersionSource.Manual ? reference.Version : null;
        LocalWorkingFile = localWorkingFile;
        IsVersionSourceNotApplicable = !reference.IsRemote;
        CanEdit = Key != null && owned;
        if (IsVersionSourceNotApplicable)
        {
            Choices = [];
            return;
        }

        StatusFile = localWorkingFile ?? project.Reference.FilePath;
        var choices = new List<SelectionDropDown.Item>
        {
            new(string.Format(SubFlowNodeViewModel.Text("VersionOverridesConfiguredChoice"), ConfiguredValue), null, null)
        };
        var workingChoicesStart = choices.Count;
        if (CanEdit)
        {
            choices.Add(new(VersionSourceText(ProjectSpaceVersionSource.LatestStableOrWorking),
                new ProjectSpaceDependencyOverride { Source = ProjectSpaceVersionSource.LatestStableOrWorking }, null));
            foreach (var version in (project.SpaceProject?.Versions ?? [])
                .Where(version => version.HasContent != false)
                .OrderByDescending(version => version.VersionNumber))
            {
                var label = string.Format(SubFlowNodeViewModel.Text("VersionOverridesManual"), version.VersionNumber);
                choices.Add(new(label, new ProjectSpaceDependencyOverride
                {
                    Source = ProjectSpaceVersionSource.Manual,
                    Version = version.VersionNumber
                }, null));
            }
            workingChoicesStart = choices.Count;
            choices.Add(new(WorkingSourceText(ProjectSpaceWorkingCopyMode.PreferLocal), WorkingOverride(ProjectSpaceWorkingCopyMode.PreferLocal), null));
            choices.Add(new(WorkingSourceText(ProjectSpaceWorkingCopyMode.Remote), WorkingOverride(ProjectSpaceWorkingCopyMode.Remote), null));
        }

        _selected = choices.Select(choice => choice.Value).OfType<ProjectSpaceDependencyOverride>()
            .FirstOrDefault(choice => choice.Source == reference.Override?.Source && choice.Version == reference.Override?.Version
                && (choice.Source != ProjectSpaceVersionSource.Working
                    || choice.WorkingCopyMode == reference.Override!.WorkingCopyMode));
        if (_selected == null && reference.Override is { } existingOverride)
        {
            _selected = existingOverride;
            choices.Insert(workingChoicesStart, new(DescribeOverride(existingOverride), existingOverride, null));
        }
        Choices = choices;
    }

    internal string? Key { get; }
    internal string? LocalWorkingFile { get; }
    internal string? StatusFile { get; private set; }
    public string SyncStatus
    {
        get => _syncStatus;
        internal set
        {
            _syncStatus = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SyncStatus)));
        }
    }
    public string Name { get; }
    public string Parent { get; }
    public string BlockName { get; }
    public string Creator { get; }
    public string ConfiguredSource { get; }
    public int? ConfiguredVersion { get; }
    private string ConfiguredValue => ConfiguredVersion.HasValue
        ? string.Format(SubFlowNodeViewModel.Text("VersionOverridesManual"), ConfiguredVersion)
        : ConfiguredSource;

    public IReadOnlyList<SelectionDropDown.Item> Choices { get; }
    public bool IsVersionSourceNotApplicable { get; }
    public bool CanEdit { get; }
    public FlowBloxComboBoxStatus SelectionStatus
    {
        get
        {
            var overridden = Selected != null;
            var message = string.Format(SubFlowNodeViewModel.Text(overridden
                ? "VersionOverridesStatusOverridden"
                : "VersionOverridesStatusDefault"), ConfiguredValue);
            if (Key != null && !CanEdit)
                message += Environment.NewLine + SubFlowNodeViewModel.Text("VersionOverridesNotOwned");

            return SelectionDropDown.CreateOverrideStatus(overridden, message);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ProjectSpaceDependencyOverride? Selected
    {
        get => _selected;
        set
        {
            if (!ReferenceEquals(_selected, value))
                _apply(this, value);
        }
    }

    internal void ApplySelection(
        Dictionary<string, ProjectSpaceDependencyOverride> overrides,
        ProjectSpaceDependencyOverride? selection)
    {
        if (selection != null && selection.Source == _configuredVersionSource)
        {
            var matchesConfiguredSource = selection.Source switch
            {
                ProjectSpaceVersionSource.Manual => selection.Version == ConfiguredVersion,
                ProjectSpaceVersionSource.Working => selection.WorkingCopyMode == ProjectSpaceWorkingCopyMode.Remote,
                ProjectSpaceVersionSource.LatestStableOrWorking => true,
                _ => false
            };

            if (matchesConfiguredSource)
                selection = null;
        }

        if (selection == null)
            overrides.Remove(Key!);
        else
            overrides[Key!] = selection;

        UpdateSelection(selection);
    }

    internal void UpdateSelection(ProjectSpaceDependencyOverride? selection)
    {
        _selected = selection;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectionStatus)));
    }

    internal ProjectSpaceDependencyOverride WorkingOverride(ProjectSpaceWorkingCopyMode mode) =>
        SubFlowVersionSelection.WorkingOverride(mode, LocalWorkingFile);

    internal static string VersionSourceText(ProjectSpaceVersionSource source) =>
        FlowBloxResourceUtil.GetLocalizedString($"ProjectSpaceVersionSource_{source}", typeof(Core.FlowBloxTexts));

    internal static string WorkingSourceText(ProjectSpaceWorkingCopyMode mode) =>
        SubFlowNodeViewModel.Text(mode == ProjectSpaceWorkingCopyMode.PreferLocal
            ? "VersionOverridesPreferLocalWorking"
            : "VersionOverridesRemoteWorking");

    private static string GetConfiguredSource(SubFlowReference reference) => reference.VersionSource switch
    {
        ProjectSpaceVersionSource.Working => WorkingSourceText(ProjectSpaceWorkingCopyMode.Remote),
        ProjectSpaceVersionSource source => VersionSourceText(source),
        _ when !string.IsNullOrWhiteSpace(reference.FilePath) => SubFlowNodeViewModel.Text("VersionOverridesLocalFile"),
        _ => SubFlowNodeViewModel.Text("VersionOverridesUnknown")
    };

    internal static string CallTitle(SubFlowReference reference) =>
        string.IsNullOrWhiteSpace(reference.BlockName) ? SubFlowNodeViewModel.Text("Subflow") : reference.BlockName;

    internal static string? EffectiveSourceText(SubFlowReference reference) =>
        reference.Override is { } entry ? DescribeOverride(entry) : ConfiguredSourceText(reference);

    private static string? ConfiguredSourceText(SubFlowReference reference)
    {
        // Project Space metadata can list a dependency without the settings of its calling block.
        if (!reference.VersionSource.HasValue && string.IsNullOrWhiteSpace(reference.FilePath))
            return null;

        return reference.VersionSource == ProjectSpaceVersionSource.Manual && reference.Version.HasValue
            ? string.Format(SubFlowNodeViewModel.Text("VersionOverridesManual"), reference.Version)
            : GetConfiguredSource(reference);
    }

    internal static string CallTooltip(SubFlowReference reference)
    {
        var lines = new List<string> { CallTitle(reference) };
        if (EffectiveSourceText(reference) is string source)
            lines.Add(source);

        if (reference.Override != null && ConfiguredSourceText(reference) is string configuredSource)
            lines.Add(string.Format(SubFlowNodeViewModel.Text("VersionOverridesStatusOverridden"), configuredSource));

        return string.Join("\n", lines);
    }

    private static string DescribeOverride(ProjectSpaceDependencyOverride entry) => entry.Source switch
    {
        ProjectSpaceVersionSource.Working => WorkingSourceText(entry.WorkingCopyMode),
        ProjectSpaceVersionSource.Manual => string.Format(SubFlowNodeViewModel.Text("VersionOverridesManual"), entry.Version),
        _ => VersionSourceText(entry.Source)
    };
}
