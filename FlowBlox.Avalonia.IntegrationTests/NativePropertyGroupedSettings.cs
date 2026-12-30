using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;

namespace FlowBlox.Avalonia.IntegrationTests;

/// <summary>
/// Exercises the grouped enum editor and nullable selection contract.
/// </summary>
public sealed class NativePropertyGroupedSettings : FlowBloxReactiveObject
{
    [Display(Name = "Choice")]
    [FlowBloxUI(UISelectionButtons.None)]
    public NativePropertyGroupedChoice? Choice { get; set; } = NativePropertyGroupedChoice.Alpha;
}
