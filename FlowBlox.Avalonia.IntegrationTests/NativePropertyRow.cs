using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;

namespace FlowBlox.Avalonia.IntegrationTests;

/// <summary>
/// Synthetic rows exercise validated cell drafts and scalar field references.
/// </summary>
public sealed class NativePropertyRow : FlowBloxReactiveObject
{
    [Display(Name = "Name", Order = 1)]
    [FlowBloxUI(UISelectionButtons.None)]
    public string Name { get; set; } = "New row";

    [Display(Name = "Count", Order = 2)]
    [Range(0, 100)]
    public int Count { get; set; } = 7;

    public override string ToString() => Name;
}
