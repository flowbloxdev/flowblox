using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using Texts = FlowBlox.UICore.Resources.ClassResources.InputDirectoryErrorReporter;

namespace FlowBlox.UICore.Utilities;

public static class InputDirectoryErrorReporter
{
    public static void Show(Exception exception, string? directory = null, bool projectOpened = false)
    {
        if (exception is not InputFileMaterializationException)
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to prepare or open an input directory.", exception);

        var title = Text(projectOpened ? "ProjectOpenedTitle" : "Title");
        var message = GetMessage(exception, directory);
        if (projectOpened)
            message = Text("ProjectOpened") + Environment.NewLine + Environment.NewLine + message;

        FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()
            .ShowMessageBox(message, title, FlowBloxMessageBoxTypes.Error);
    }

    public static string GetMessage(Exception exception, string? directory = null)
    {
        var message = exception is InputFileMaterializationException
            ? exception.Message
            : InputFileMaterializationException.GetCauseMessage(exception, directory);

        return message + Environment.NewLine + Environment.NewLine + Text("LogHint");
    }

    private static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(Texts));
}
