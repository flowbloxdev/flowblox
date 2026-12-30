using FlowBlox.Core.Models.FlowBlocks.Base;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface INotificationSettingsDialogService
{
    Task ShowNotificationSettingsAsync(BaseFlowBlock flowBlock);
}
