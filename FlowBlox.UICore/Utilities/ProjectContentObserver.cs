using System.ComponentModel;
using System.Windows.Threading;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Logging;

namespace FlowBlox.UICore.Utilities;

/// <summary>
/// Coalesces direct component/nested edits that do not pass through editor action history.
/// Runtime notifications are excluded; persistence still uses explicit save checkpoints.
/// </summary>
public sealed class ProjectContentObserver : IDisposable
{
    private readonly FlowBloxProject _project;
    private readonly Func<bool> _canTrack;
    private readonly DispatcherTimer _timer;
    private readonly HashSet<FlowBloxReactiveObject> _observed = new();
    private bool _disposed;
    private bool _refreshQueued;

    public ProjectContentObserver(FlowBloxProject project, Func<bool> canTrack)
    {
        _project = project;
        _canTrack = canTrack;
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(150)
        };
        _timer.Tick += Flush;
        project.State.PropertyChanged += StateChanged;
        project.FlowBloxRegistry.OnFlowBlockAdded += RegistryChanged;
        project.FlowBloxRegistry.OnFlowBlockRemoved += RegistryChanged;
        project.FlowBloxRegistry.OnManagedObjectAdded += RegistryChanged;
        project.FlowBloxRegistry.OnManagedObjectRemoved += RegistryChanged;
        SubscribeComponents();
    }

    private void StateChanged(object sender, PropertyChangedEventArgs args)
    {
        if (_disposed || _refreshQueued || !_canTrack())
            return;
        _refreshQueued = true;
        _timer.Dispatcher.BeginInvoke(new Action(() =>
        {
            _refreshQueued = false;
            if (!_disposed && _canTrack())
                SubscribeComponents();
        }));
    }

    private void RegistryChanged(object args) => Queue();
    private void ComponentChanged(object sender, PropertyChangedEventArgs args) => Queue();

    private void Queue()
    {
        if (_disposed || !_canTrack())
            return;
        _timer.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_disposed)
                _timer.Start();
        }));
    }

    private void SubscribeComponents()
    {
        foreach (var item in _observed)
            item.PropertyChanged -= ComponentChanged;
        _observed.Clear();
        var roots = _project.FlowBloxRegistry.GetFlowBlocks().OfType<FlowBloxReactiveObject>()
            .Concat(_project.FlowBloxRegistry.GetManagedObjects().OfType<FlowBloxReactiveObject>());
        foreach (var item in roots.SelectMany(root => root.GetNestedReactiveObjects().Prepend(root)))
        {
            if (_observed.Add(item))
                item.PropertyChanged += ComponentChanged;
        }
    }

    private void Flush(object sender, EventArgs args)
    {
        _timer.Stop();
        if (_disposed || !_canTrack())
            return;
        try
        {
            SubscribeComponents();
            _project.State.NotifyChange();
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to compare project content after an editor change.", exception);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= Flush;
        _project.State.PropertyChanged -= StateChanged;
        _project.FlowBloxRegistry.OnFlowBlockAdded -= RegistryChanged;
        _project.FlowBloxRegistry.OnFlowBlockRemoved -= RegistryChanged;
        _project.FlowBloxRegistry.OnManagedObjectAdded -= RegistryChanged;
        _project.FlowBloxRegistry.OnManagedObjectRemoved -= RegistryChanged;
        foreach (var item in _observed)
            item.PropertyChanged -= ComponentChanged;
        _observed.Clear();
    }
}
