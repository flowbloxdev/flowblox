namespace FlowBlox.Core.Models.FlowBlocks.AI;

internal sealed class FlowBloxRuntimeModelState
{
    internal FlowBloxRuntimeModelState(bool allowMultipleModels)
    {
        AllowMultipleModels = allowMultipleModels;
    }

    internal bool AllowMultipleModels { get; }
    internal object Gate { get; } = new();
    internal List<FlowBloxRuntimeModelRegistration> Models { get; } = [];
}
