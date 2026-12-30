using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class RuntimeViewControl : UserControl, IDisposable
{
    private readonly RuntimeLogAppender _log;
    public RuntimeViewModel ViewModel { get; private set; } = null!;

    public RuntimeViewControl()
    {
        InitializeComponent();
        _log = new RuntimeLogAppender(LogOutput, LogScroll);
        DebuggingStepTimeunitSlider.AddHandler(Thumb.DragCompletedEvent, Speed_DragCompleted);
    }

    public RuntimeViewControl(Action<string> openFile, Action<Action> dispatch) : this()
    {
        ViewModel = new RuntimeViewModel(openFile, dispatch);
        DataContext = ViewModel;
    }

    public void Append(string message, FlowBloxLogLevel level) => _log.Append(message, level);
    public void InitializeRuntime(BaseRuntime runtime) => ViewModel.InitializeRuntime(runtime);
    public void ContinueExecutionByUser() => ViewModel.ContinueExecutionByUser();
    public void PauseExecutionByUser() => ViewModel.PauseExecutionByUser();
    public void StopExecutionByUser() => ViewModel.StopExecutionByUser();
    private void Clear_Click(object? sender, RoutedEventArgs e) => _log.Clear();
    private void Speed_DragCompleted(object? sender, VectorEventArgs e) => CommitSpeed();
    private void Speed_PointerReleased(object? sender, PointerReleasedEventArgs e) => CommitSpeed();

    private void Speed_KeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown)
            CommitSpeed();
    }

    private void CommitSpeed()
    {
        if (ViewModel != null)
            ViewModel.DebuggingStepTimeunit = DebuggingStepTimeunitSlider.Value;
    }

    public void Dispose()
    {
        _log.Dispose();
        ViewModel?.Dispose();
    }
}
