#nullable enable

namespace FlowBlox.UICore.Shared.Interfaces;

public interface IDemoPromptsDialogService
{
    Task<string?> ShowDemoPromptsAsync();
}
