#nullable enable

using FlowBlox.UICore.Utilities;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface IGenericSelectionDialogService
{
    Task<DisplayItem?> ShowAsync(string title, string description, GenericSelectionHandler selection);
}
