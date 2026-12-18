namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Separates native GPU and runtime checks from provider selection.
/// </summary>
public interface IOnnxHardwareProbe
{
    bool SupportsCuda();
    bool SupportsOpenVino();
    bool SupportsDirectMl();
}
