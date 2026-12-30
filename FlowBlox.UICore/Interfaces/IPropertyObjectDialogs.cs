using FlowBlox.Core.Models.Deletion;

namespace FlowBlox.UICore.Shared.Interfaces;

/// <summary>
/// Provides owned property editing and existing deletion confirmation for generated object controls.
/// </summary>
public interface IPropertyObjectDialogs
{
    Task<bool> EditAsync(object instance, object parent, bool readOnly, bool isNew);
    Task<bool> ConfirmDeleteAsync(DeletionReport report);
}
