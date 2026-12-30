using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Shared.Interfaces;

namespace FlowBlox.AvaloniaDesktop.Services;

internal sealed class ComponentFilePicker(IOwnerService owners) : IComponentFilePicker
{
    public async Task<string> PickAsync(string title = null, string[] patterns = null)
    {
        var storage = owners.GetCurrentOwner().StorageProvider;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            FileTypeFilter = patterns == null ? null : [new FilePickerFileType(title) { Patterns = patterns }]
        });
        using var file = System.Linq.Enumerable.SingleOrDefault(files);
        return file?.TryGetLocalPath();
    }

    public Task<bool> SaveAsync(string fileName, byte[] content) =>
        StorageFiles.SaveBytesAsync(owners.GetCurrentOwner(), fileName, content);
}
