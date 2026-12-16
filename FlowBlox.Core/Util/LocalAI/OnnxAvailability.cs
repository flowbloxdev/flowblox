using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Services;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Rejects local ONNX operations before model validation or native initialization in portable packages.
/// </summary>
public static class OnnxAvailability
{
    public static void EnsureAvailable(BaseFlowBlock? block = null, BaseRuntime? runtime = null, Enum? notification = null)
    {
        if (ApplicationStateService.Current.SupportsLocalOnnx)
            return;

        var exception = new PlatformNotSupportedException(
            FlowBloxResourceUtil.GetLocalizedString("Portable_OnnxUnavailable", typeof(FlowBloxTexts)));

        if (block != null &&
            runtime != null &&
            notification != null)
        {
            block.CreateNotification(runtime, notification, exception);
        }

        throw exception;
    }
}
