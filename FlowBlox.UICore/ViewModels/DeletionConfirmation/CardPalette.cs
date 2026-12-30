namespace FlowBlox.UICore.ViewModels.DeletionConfirmation;

public sealed class CardPalette(string cardBackground, string cardBorder, string iconBackground, string statusBackground, string accent)
{
    public string CardBackground { get; } = cardBackground;
    public string CardBorder { get; } = cardBorder;
    public string IconBackground { get; } = iconBackground;
    public string StatusBackground { get; } = statusBackground;
    public string Accent { get; } = accent;
}
