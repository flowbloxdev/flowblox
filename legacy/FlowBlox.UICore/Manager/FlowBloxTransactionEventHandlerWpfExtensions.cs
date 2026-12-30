using System.ComponentModel;
using FlowBlox.UICore.Enums;
using MahApps.Metro.Controls;

namespace FlowBlox.UICore.Manager;

/// <summary>
/// Retains WPF close-result behavior around the shared transaction lifecycle.
/// </summary>
public static class FlowBloxTransactionEventHandlerWpfExtensions
{
    public static void HandleClosing(this FlowBloxTransactionEventHandler transaction, object sender, CancelEventArgs args)
    {
        transaction.Rollback();
        var window = sender as MetroWindow;
        if (window != null && window.DialogResult != true && transaction.CommitStatus != PropertyWindowCommitStatus.None)
            window.DialogResult = true;
    }
}
