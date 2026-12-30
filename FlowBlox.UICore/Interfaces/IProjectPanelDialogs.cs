using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.FlowBlocks.Base;

namespace FlowBlox.UICore.Shared.Interfaces;

/// <summary>
/// Keeps existing component editors and insight windows at the desktop host boundary.
/// </summary>
public interface IProjectPanelDialogs : IManagedObjectDialogs
{
    Task EditComponentAsync(object target, bool readOnly, string property, FlowBloxReactiveObject instance, object parent);

    Task EditUserFieldsAsync(bool readOnly, string property);

    Task ShowInsightAsync(BaseFlowBlock flowBlock, bool output);

    Task ShowGenerationAsync(BaseFlowBlock flowBlock);

    Task ShowLocalAISetupAsync(FlowBlox.Core.Models.Project.FlowBloxProject project, BaseFlowBlock flowBlock);

    Task<bool> AssignFlowBlockNameAsync(BaseFlowBlock flowBlock);
}
