using Avalonia.Controls;
using FlowBlox.Core.TaskManagement;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.ViewModels;

public sealed class FlowBloxTaskManagementViewModel : FlowBloxTaskManagementViewModelBase
{
    private readonly Window _owner;
    private readonly Func<Task<string>> _selectProject;

    public FlowBloxTaskManagementViewModel(
        Window owner,
        ITaskManagementService? service = null,
        Func<Task<string>>? selectProject = null) : base(service, deferInitialization: true)
    {
        _owner = owner;
        _selectProject = selectProject ?? (async () => await StorageFiles.SelectLocalFileAsync(owner, owner.Title!, ["*.fbprj"]) ?? string.Empty);
    }

    protected override void RequestClose() => _owner.Close();

    protected override Task<string> SelectProjectFileAsync(string initialDirectory) => _selectProject();

    protected override Task OpenLogFileAsync(string path) => DesktopFileEditor.OpenAsync(path);

    protected override void OpenDirectory(string path) => DesktopFileSystem.OpenDirectory(path);
}
