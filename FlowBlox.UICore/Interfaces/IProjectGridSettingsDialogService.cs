using FlowBlox.Core.Models.Project;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface IProjectGridSettingsDialogService
{
    Task<bool> ShowAsync(FlowBloxProject project);
}
