using FlowBlox.Core.Models.Runtime;

namespace FlowBlox.UICore.Avalonia.ViewModels;

public sealed class ProblemTraceDetailsViewModel(ProblemTrace trace)
{
    public ProblemTrace Trace { get; } = trace;
    public string Timestamp => Trace.Timestamp.ToString();
    public string ExceptionText => Trace.Exception?.ToString() ?? string.Empty;
    public bool HasException => Trace.Exception != null;
    public IReadOnlyList<FieldValue> Fields { get; } = trace.FieldValues.OrderByDescending(field => field.ExecutionIndex).ToArray();
    public bool HasFields => Fields.Count > 0;
}
