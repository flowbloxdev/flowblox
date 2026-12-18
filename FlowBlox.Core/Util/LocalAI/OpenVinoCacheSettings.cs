using FlowBlox.Core.Constants;
using FlowBlox.Core.Logging;

namespace FlowBlox.Core.Util.LocalAI;

internal static class OpenVinoCacheSettings
{
    internal static string? GetDirectory()
    {
        var options = FlowBloxOptions.GetOptionInstance();
        if (!bool.TryParse(options.GetOption(OptionsConstants.AIOnnxOpenVinoCacheEnabled)?.Value, out var enabled) || !enabled)
            return null;

        var directory = options.GetOption(OptionsConstants.PathsOpenVinoCacheDir)?.Value;
        if (string.IsNullOrWhiteSpace(directory))
            return null;

        try
        {
            return Directory.CreateDirectory(directory).FullName;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn(
                $"Could not prepare the OpenVINO compilation cache at '{directory}'. Continuing without the cache.",
                exception);
            return null;
        }
    }
}
