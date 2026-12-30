#nullable enable

using FlowBlox.Core.Models.Components;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface IUnusedRequiredFieldsDialogService
{
    Task<IReadOnlyList<FieldElement>?> ShowAsync(IEnumerable<FieldElement> fields);
}
