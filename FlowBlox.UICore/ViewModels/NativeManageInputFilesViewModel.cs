using Avalonia.Controls;
using Avalonia.Platform.Storage;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Models;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.Avalonia.Utilities;

namespace FlowBlox.UICore.Avalonia.ViewModels;

public sealed class ManageInputFilesViewModel(Window owner, FlowBloxProject project, bool readOnly)
    : global::FlowBlox.UICore.ViewModels.ManageInputFilesViewModelBase(project, readOnly)
{
    protected override void RequestClose() => owner.Close(false);
    protected override void OpenDirectory(string directory) => DesktopFileSystem.OpenDirectory(directory);
    protected override void RevealFile(string path) => DesktopFileSystem.RevealFile(path);

    protected override async Task<InputFileContent?> ReadUploadAsync()
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false });
        var file = files.FirstOrDefault();
        if (file == null)
            return null;
        using (file)
        await using (var stream = await file.OpenReadAsync())
        {
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            return new InputFileContent { FileName = file.Name, Content = buffer.ToArray() };
        }
    }

    protected override Task<bool> WriteDownloadAsync(string fileName, byte[] content) =>
        StorageFiles.SaveBytesAsync(owner, fileName, content);

    protected override async Task<FlowBloxInputFileSource?> SelectInheritanceSourceAsync(IEnumerable<FlowBloxInputFileSource> sources)
    {
        var result = await FlowBloxServiceLocator.Instance.GetService<IGenericSelectionDialogService>().ShowAsync(
            InputFilesTexts.Get("Title_InheritInputFile"), InputFilesTexts.Get("Description_InheritInputFile"),
            new GenericSelectionHandler<FlowBloxInputFileSource>(sources, source => source.DisplayName));
        return result?.Value as FlowBloxInputFileSource;
    }

    protected override void ShowNotification(string message) =>
        _ = FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()
            .ShowMessageBoxAsync(message, InputFilesTexts.Get("Header_Title_Main"), FlowBloxMessageBoxTypes.Information);

    protected override void ShowError(string message, string details) =>
        _ = FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()
            .ShowMessageBoxAsync(ApiErrorMessageHelper.BuildErrorMessage(message, details),
                InputFilesTexts.Get("Header_Title_Main"), FlowBloxMessageBoxTypes.Error);
}
