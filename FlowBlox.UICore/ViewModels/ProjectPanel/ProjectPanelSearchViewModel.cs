using System.ComponentModel;
using System.Windows.Input;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Commands;

namespace FlowBlox.UICore.ViewModels.ProjectPanel;

public sealed class ProjectPanelSearchViewModel : INotifyPropertyChanged
{
    private readonly IEnumerable<FlowBlockNodeViewModel> _nodes;
    private readonly List<ProjectPanelSearchResult> _results = new();
    private string _query = string.Empty;
    private int _index = -1;

    public ProjectPanelSearchViewModel(IEnumerable<FlowBlockNodeViewModel> nodes)
    {
        _nodes = nodes;
        SearchCommand = new RelayCommand(Search);
        NextCommand = new RelayCommand(() => Move(1), () => ResultCount > 0);
        PreviousCommand = new RelayCommand(() => Move(-1), () => ResultCount > 0);
        CloseCommand = new RelayCommand(Close);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? NavigateRequested;
    public ICommand SearchCommand { get; }
    public ICommand NextCommand { get; }
    public ICommand PreviousCommand { get; }
    public ICommand CloseCommand { get; }
    public bool IsOpen { get; private set; }
    public int ResultCount => _results.Count;
    public ProjectPanelSearchResult? Current => _index >= 0 && _index < _results.Count ? _results[_index] : null;
    public string ResultText => string.Format(
        FlowBloxResourceUtil.GetLocalizedString("Search_ResultCount", typeof(Resources.ProjectPanel)),
        _index + 1,
        ResultCount);

    public string Query
    {
        get => _query;
        set
        {
            if (_query == value)
                return;
            _query = value ?? string.Empty;
            Notify(nameof(Query));
            if (IsOpen)
                Search();
        }
    }

    public void Open()
    {
        IsOpen = true;
        Notify(nameof(IsOpen));
        Search();
    }

    public void Close()
    {
        IsOpen = false;
        ClearHighlights();
        _results.Clear();
        _index = -1;
        Notify(nameof(IsOpen));
        NotifyResults();
    }

    public void Search()
    {
        Refresh(false);
        if (Current != null)
            NavigateRequested?.Invoke(this, EventArgs.Empty);
    }

    public void Refresh(bool preserveCurrent = true)
    {
        var previous = preserveCurrent ? Current : null;
        ClearHighlights();
        _results.Clear();
        _index = -1;
        if (IsOpen && !string.IsNullOrWhiteSpace(Query))
        {
            foreach (var node in _nodes.OrderBy(node => node.Y).ThenBy(node => node.X))
            {
                for (var index = 0; index < node.Rows.Count; index++)
                {
                    var row = node.Rows[index];
                    if (string.IsNullOrEmpty(row.Value) || !row.Value.Contains(Query, StringComparison.OrdinalIgnoreCase))
                        continue;
                    row.SearchTerm = Query;
                    _results.Add(new ProjectPanelSearchResult(node, row, index));
                }
            }
            _index = previous == null ? -1 : _results.FindIndex(result =>
                ReferenceEquals(result.Node, previous.Node) && result.RowIndex == previous.RowIndex);
            if (_index < 0 && _results.Count > 0)
                _index = 0;
        }
        MarkCurrent(true);
        NotifyResults();
    }

    private void Move(int direction)
    {
        if (_results.Count == 0)
            return;
        MarkCurrent(false);
        _index = (_index + direction + _results.Count) % _results.Count;
        MarkCurrent(true);
        NotifyResults();
        NavigateRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ClearHighlights()
    {
        foreach (var result in _results)
        {
            result.Row.SearchTerm = string.Empty;
            result.Row.IsCurrentSearchResult = false;
            result.Node.IsSearchResult = false;
        }
    }

    private void MarkCurrent(bool active)
    {
        if (Current == null)
            return;
        Current.Row.IsCurrentSearchResult = active;
        Current.Node.IsSearchResult = active;
    }

    private void NotifyResults()
    {
        Notify(nameof(ResultCount));
        Notify(nameof(ResultText));
        Notify(nameof(Current));
        CommandManager.InvalidateRequerySuggested();
    }

    private void Notify(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
