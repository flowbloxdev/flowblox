using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.ViewModels.ComponentLibrary;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ComponentLibraryViewControl : UserControl, IDisposable
{
    private PointerPressedEventArgs? _press;
    private Point _origin;
    private ComponentLibraryNodeViewModel? _dragNode;
    public ComponentLibraryViewModel ViewModel { get; private set; } = null!;

    public ComponentLibraryViewControl()
    {
        InitializeComponent();
        LibraryTreeView.AddHandler(PointerPressedEvent, Tree_PointerPressed, global::Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
    }

    public ComponentLibraryViewControl(Action<Action> dispatch) : this()
    {
        ViewModel = new ComponentLibraryViewModel(dispatch);
        DataContext = ViewModel;
    }

    private void Tree_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(LibraryTreeView).Properties.IsLeftButtonPressed || !ViewModel.IsLibraryEnabled)
            return;

        var item = (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<TreeViewItem>().FirstOrDefault();
        _dragNode = item?.DataContext as ComponentLibraryNodeViewModel;
        _press = e;
        _origin = e.GetPosition(LibraryTreeView);
    }

    private async void Tree_PointerMoved(object? sender, PointerEventArgs e)
    {
        var press = _press;
        var node = _dragNode;
        var position = e.GetPosition(LibraryTreeView);
        if (press == null || node?.FlowBlock == null || !ViewModel.IsLibraryEnabled ||
            !e.GetCurrentPoint(LibraryTreeView).Properties.IsLeftButtonPressed ||
            (Math.Abs(position.X - _origin.X) < 4 && Math.Abs(position.Y - _origin.Y) < 4))
            return;

        _press = null;
        _dragNode = null;
        using var data = FlowBlockDragData.Create(node.FlowBlock.GetType());
        await DragDrop.DoDragDropAsync(press, data, DragDropEffects.Copy);
    }

    private void Tree_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _press = null;
        _dragNode = null;
    }

    public void Dispose()
    {
        _press = null;
        _dragNode = null;
        ViewModel?.Dispose();
    }
}
