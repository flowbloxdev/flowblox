namespace FlowBlox.Integrations.Models;

public sealed class SkillResult
{
    public string Kind { get; set; } = string.Empty;
    public string? MessageCode { get; set; }
    public List<string> MessageArguments { get; set; } = [];
    public string Speech { get; set; } = string.Empty;
    public string? ComparisonCode { get; set; }
    public string? DialogId { get; set; }
    public string? FieldName { get; set; }
    public string? AnswerType { get; set; }
    public string? ExecutionId { get; set; }
    public List<string> Commands { get; set; } = [];
}