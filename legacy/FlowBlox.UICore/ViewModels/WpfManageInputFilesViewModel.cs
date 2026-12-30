using System.Windows;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Shared.Models;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.Utilities;
using MahApps.Metro.Controls;
using Microsoft.Win32;

namespace FlowBlox.UICore.ViewModels;

public sealed class ManageInputFilesViewModel : ManageInputFilesViewModelBase
{
    private readonly Window _owner;

    public ManageInputFilesViewModel(Window owner, FlowBloxProject project, bool isReadOnly = false)
        : base(project, isReadOnly)
    {
        _owner = owner;
        _owner.Closed += (_, _) => Dispose();
        _owner.Closing += (_, args) => args.Cancel = IsBusy;
    }

    protected override void RequestClose() => _owner.Close();
    protected override void OpenDirectory(string directory) => DesktopFileSystem.OpenDirectory(directory);
    protected override void RevealFile(string path) => DesktopFileSystem.RevealFile(path);

    protected override Task<InputFileContent> ReadUploadAsync()
    {
        var picker = new OpenFileDialog();
        return Task.FromResult(picker.ShowDialog(_owner) == true
            ? new InputFileContent { FileName = System.IO.Path.GetFileName(picker.FileName), Content = System.IO.File.ReadAllBytes(picker.FileName) }
            : null);
    }

    protected override Task<bool> WriteDownloadAsync(string fileName, byte[] content)
    {
        var picker = new SaveFileDialog { FileName = fileName };
        if (picker.ShowDialog(_owner) != true)
            return Task.FromResult(false);
        System.IO.File.WriteAllBytes(picker.FileName, content);
        return Task.FromResult(true);
    }

    protected override Task<FlowBloxInputFileSource> SelectInheritanceSourceAsync(IEnumerable<FlowBloxInputFileSource> sources)
    {
        var dialog = new Views.MultiValueSelectionDialog(InputFilesTexts.Get("Title_InheritInputFile"),
            InputFilesTexts.Get("Description_InheritInputFile"), new GenericSelectionHandler<FlowBloxInputFileSource>(sources, source => source.DisplayName))
        {
            Owner = _owner
        };
        return Task.FromResult(dialog.ShowDialog() == true ? dialog.SelectedItem?.Value as FlowBloxInputFileSource : null);
    }

    protected override void ShowNotification(string message) =>
        _ = MessageBoxHelper.ShowMessageBoxAsync(_owner as MetroWindow, MessageBoxType.Notification, message);

    protected override void ShowError(string message, string details) =>
        _ = MessageBoxHelper.ShowMessageBoxAsync(_owner as MetroWindow, MessageBoxType.Error,
            ApiErrorMessageHelper.BuildErrorMessage(message, details));
}
