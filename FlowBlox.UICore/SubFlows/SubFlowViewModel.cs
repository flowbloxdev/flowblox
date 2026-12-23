using FlowBlox.Core.Util.Projects.SubFlows;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Commands;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowViewModel : INotifyPropertyChanged
{
    private readonly SubFlowProjectResolver _resolver = new();
    private SubFlowReference? _root;
    private int _generation;
    private bool _isLoading;
    private SubFlowGraph? _graph;
    private FlowBloxProject? _project;
    private string _status = SubFlowNodeViewModel.Text("Empty");

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? GraphChanged;
    public RelayCommand ReloadCommand { get; }
    public bool AllowProjectOpen { get; set; } = true;
    public string Title => SubFlowNodeViewModel.Text("Title");
    public string ReloadTooltip => SubFlowNodeViewModel.Text("Reload");
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            _isLoading = value;
            Changed();
            ReloadCommand.Invalidate();
        }
    }
    public string Status { get => _status; private set { _status = value; Changed(); } }
    public SubFlowGraph? Graph => _graph;
    public FlowBloxProject? Project => _project;
    public IReadOnlyList<SubFlowNodeViewModel> Nodes { get; private set; } = [];
    public string RetrievedText => _graph == null ? string.Empty : string.Format(SubFlowNodeViewModel.Text("Retrieved"), _graph.RetrievedAt.LocalDateTime.ToString(CultureInfo.CurrentCulture));
    public string LimitText => string.Format(SubFlowNodeViewModel.Text("Limit"), SubFlowProjectResolver.MaximumProjects);
    public string DisplayedText => string.Format(SubFlowNodeViewModel.Text("Displayed"), Nodes.Count);

    public SubFlowViewModel() => ReloadCommand = new RelayCommand(async () => await LoadAsync(true), () => !IsLoading && _root != null);

    public void SetProject(FlowBloxProject? project)
    {
        _project = project;
        SetTarget(project == null ? null : SubFlowReference.ForProject(project));
    }

    public void SetProjectSpace(SubFlowReference? reference)
    {
        _project = null;
        SetTarget(reference);
    }

    private void SetTarget(SubFlowReference? root)
    {
        _generation++;
        _root = root;
        _graph = null;
        Nodes = [];
        IsLoading = false;
        Status = SubFlowNodeViewModel.Text("Empty");
        NotifyGraph();
    }

    public async Task LoadAsync(bool reload = false)
    {
        if (_root == null || IsLoading || _graph != null && !reload)
            return;

        var generation = _generation;
        var root = _root;
        IsLoading = true;
        Status = string.Empty;
        try
        {
            var graph = await _resolver.LoadGraphAsync(root, _project, reload);
            if (_generation != generation)
                return;

            _graph = graph;
            Nodes = graph.Nodes.Select(node => new SubFlowNodeViewModel(node, AllowProjectOpen)).ToList();
            Status = graph.IsTruncated ? SubFlowNodeViewModel.Text("LimitReached")
                : graph.Nodes.Any(node => node.Project.IsUnavailable) ? SubFlowNodeViewModel.Text("Unavailable")
                : graph.Nodes.Any(node => node.Project.MetadataUnavailable) ? SubFlowNodeViewModel.Text("MetadataUnavailable")
                : graph.UnmatchedOverrideKeys.Count > 0
                    ? string.Format(SubFlowNodeViewModel.Text("VersionOverridesOutsideTree"), graph.UnmatchedOverrideKeys.Count)
                    : graph.Nodes.Count == 1 ? SubFlowNodeViewModel.Text("NoDependencies") : string.Empty;
            NotifyGraph();
        }
        catch (Exception exception)
        {
            if (_generation == generation)
                Status = SubFlowNodeViewModel.Text("Error");
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to build the subflow graph.", exception);
        }
        finally
        {
            if (_generation == generation)
                IsLoading = false;
        }
    }

    public Task<FlowBloxProject> LoadNoticeAsync(SubFlowNodeViewModel node) => _resolver.LoadNoticeAsync(node.Node.Project);

    private void NotifyGraph()
    {
        Changed(nameof(Nodes));
        Changed(nameof(Graph));
        Changed(nameof(RetrievedText));
        Changed(nameof(LimitText));
        Changed(nameof(DisplayedText));
        GraphChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
