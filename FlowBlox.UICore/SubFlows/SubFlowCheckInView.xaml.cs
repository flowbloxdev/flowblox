using System.IO;
using System.Windows;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Projects;
using FlowBlox.Core.Util.Projects.SubFlows;
using MahApps.Metro.Controls;

namespace FlowBlox.UICore.SubFlows;

public partial class SubFlowCheckInView : MetroWindow
{
    private readonly FlowBloxProject _root;
    private readonly Action<FlowBloxProject> _prepare;
    private readonly Action<FlowBloxProject> _restore;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Dictionary<string, Task<HashSet<Guid>>> _owned = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, SubFlowCheckInRow> _rows = new(StringComparer.OrdinalIgnoreCase);
    private SubFlowGraph? _graph;
    private SubFlowPublicationOrder? _order;
    private bool _saving;
    private bool _loading = true;
    private bool _closed;
    private bool _needsLocalRecovery;
    private bool _hasLinkedCallers;

    public bool HasSavedChanges => _hasLinkedCallers || _rows.Values.Any(row => row.Completed);

    public SubFlowCheckInView(FlowBloxProject project, Action<FlowBloxProject> prepare, Action<FlowBloxProject> restore)
    {
        _root = project;
        _prepare = prepare;
        _restore = restore;
        InitializeComponent();
        BulkSelector.ItemsSource = Enum.GetValues<SubFlowCheckInAction>().Select(SubFlowCheckInRow.Choice).ToArray();
        BulkSelector.SelectionChanged += (_, _) => ApplyBulk();
        Loaded += async (_, _) => await LoadAsync();
        Closing += (_, args) => args.Cancel = _saving;
        Closed += (_, _) => { _closed = true; _lifetime.Cancel(); _lifetime.Dispose(); };
    }

    private async Task LoadAsync()
    {
        Summary.Text = Text("CheckInLoading");
        try
        {
            var graph = await new SubFlowProjectResolver().LoadPublicationGraphAsync(_root);
            if (_closed)
                return;
            _graph = graph;
            _order = new SubFlowPublicationOrder(graph);
            foreach (var node in graph.Nodes)
            {
                var key = SubFlowPublicationOrder.Key(node.Project);
                if (!_rows.ContainsKey(key))
                    _rows.Add(key, new SubFlowCheckInRow(node.Project, ReferenceEquals(node, graph.Nodes[0])));
            }

            var displayOrder = _order.GetOrder(_rows.Keys)?.Select(key => _rows[key]) ?? _rows.Values.OrderBy(row => row.IsRoot);
            Rows.ItemsSource = displayOrder.Where(row => row.IsRemoteOnly || File.Exists(row.File)).ToArray();
            UpdateActions();
            await Task.WhenAll(_rows.Values.Select(row => InitializeRowAsync(row, _lifetime.Token)));
            if (!_closed)
                Summary.Text = graph.IsTruncated ? Text("CheckInIncomplete")
                    : !_rows.Values.Any(row => row.CanSaveLocally) ? Text("CheckInNoWorkingCopy") : string.Empty;
        }
        catch (Exception exception)
        {
            Log("Failed to prepare subflow check-in.", exception);
            if (!_closed)
                Summary.Text = exception.Message;
        }
        finally
        {
            _loading = false;
            if (!_closed)
                UpdateActions();
        }
    }

    private async Task InitializeRowAsync(SubFlowCheckInRow row, CancellationToken token)
    {
        try
        {
            if (!File.Exists(row.File))
            {
                row.Initialize(null, [], false, false, string.Empty);
                return;
            }

            var fileTimes = ReadFileTimes(row.File);
            var project = row.IsRoot ? _root : await Task.Run(() => FlowBloxProject.FromFile(row.File), token);
            var canPublish = CanPublishAsync(project);
            var status = await SubFlowSyncStatus.ReadAsync(project, token);
            var mayPublish = await canPublish;
            if (_closed)
                return;

            var hasCaller = LocalIncoming(row).Any(edge => File.Exists(FindRow(edge.ParentKey).File));
            row.Initialize(project, fileTimes, mayPublish, hasCaller, status);
            row.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(SubFlowCheckInRow.Selected))
                    UpdateActions();
            };
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Log("Failed to initialize a subflow working copy.", exception);
            if (!_closed)
                row.Initialize(null, [], false, false, string.Empty, exception.Message);
        }
    }

    private async Task<bool> CanPublishAsync(FlowBloxProject project)
    {
        if (project.ProjectSpaceVersion.HasValue)
            return false;
        var endpoint = Endpoint(project);
        var token = FlowBloxAccountManager.Instance.GetUserToken(endpoint);
        if (string.IsNullOrWhiteSpace(token))
            return false;
        if (string.IsNullOrWhiteSpace(project.ProjectSpaceGuid))
            return true;
        if (!Guid.TryParse(project.ProjectSpaceGuid, out var guid))
            return false;

        if (!_owned.TryGetValue(endpoint, out var owned))
            _owned[endpoint] = owned = ProjectSpaceOwnership.ReadAsync(endpoint, token);
        return (await owned).Contains(guid);
    }

    private static string Endpoint(FlowBloxProject project) =>
        (string.IsNullOrWhiteSpace(project.ProjectSpaceEndpointUri)
            ? SubFlowProjectResolver.DefaultEndpoint : project.ProjectSpaceEndpointUri).TrimEnd('/');

    private void ApplyBulk()
    {
        if (BulkSelector.SelectedValue is not SubFlowCheckInAction action)
            return;
        BulkSelector.SelectedValue = null;
        foreach (var row in _rows.Values.Where(row => row.CanEdit && row.Choices.Any(choice => Equals(choice.Value, action))))
            row.Selected = action;
    }

    private async void CheckIn_Click(object sender, RoutedEventArgs e)
    {
        if (_saving || _loading || _needsLocalRecovery || _order == null || _graph?.IsTruncated != false)
            return;

        var selected = _rows.Values.Where(row => row.CanEdit && row.Action != SubFlowCheckInAction.Skip)
            .ToDictionary(row => row.Key, StringComparer.OrdinalIgnoreCase);
        var order = _order.GetOrder(selected.Keys);
        if (order == null)
        {
            Summary.Text = Text("CheckInCycle");
            return;
        }

        if (!CanLinkSelected(selected.Values))
            return;

        var duplicate = selected.Values.Where(row => !row.IsNew && row.Publishes)
            .GroupBy(row => Endpoint(row.Project!) + "|" + Guid.Parse(row.Project!.ProjectSpaceGuid).ToString("N"),
                StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1);
        if (duplicate != null)
        {
            Summary.Text = string.Format(Text("CheckInDuplicateWorking"), duplicate.First().Name);
            return;
        }

        _saving = true;
        UpdateActions();
        try
        {
            foreach (var key in order)
            {
                var row = selected[key];
                Summary.Text = string.Format(Text("CheckInProgress"), row.Name);
                row.Working();
                // Let WPF render the progress state before loading and serializing the next project.
                await System.Windows.Threading.Dispatcher.Yield();
                if (!await PublishAsync(row))
                {
                    Summary.Text = string.Format(Text("CheckInStopped"), row.Name);
                    return;
                }
            }

            Summary.Text = Text("CheckInFinished");
        }
        finally
        {
            _saving = false;
            UpdateActions();
        }
    }

    private bool CanLinkSelected(IEnumerable<SubFlowCheckInRow> selected)
    {
        foreach (var child in selected.Where(row => row.LinksCallers))
        {
            var parents = LocalIncoming(child).Select(edge => FindRow(edge.ParentKey)).Distinct().ToArray();
            if (parents.Length == 0 || parents.Any(parent => !parent.CanSaveLocally || !string.Equals(
                Endpoint(parent.Project!), Endpoint(child.Project!), StringComparison.OrdinalIgnoreCase)))
            {
                Summary.Text = string.Format(Text("CheckInLinkNeedsCaller"), child.Name);
                return false;
            }
        }

        return true;
    }

    private async Task<bool> PublishAsync(SubFlowCheckInRow row)
    {
        var undo = new Stack<Action>();
        var committed = false;
        var linking = false;
        try
        {
            var project = row.Project!;
            if (!ReadFileTimes(row.File).SequenceEqual(row.FileTimes))
            {
                row.Failed(Text("CheckInFileChanged"));
                return false;
            }

            if (row.Action == SubFlowCheckInAction.LinkExisting)
            {
                linking = true;
                LinkCallers(row, project.ProjectSpaceGuid);
                row.Linked();
                return true;
            }

            var localOnly = row.Action == SubFlowCheckInAction.SaveLocal;
            if (!localOnly && (string.IsNullOrWhiteSpace(project.ProjectName) || row.IsNew && string.IsNullOrWhiteSpace(row.Description)))
            {
                row.Failed(Text("CheckInDescriptionRequired"));
                return false;
            }

            if (row.IsNew && project.ProjectDescription != row.Description)
            {
                var description = project.ProjectDescription;
                undo.Push(() => project.ProjectDescription = description);
                project.ProjectDescription = row.Description;
            }

            if (row.IsRoot)
                _prepare(project);

            FlowBloxWebApiService.ApiResponse response;
            try
            {
                if (localOnly)
                {
                    SubFlowPublisher.SaveLocally(project, registerDetachedProject: !row.IsRoot);
                    committed = true;
                    row.Saved(published: false, localError: null);
                    return true;
                }

                var endpoint = Endpoint(project);
                var token = FlowBloxAccountManager.Instance.GetUserToken(endpoint);
                if (string.IsNullOrWhiteSpace(token))
                {
                    row.Failed(Text("CheckInNoAccess"));
                    return false;
                }

                response = await SubFlowPublisher.PublishAsync(
                    project, new FlowBloxWebApiService(endpoint), token, row.IsRoot, registerDetachedProject: !row.IsRoot);
                committed = response?.Success == true;
            }
            finally
            {
                if (row.IsRoot)
                    _restore(project);
            }

            if (response?.Success != true)
            {
                row.Failed(SubFlowSyncStatus.FailureText(response));
                return false;
            }

            var localError = string.IsNullOrWhiteSpace(response.LocalSaveError) ? null : response.LocalSaveError;
            row.Saved(published: true, localError);
            _needsLocalRecovery = localError != null;
            if (localError != null)
                return false;

            if (row.LinksCallers)
            {
                linking = true;
                LinkCallers(row, project.ProjectSpaceGuid);
                row.Linked();
            }

            return true;
        }
        catch (Exception exception)
        {
            Log("Failed to check in a subflow.", exception);
            var detail = linking ? $"{Text("CheckInLinkRetry")} {exception.Message}"
                : committed ? $"{Text("CheckInSaved")} {exception.Message}" : exception.Message;
            row.Failed(detail);
            // Reopening rebuilds the caller list from the changes that reached disk or the active project.
            _needsLocalRecovery = committed || linking;
            return false;
        }
        finally
        {
            if (!committed)
            {
                foreach (var restore in undo)
                    restore();
            }
        }
    }

    private void LinkCallers(SubFlowCheckInRow child, string guid)
    {
        foreach (var calls in LocalIncoming(child).GroupBy(edge => FindRow(edge.ParentKey)))
        {
            var parent = calls.Key;
            var caller = parent.Project!;
            if (parent.IsRoot)
            {
                SubFlowPublisher.LinkCaller(caller, calls.Select(edge => edge.Call), guid);
                _hasLinkedCallers = true;
                continue;
            }

            if (!ReadFileTimes(parent.File).SequenceEqual(parent.FileTimes))
                throw new InvalidOperationException($"{parent.Name}: {Text("CheckInFileChanged")}");

            SubFlowPublisher.LinkCaller(caller, calls.Select(edge => edge.Call), guid,
                () => SubFlowPublisher.SaveLocally(caller, registerDetachedProject: true));
            _hasLinkedCallers = true;
            parent.FileTimes = ReadFileTimes(parent.File);
        }
    }

    private SubFlowCheckInRow FindRow(string graphKey) =>
        _rows[_order!.ResolveKey(graphKey)];

    private IEnumerable<SubFlowGraphEdge> LocalIncoming(SubFlowCheckInRow child) =>
        _graph!.Edges.Where(edge => !edge.Call.IsRemote && FindRow(edge.ChildKey) == child && FindRow(edge.ParentKey) != child);

    private void UpdateActions()
    {
        Rows.IsEnabled = !_saving && _graph != null;
        Toolbar.IsEnabled = Rows.IsEnabled && !_loading;
        CloseButton.IsEnabled = !_saving;
        CheckInButton.IsEnabled = Toolbar.IsEnabled && !_needsLocalRecovery && _graph?.IsTruncated == false
            && _rows.Values.Any(row => row.CanEdit && row.Action != SubFlowCheckInAction.Skip);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private static DateTime[] ReadFileTimes(string file) =>
        [File.GetLastWriteTimeUtc(file), File.GetLastWriteTimeUtc(Path.ChangeExtension(file, ".fbdeps")),
            File.GetLastWriteTimeUtc(Path.ChangeExtension(file, ".fblocaldata"))];

    private static string Text(string key) => SubFlowNodeViewModel.Text(key);
    private static void Log(string message, Exception exception) => FlowBloxLogManager.Instance.GetLogger().Warn(message, exception);
}
