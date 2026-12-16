namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxModelSetupException : Exception
{
    internal OnnxModelSetupException(Exception innerException)
        : base(innerException.Message, innerException)
    {
    }
}
