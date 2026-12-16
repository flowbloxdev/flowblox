using FlowBlox.Core.Authentication;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Commands;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowViewModel : INotifyPropertyChanged
{
    private readonly SubFlowProjectResolver _resolver = new();
    private Func<Task<SubFlowProject>>? _root;
    private string _key = string.Empty;
    private string _endpoint = SubFlowProjectResolver.DefaultEndpoint;
    private int _generation;
    private bool _isLoading;
    private SubFlowGraph? _graph;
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
    public IReadOnlyList<SubFlowNodeViewModel> Nodes { get; private set; } = [];
    public string RetrievedText => _graph == null ? string.Empty : string.Format(SubFlowNodeViewModel.Text("Retrieved"), _graph.RetrievedAt.LocalDateTime.ToString(CultureInfo.CurrentCulture));
    public string LimitText => string.Format(SubFlowNodeViewModel.Text("Limit"), ReadLimit("Projects.SubFlows.MaxProjects", 50));
    public string DisplayedText => string.Format(SubFlowNodeViewModel.Text("Displayed"), Nodes.Count);

    public SubFlowViewModel() => ReloadCommand = new RelayCommand(async () => await LoadAsync(true), () => !IsLoading && _root != null);

    public void SetProject(FlowBloxProject? project)
    {
        _endpoint = string.IsNullOrWhiteSpace(project?.ProjectSpaceEndpointUri)
            ? SubFlowProjectResolver.DefaultEndpoint : project.ProjectSpaceEndpointUri;
        SetTarget(project == null ? string.Empty : SubFlowReference.ForProject(project).Key,
            project == null ? null : () => Task.FromResult(_resolver.FromProject(project)));
    }

    public void SetProjectSpace(SubFlowReference? reference)
    {
        _endpoint = reference?.Endpoint ?? SubFlowProjectResolver.DefaultEndpoint;
        SetTarget(reference?.Key ?? string.Empty, reference == null ? null : () => _resolver.LoadAsync(reference));
    }

    private void SetTarget(string key, Func<Task<SubFlowProject>>? root)
    {
        _generation++;
        _key = key;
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
        var maximum = ReadLimit("Projects.SubFlows.MaxProjects", 50);
        var depth = ReadLimit("Projects.SubFlows.MaxDepth", 5);
        var account = FlowBloxAccountManager.Instance.GetUserToken(_endpoint) ?? string.Empty;
        var scope = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account)));
        var key = $"{_key}|{scope}|{maximum}|{depth}";
        IsLoading = true;
        Status = string.Empty;
        try
        {
            var graph = await SubFlowGraphCache.Instance.GetAsync(key, async () =>
                await new SubFlowGraphBuilder(_resolver.LoadAsync).BuildAsync(await root(), maximum, depth), reload);
            if (_generation != generation)
                return;

            _graph = graph;
            Nodes = graph.Nodes.Select(node => new SubFlowNodeViewModel(node, AllowProjectOpen)).ToList();
            Status = graph.IsTruncated ? SubFlowNodeViewModel.Text("LimitReached")
                : graph.Nodes.Any(node => node.Project.IsUnavailable) ? SubFlowNodeViewModel.Text("Unavailable")
                : graph.Nodes.Any(node => node.Project.MetadataUnavailable) ? SubFlowNodeViewModel.Text("MetadataUnavailable")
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

    private static int ReadLimit(string name, int fallback) =>
        int.TryParse(FlowBloxOptions.GetOptionInstance().GetOption(name).Value, out var value)
            ? Math.Max(0, value)
            : fallback;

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
