using System;
using System.Threading.Tasks;
using System.Windows.Input;
using FlowBlox.Core.Logging;

namespace FlowBlox.AvaloniaDesktop.Commands;

internal sealed class AsyncActionCommand : ICommand
{
    private readonly Func<Task> _execute;
    private bool _isExecuting;

    public AsyncActionCommand(Func<Task> execute)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
    }

    public bool CanExecute(object parameter) => !_isExecuting;

    public async void Execute(object parameter)
    {
        try
        {
            await ExecuteAsync();
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Asynchronous UI command failed.", exception);
        }
    }

    internal async Task ExecuteAsync()
    {
        if (_isExecuting)
            return;

        _isExecuting = true;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        try
        {
            await _execute();
        }
        finally
        {
            _isExecuting = false;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler CanExecuteChanged;
}
