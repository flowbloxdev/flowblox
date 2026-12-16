namespace FlowBlox.Core.Models.Project;

public enum ProjectChangeReason
{
    ContentChanged,
    Undo,
    Redo,
    HistoryReset,
    ContentReplaced,
    ExternalWrite
}
