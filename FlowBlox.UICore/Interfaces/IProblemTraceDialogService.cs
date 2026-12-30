using FlowBlox.Core.Models.Runtime;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface IProblemTraceDialogService
{
    Task ShowProblemTraceAsync(ProblemTrace problemTrace);
}
