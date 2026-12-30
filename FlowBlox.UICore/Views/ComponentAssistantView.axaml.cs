using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using FlowBlox.AIAssistant.Models;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Views;
using NativeProperties = FlowBlox.UICore.Avalonia.ViewModels.PropertyView.PropertyViewModel;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Binds the existing component assistant to the property's current transaction.
/// </summary>
public partial class ComponentAssistantView : UserControl, IDisposable
{
    private PropertyWindow? _window;
    private NativeProperties? _properties;
    private AIAssistantControl? _control;
    private AssistantComponentContext? _context;
    private AiAssistantDebugView? _debugWindow;
    private double _collapsedWidth;
    private bool _disposed;

    public ComponentAssistantView()
    {
        InitializeComponent();
        var tooltip = PropertyWindowTexts.Get("ComponentAssistant_Toggle");
        ToolTip.SetTip(AssistantToggle, tooltip);
        AutomationProperties.SetName(AssistantToggle, tooltip);
    }

    public bool EditorEnabled => _control?.ViewModel.ChatViewModel.IsBusy != true;
    public event EventHandler? EditorEnabledChanged;

    public void Configure(PropertyWindow window, PropertyWindowArgs args, NativeProperties properties)
    {
        if (args.ReadOnly || !args.DeepCopy || args.Detached ||
            properties.WorkingCopy is not FlowBloxComponent ||
            FlowBloxReactiveObjectHelper.IsReactiveObjectOnly(properties.WorkingCopy))
            return;

        _window = window;
        _properties = properties;
        _properties.WorkingCopyChanged += Properties_WorkingCopyChanged;
        IsVisible = true;
    }

    private void Properties_WorkingCopyChanged(object? sender, EventArgs args)
    {
        ReleaseAssistant();
        if (AssistantToggle.IsChecked == true)
            CreateAssistant();
    }

    private void CreateAssistant()
    {
        if (_control != null || _properties?.WorkingCopy is not FlowBloxComponent component)
            return;

        var registry = FlowBloxRegistryProvider.GetRegistry();
        _context = new AssistantComponentContext(
            component,
            registry,
            () => !_disposed && _properties.HasActiveTransaction &&
                ReferenceEquals(_properties.WorkingCopy, component) &&
                FlowBloxRegistryProvider.IsTransactionActive(registry),
            _properties.AppendWorkingCopy)
        {
            DispatchAsync = operation => Dispatcher.UIThread.InvokeAsync(operation),
            ChangedAsync = () => _properties.RefreshAfterAssistantAsync()
        };
        var model = new AIAssistantViewModel(action => Dispatcher.UIThread.Post(action));
        model.ChatViewModel.ConfigureComponentContext(_context);
        var projectGuid = FlowBloxProjectManager.Instance.ActiveProject?.ProjectGuid ?? Guid.Empty;
        var historyScope = _context.HistoryScope;
        model.ConfigureProjectStateAccess(
            () => new AIAssistantProjectStateSnapshot
            {
                ProjectGuid = projectGuid,
                ComponentScope = historyScope
            },
            _ => Task.FromResult(false));
        model.ChatViewModel.PropertyChanged += Chat_PropertyChanged;
        model.ChatViewModel.DebugToolsRequested += Chat_DebugToolsRequested;
        _control = new AIAssistantControl(model);
        _control.ConfigurationRequested += ConfigurationRequested;
        _control.QuickStartRequested += QuickStartRequested;
        AssistantHost.Content = _control;
        model.NewChatCommand.Execute(null);
    }

    private void Chat_DebugToolsRequested(object? sender, EventArgs args)
    {
        if (_debugWindow != null)
        {
            _debugWindow.Activate();
            return;
        }
        if (_control == null || _window == null)
            return;

        _debugWindow = new AiAssistantDebugView(_control.ViewModel.ChatViewModel)
        {
            Icon = _window.Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        _debugWindow.Closed += (_, _) => _debugWindow = null;
        _debugWindow.Show(_window);
    }

    private async void ConfigurationRequested(object? sender, EventArgs args)
    {
        if (_control == null || _window == null || !EditorEnabled)
            return;

        var model = _control.ViewModel;
        var configuration = model.GetConfiguration(out var error);
        if (!string.IsNullOrWhiteSpace(error))
            return;

        var dialog = new PropertyWindow(new PropertyWindowArgs(configuration, detached: true))
        {
            Icon = _window.Icon,
            Width = 980,
            Height = 760,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        if (await dialog.ShowDialog<bool>(_window) && !_disposed)
            model.SaveConfiguration(configuration, out _);
    }

    private void Chat_PropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(AiAssistantChatViewModel.IsBusy))
            EditorEnabledChanged?.Invoke(this, EventArgs.Empty);
    }

    private async void QuickStartRequested(object? sender, EventArgs args)
    {
        if (_control != null)
        {
            await FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance
                .GetService<FlowBlox.UICore.Shared.Interfaces.IComponentGuidanceService>()
                .ShowAsync(_control.ViewModel.ChatViewModel, force: true);
        }
    }

    private void AssistantToggle_Changed(object? sender, RoutedEventArgs args)
    {
        if (_window == null)
            return;

        var expanded = AssistantToggle.IsChecked == true;
        if (expanded)
        {
            CreateAssistant();
            _collapsedWidth = _window.Bounds.Width;
            var screen = _window.Screens.ScreenFromWindow(_window);
            var scaling = screen?.Scaling ?? _window.RenderScaling;
            var maxWidth = screen?.WorkingArea.Width / scaling ?? double.PositiveInfinity;
            _window.Width = Math.Min(maxWidth, _collapsedWidth + AssistantHost.Width + ResizeHandle.Width);
            if (screen != null)
            {
                var right = _window.Position.X + _window.Width * scaling;
                if (right > screen.WorkingArea.Right)
                {
                    _window.Position = new PixelPoint(
                        (int)(screen.WorkingArea.Right - _window.Width * scaling),
                        _window.Position.Y);
                }
            }
        }
        else if (_collapsedWidth > 0)
        {
            _window.Width = _collapsedWidth;
        }
        DirectionIcon.RenderTransform = new RotateTransform(expanded ? 0 : 180);
        AssistantHost.IsVisible = expanded;
        ResizeHandle.IsVisible = expanded;
    }

    private void ResizeHandle_DragDelta(object? sender, VectorEventArgs args)
    {
        if (_window != null)
        {
            AssistantHost.Width = Math.Clamp(
                AssistantHost.Width - args.Vector.X,
                360,
                Math.Max(360, _window.Bounds.Width - 380));
        }
    }

    private void ReleaseAssistant()
    {
        if (_context != null)
            _context.IsClosed = true;
        _context = null;
        _debugWindow?.Close();
        if (_control != null)
        {
            _control.ConfigurationRequested -= ConfigurationRequested;
            _control.QuickStartRequested -= QuickStartRequested;
            _control.ViewModel.ChatViewModel.DebugToolsRequested -= Chat_DebugToolsRequested;
            _control.ViewModel.ChatViewModel.PropertyChanged -= Chat_PropertyChanged;
            _control.Dispose();
        }
        _control = null;
        AssistantHost.Content = null;
        EditorEnabledChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _disposed = true;
        if (_properties != null)
            _properties.WorkingCopyChanged -= Properties_WorkingCopyChanged;
        ReleaseAssistant();
    }
}
