using System.Diagnostics;
using System.Windows;
using FlowBlox.UICore.Utilities;
using Microsoft.Win32;

namespace FlowBlox.UICore.ViewModels;

public sealed class FlowBloxTaskManagementViewModel : FlowBloxTaskManagementViewModelBase
{
    private readonly Window _owner;

    public FlowBloxTaskManagementViewModel(Window owner)
    {
        _owner = owner;
        owner.Closed += (_, _) => Dispose();
    }

    protected override void RequestClose() => _owner.Close();

    protected override Task<string> SelectProjectFileAsync(string initialDirectory)
    {
        var picker = new OpenFileDialog
        {
            Filter = "FlowBlox Project (*.fbprj)|*.fbprj|All files (*.*)|*.*",
            InitialDirectory = initialDirectory
        };
        return Task.FromResult(picker.ShowDialog(_owner) == true ? picker.FileName : null);
    }

    protected override Task OpenLogFileAsync(string path) => FlowBloxEditingHelper.OpenFileWithSelectionAsync(path, _owner);

    protected override void OpenDirectory(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
}
