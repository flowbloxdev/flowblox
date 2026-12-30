using System.Diagnostics;
using System.Windows;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.UICore.ViewModels;

public sealed class ExtensionsViewModel : ExtensionsViewModelBase
{
    private readonly Window _owner;

    public ExtensionsViewModel() { }

    public ExtensionsViewModel(
        Window owner,
        FlowBloxProject project = null,
        Action<FlowBloxProject> prepare = null,
        Action<FlowBloxProject> restore = null,
        bool loadRemoteData = true) : base(project, prepare, restore, loadRemoteData)
    {
        _owner = owner;
        owner.Closed += (_, _) => Dispose();
    }

    protected override void RequestClose() => _owner?.Close();

    protected override Task<string> SelectLibraryAsync() => WpfLibraryMetadataFilePicker.SelectAsync(_owner);

    protected override void Restart(string argument)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath);
        start.ArgumentList.Add(argument);
        Process.Start(start);
        Environment.Exit(0);
    }
}
