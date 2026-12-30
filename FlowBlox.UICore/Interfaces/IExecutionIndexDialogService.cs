namespace FlowBlox.UICore.Shared.Interfaces;

/// <summary>
/// Opens the native execution index editor.
/// Null cancels; -1 removes the configured index.
/// </summary>
public interface IExecutionIndexDialogService
{
    Task<int?> ShowAsync(int executionIndex);
}
