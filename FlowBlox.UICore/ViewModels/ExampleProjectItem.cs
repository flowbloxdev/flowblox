namespace FlowBlox.UICore.ViewModels;

public sealed class ExampleProjectItem(string name, string description, DateTime createdAt, string projectFile)
{
    public string Name { get; } = name;
    public string Description { get; } = description;
    public DateTime CreatedAt { get; } = createdAt;
    public string ProjectFile { get; } = projectFile;
}
