using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project.Launcher;
using MahApps.Metro.IconPacks;

namespace FlowBlox.UICore.ViewModels;

public sealed class ProjectInputConfigurationItem(
    ProjectInputConfiguration configuration,
    IEnumerable<FieldElement> fields) : ProjectInputConfigurationItemBase(configuration, fields)
{
    public PackIconMaterialKind IconKind => Configuration.IsReadOnly
        ? PackIconMaterialKind.LockOutline
        : PackIconMaterialKind.CogOutline;
}
