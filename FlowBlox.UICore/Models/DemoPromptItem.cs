namespace FlowBlox.UICore.ViewModels;

public sealed class DemoPromptItem(string title, string content, DateTime createdAt)
{
    public string Title { get; } = title;

    public string Content { get; } = content;

    public DateTime CreatedAt { get; } = createdAt;
}
