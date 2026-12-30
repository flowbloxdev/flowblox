using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Testing;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface ITestDefinitionDialogs : IManagedObjectDialogs
{
    Task<bool> EditTestAsync(FlowBloxTestDefinition definition, BaseFlowBlock currentFlowBlock);
}
