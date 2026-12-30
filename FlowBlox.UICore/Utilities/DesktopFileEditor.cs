using System.Diagnostics;
using FlowBlox.Core;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Preserves the existing configured-editor or system-application choice without a WPF owner.
/// </summary>
public static class DesktopFileEditor
{
    public static async Task OpenAsync(string path)
    {
        if (!File.Exists(path))
            return;
        var selection = new GenericSelectionHandler<FileOpenMode>(Enum.GetValues<FileOpenMode>(), mode => mode.GetDisplayName());
        var selected = await FlowBloxServiceLocator.Instance.GetService<IGenericSelectionDialogService>().ShowAsync(
            FlowBloxResourceUtil.GetLocalizedString("FileOpenMode_Dialog_Title", typeof(FlowBloxTexts)),
            FlowBloxResourceUtil.GetLocalizedString("FileOpenMode_Dialog_Message", typeof(FlowBloxTexts)),
            selection);
        if (selected == null)
            return;
        if (selected.Value is not FileOpenMode.FlowBloxEditor)
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return;
        }

        await OpenUsingEditorAsync(path);
    }

    public static async void OpenUsingEditor(string value, string subject)
    {
        var path = Path.Combine(Path.GetTempPath(), "FlowBlox", $"{IOUtil.GetValidFileName(subject)}.txt");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, value);
            await OpenUsingEditorAsync(path);
        }
        catch (Exception exception)
        {
            FlowBlox.Core.Logging.FlowBloxLogManager.Instance.GetLogger().Error("Failed to open text in the configured editor.", exception);
        }
    }

    public static async void OpenUsingEditor(string path)
    {
        if (File.Exists(path))
            await OpenUsingEditorAsync(path);
    }

    private static async Task OpenUsingEditorAsync(string path)
    {
        var executable = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.EditorDefaultPath).Value;
        if (!File.Exists(executable))
        {
            await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
                string.Format(OptionsTexts.Get("EditorPathError_Message"), executable),
                OptionsTexts.Get("EditorPathError_Title"),
                FlowBloxMessageBoxTypes.Information);
            return;
        }
        var start = new ProcessStartInfo(executable) { UseShellExecute = false };
        start.ArgumentList.Add(path);
        Process.Start(start);
    }
}
