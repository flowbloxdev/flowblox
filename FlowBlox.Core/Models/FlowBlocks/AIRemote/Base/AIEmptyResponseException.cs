using System.Globalization;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;

/// <summary>
/// Stops processing when a provider returns no answer text, preserving its diagnostic and measured usage.
/// </summary>
public sealed class AIEmptyResponseException : InvalidOperationException
{
    public AIEmptyResponseException(string providerName, string? stopReason, string? providerError = null)
        : base(string.IsNullOrWhiteSpace(providerError) ? CreateMessage(providerName, stopReason) : providerError)
    {
    }

    private static string CreateMessage(string providerName, string? stopReason)
    {
        var reason = string.IsNullOrWhiteSpace(stopReason)
            ? FlowBloxResourceUtil.GetLocalizedString("AIProvider_EmptyResponse_UnknownReason", typeof(FlowBloxTexts))
            : stopReason;
        return string.Format(
            CultureInfo.CurrentCulture,
            FlowBloxResourceUtil.GetLocalizedString("AIProvider_EmptyResponse", typeof(FlowBloxTexts)),
            providerName,
            reason);
    }
}
