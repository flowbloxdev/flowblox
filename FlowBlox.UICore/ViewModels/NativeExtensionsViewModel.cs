using Avalonia.Controls;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.ViewModels;

public sealed class ExtensionsViewModel : ExtensionsViewModelBase
{
    private readonly Window _owner;
    private readonly Func<Task<string>> _selectLibrary;
    private readonly Action<string> _restart;

    public ExtensionsViewModel(
        Window owner,
        Action<string> restart,
        FlowBloxProject? project,
        Action<FlowBloxProject>? prepare,
        Action<FlowBloxProject>? restore,
        bool loadRemoteData,
        Func<Task<string>>? selectLibrary = null) : base(project, prepare, restore, loadRemoteData)
    {
        _owner = owner;
        _restart = restart;
        _selectLibrary = selectLibrary ?? (async () => await StorageFiles.SelectLocalFileAsync(owner, owner.Title!, ["*.dll"]) ?? string.Empty);
    }

    protected override void RequestClose() => _owner.Close();

    protected override Task<string> SelectLibraryAsync() => _selectLibrary();

    protected override void Restart(string argument) => _restart(argument);
}
