using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace FlowBlox.UICore.Avalonia.Utilities;

/// <summary>
/// Shared native save handling for content and managed-file exports.
/// </summary>
public static class StorageFiles
{
    public static async Task<string?> SelectLocalFileAsync(TopLevel owner, string title, string[] patterns)
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(title) { Patterns = patterns }]
        });
        using var file = files.FirstOrDefault();
        return file?.TryGetLocalPath();
    }

    public static async Task<bool> SaveBytesAsync(TopLevel owner, string fileName, byte[] content, string? title = null)
    {
        using var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = fileName,
            Title = title
        });
        if (file == null)
            return false;
        await using var stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await stream.WriteAsync(content);
        return true;
    }
}
