namespace FlowBlox.Integrations.Models;

public sealed class SpeechParameter
{
    public string FieldName { get; set; } = string.Empty;
    public string Question { get; set; } = string.Empty;
    public string AnswerType { get; set; } = "text";
    public bool AllowInput { get; set; }
}