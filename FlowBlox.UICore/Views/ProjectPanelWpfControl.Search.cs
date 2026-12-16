using System.Collections.Specialized;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FlowBlox.UICore.ViewModels.ProjectPanel;

namespace FlowBlox.UICore.Views;

public partial class ProjectPanelWpfControl
{
    private readonly HashSet<FlowBlockNodeViewModel> _searchObservedNodes = new();
    private bool _searchRefreshQueued;

    public ProjectPanelSearchViewModel Search { get; private set; }

    private void InitializeSearch()
    {
        Search = new ProjectPanelSearchViewModel(ViewModel.Nodes);
        SearchBar.DataContext = Search;
        Search.NavigateRequested += Search_NavigateRequested;
        CollectionChangedEventManager.AddHandler(ViewModel.Nodes, Search_NodesChanged);
        PreviewKeyDown += Search_PreviewKeyDown;
        Search_NodesChanged(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    public void ShowSearch()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(ShowSearch));
            return;
        }
        Search.Open();
        SearchQuery.Focus();
        SearchQuery.SelectAll();
    }

    private void Search_NodesChanged(object sender, NotifyCollectionChangedEventArgs args)
    {
        foreach (var node in _searchObservedNodes.Where(node => !ViewModel.Nodes.Contains(node)).ToArray())
        {
            CollectionChangedEventManager.RemoveHandler(node.Rows, Search_RowsChanged);
            _searchObservedNodes.Remove(node);
        }
        foreach (var node in ViewModel.Nodes)
        {
            if (_searchObservedNodes.Add(node))
                CollectionChangedEventManager.AddHandler(node.Rows, Search_RowsChanged);
        }
        if (ViewModel.Nodes.Count == 0)
            Search.Close();
        QueueSearchRefresh();
    }

    private void Search_RowsChanged(object sender, NotifyCollectionChangedEventArgs args) => QueueSearchRefresh();

    private void QueueSearchRefresh()
    {
        if (_searchRefreshQueued || !Search.IsOpen)
            return;
        _searchRefreshQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            _searchRefreshQueued = false;
            Search.Refresh();
        }));
    }

    private void Search_PreviewKeyDown(object sender, KeyEventArgs args)
    {
        if (args.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            ShowSearch();
            args.Handled = true;
        }
        else if (Search.IsOpen && args.Key == Key.Escape)
        {
            Search.Close();
            Focus();
            args.Handled = true;
        }
        else if (Search.IsOpen && (args.Key == Key.Enter || args.Key == Key.F3))
        {
            var command = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? Search.PreviousCommand : Search.NextCommand;
            if (command.CanExecute(null))
                command.Execute(null);
            args.Handled = true;
        }
    }

    private void Search_NavigateRequested(object sender, EventArgs args)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            var result = Search.Current;
            if (!Search.IsOpen || result == null)
                return;
            CanvasScrollViewer.UpdateLayout();
            var row = FindSearchRow(ProjectCanvas, result.Row);
            row?.BringIntoView();
            CanvasScrollViewer.UpdateLayout();
            var location = row == null
                ? new Point(result.Node.X, result.Node.Y)
                : row.TranslatePoint(new Point(0, 0), ProjectCanvas);
            CanvasScrollViewer.ScrollToHorizontalOffset(Math.Max(0, result.Node.X - (CanvasScrollViewer.ViewportWidth - result.Node.Width) / 2));
            CanvasScrollViewer.ScrollToVerticalOffset(Math.Max(0, location.Y - CanvasScrollViewer.ViewportHeight / 2));
        }));
    }

    private static FrameworkElement FindSearchRow(DependencyObject parent, FlowBlockRenderRowViewModel row)
    {
        if (parent is FrameworkElement element && ReferenceEquals(element.DataContext, row))
            return element;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var found = FindSearchRow(VisualTreeHelper.GetChild(parent, index), row);
            if (found != null)
                return found;
        }
        return null;
    }
}
