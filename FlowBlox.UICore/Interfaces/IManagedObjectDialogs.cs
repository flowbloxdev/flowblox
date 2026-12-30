using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.Deletion;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface IManagedObjectDialogs
{
    Task<bool> EditAsync(IManagedObject managedObject, bool readOnly, bool isNew);
    Task<bool> ConfirmDeleteAsync(DeletionReport report);
}
