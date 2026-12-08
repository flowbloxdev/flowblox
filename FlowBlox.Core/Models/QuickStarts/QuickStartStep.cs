namespace FlowBlox.Core.Models.QuickStarts;

/// <summary>
/// A setup step with Markdown instructions and optional PNG image data, independent of the UI framework.
/// </summary>
public sealed class QuickStartStep
{
    public QuickStartStep(string headline, string description, byte[]? image)
    {
        Headline = headline;
        Description = description;
        Image = image;
    }

    public string Headline { get; }
    public string Description { get; }
    public byte[]? Image { get; }
}
