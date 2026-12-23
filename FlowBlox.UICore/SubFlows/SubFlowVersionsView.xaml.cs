using FlowBlox.Core.Util.Projects.SubFlows;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Utilities;
using MahApps.Metro.Controls;
using System.ComponentModel;
using System.Windows;

namespace FlowBlox.UICore.SubFlows;

public partial class SubFlowVersionsView : MetroWindow
{
    private readonly ProjectSpaceUserNameCache _names = new();
    private readonly SubFlowViewModel _model;
    private bool _closed;
    private bool _checking;
    private readonly CancellationTokenSource _lifetime = new();
    private SubFlowGraph? _dataGraph;
    private IReadOnlyList<SubFlowVersionRow> _rows = [];

    public SubFlowVersionsView(SubFlowViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
        BulkSelector.ItemsSource =
        [
            new(SubFlowVersionRow.VersionSourceText(ProjectSpaceVersionSource.LatestStableOrWorking), ProjectSpaceVersionSource.LatestStableOrWorking, null),
            new(SubFlowVersionRow.WorkingSourceText(ProjectSpaceWorkingCopyMode.PreferLocal), ProjectSpaceWorkingCopyMode.PreferLocal, null),
            new(SubFlowVersionRow.WorkingSourceText(ProjectSpaceWorkingCopyMode.Remote), ProjectSpaceWorkingCopyMode.Remote, null)
        ];
        BulkSelector.SelectionChanged += (_, _) => ApplyBulkSelection();
        Loaded += async (_, _) =>
        {
            await _model.LoadAsync(reload: true);
        };
        _model.GraphChanged += GraphChanged;
        _model.PropertyChanged += ModelChanged;
        Closed += (_, _) =>
        {
            _closed = true;
            _lifetime.Cancel();
            _lifetime.Dispose();
            _model.GraphChanged -= GraphChanged;
            _model.PropertyChanged -= ModelChanged;
        };
    }

    private void GraphChanged(object? sender, EventArgs e) => _ = RefreshRowsAsync();

    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SubFlowViewModel.IsLoading))
            UpdateEnabledState();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private async Task RefreshRowsAsync()
    {
        var graph = _model.Graph;
        var project = _model.Project;
        _dataGraph = null;
        _rows = [];
        Rows.ItemsSource = _rows;
        UpdateEnabledState();
        if (graph == null || project == null)
            return;

        try
        {
            var calls = SubFlowVersionSelection.GetCalls(graph).ToArray();
            if (calls.Length == 0)
            {
                _dataGraph = graph;
                UpdateEnabledState();
                return;
            }

            var selection = await Task.Run(() => new SubFlowVersionSelection(calls.Select(call => call.Reference)));
            var rows = new List<SubFlowVersionRow>();
            foreach (var call in calls)
            {
                var reference = call.Reference;
                var creator = call.Child.SpaceProject?.CreatedBy is int id
                    ? await _names.GetDisplayNameAsync(reference.Endpoint, id)
                    : null;
                var owned = await selection.IsOwnedAsync(reference);
                var localFile = owned ? selection.FindLocalWorkingFile(reference) : null;
                rows.Add(new SubFlowVersionRow(call.Parent, call.Child, reference, creator ?? string.Empty, owned, localFile, ApplyRow));
            }

            if (_closed || !ReferenceEquals(_model.Graph, graph) || !ReferenceEquals(_model.Project, project))
                return;

            _dataGraph = graph;
            _rows = rows;
            Rows.ItemsSource = rows;
            UpdateEnabledState();
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to prepare subflow version choices.", exception);
        }
    }

    private void ApplyRow(SubFlowVersionRow row, ProjectSpaceDependencyOverride? version)
    {
        if (!MayApply() || !row.CanEdit || !_rows.Contains(row))
            return;

        row.ApplySelection(_model.Project!.ProjectSpaceDependencyOverrides, version);
        ReloadAfterChange();
    }

    private void ApplyBulkSelection()
    {
        var choice = BulkSelector.SelectedValue;
        if (choice == null)
            return;

        BulkSelector.SelectedValue = null;
        if (!MayApply())
            return;

        foreach (var row in _rows.Where(row => row.CanEdit))
        {
            var version = choice switch
            {
                ProjectSpaceWorkingCopyMode mode => row.WorkingOverride(mode),
                ProjectSpaceVersionSource.LatestStableOrWorking => new ProjectSpaceDependencyOverride { Source = ProjectSpaceVersionSource.LatestStableOrWorking },
                _ => null
            };
            row.ApplySelection(_model.Project!.ProjectSpaceDependencyOverrides, version);
        }

        ReloadAfterChange();
    }

    private void ReloadAfterChange()
    {
        _model.Project!.State.NotifyChange();
        _ = _model.LoadAsync(reload: true);
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (!MayApply())
            return;

        _model.Project!.ProjectSpaceDependencyOverrides.Clear();
        foreach (var row in _rows)
            row.UpdateSelection(null);

        ReloadAfterChange();
    }

    private async void CheckStatus_Click(object sender, RoutedEventArgs e)
    {
        _checking = true;
        UpdateEnabledState();
        var token = _lifetime.Token;
        try
        {
            var groups = _rows.Where(row => !string.IsNullOrWhiteSpace(row.StatusFile))
                .GroupBy(row => row.StatusFile!, StringComparer.OrdinalIgnoreCase);
            await Task.WhenAll(groups.Select(async group =>
            {
                try
                {
                    var status = await SubFlowSyncStatus.ReadAsync(group.Key, token);
                    if (!_closed)
                    {
                        foreach (var row in group)
                            row.SyncStatus = status;
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    FlowBloxLogManager.Instance.GetLogger().Warn("Failed to check a subflow synchronization status.", exception);
                    if (!_closed)
                    {
                        foreach (var row in group)
                            row.SyncStatus = ProjectStatePresentation.Text("CheckFailed");
                    }
                }
            }));
        }
        finally
        {
            _checking = false;
            if (!_closed)
                UpdateEnabledState();
        }
    }

    private bool MayApply() => !_closed && !_checking && _dataGraph != null && !_model.IsLoading
        && ReferenceEquals(_model.Graph, _dataGraph) && _model.Project != null;

    private void UpdateEnabledState()
    {
        Rows.IsEnabled = MayApply();
        BulkSelector.IsEnabled = Rows.IsEnabled && _rows.Any(row => row.CanEdit);
        ResetButton.IsEnabled = Rows.IsEnabled && _model.Project!.ProjectSpaceDependencyOverrides.Count > 0;
        StatusButton.IsEnabled = Rows.IsEnabled && _rows.Any(row => !string.IsNullOrWhiteSpace(row.StatusFile));
    }
}
