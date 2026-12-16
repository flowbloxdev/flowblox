namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxRemoteException : Exception
{
    internal OnnxRemoteException(string message, string? originalType, string? details)
        : base(message)
    {
        OriginalType = originalType;
        Details = details;
    }

    internal string? OriginalType { get; }
    internal string? Details { get; }

    public override string ToString() =>
        base.ToString() + Environment.NewLine + $"Remote ONNX exception ({OriginalType}):" + Environment.NewLine + Details;
}
