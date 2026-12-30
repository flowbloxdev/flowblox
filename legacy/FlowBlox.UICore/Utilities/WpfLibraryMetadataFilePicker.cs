using System.Windows;
using Microsoft.Win32;

namespace FlowBlox.UICore.Utilities;

internal static class WpfLibraryMetadataFilePicker
{
    public static Task<string> SelectAsync(Window owner)
    {
        var picker = new OpenFileDialog
        {
            Filter = "DLL files (*.dll)|*.dll|All files (*.*)|*.*",
            CheckFileExists = true
        };
        return Task.FromResult(picker.ShowDialog(owner) == true ? picker.FileName : null);
    }
}
