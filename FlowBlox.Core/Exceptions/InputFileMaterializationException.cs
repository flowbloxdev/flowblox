using System.IO;
using System.ComponentModel;
using System.Security;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.Core.Exceptions;

public sealed class InputFileMaterializationException : IOException
{
    public string? InputDirectory { get; }
    public string? RelativePath { get; }

    public InputFileMaterializationException(string? inputDirectory, string? relativePath, Exception innerException)
        : base(GetCauseMessage(innerException, inputDirectory, relativePath), innerException)
    {
        InputDirectory = inputDirectory;
        RelativePath = relativePath;
    }

    public static string GetCauseMessage(Exception exception, string? inputDirectory = null, string? relativePath = null)
    {
        var cause = exception.GetBaseException();
        var code = cause is Win32Exception native ? native.NativeErrorCode : cause.HResult & 0xFFFF;
        var key = cause switch
        {
            UnauthorizedAccessException or SecurityException => "AccessDenied",
            IOException or Win32Exception when code is 5 => "AccessDenied",
            IOException or Win32Exception when code is 32 or 33 => "FileInUse",
            IOException or Win32Exception when code is 39 or 112 => "DiskFull",
            ArgumentException or NotSupportedException or PathTooLongException => "InvalidPath",
            _ => "MaterializationFailed"
        };

        var path = inputDirectory ?? string.Empty;
        if (!string.IsNullOrEmpty(relativePath))
            path += Environment.NewLine + relativePath;

        return string.Format(FlowBloxResourceUtil.GetLocalizedString($"InputFileMaterializationException_{key}"), path);
    }
}
