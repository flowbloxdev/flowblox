using System;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;

namespace FlowBlox.Avalonia.IntegrationTests;

/// <summary>
/// Synthetic annotated inputs for native property editing and dependency transitions.
/// </summary>
[FlowBloxUIGroup("Hidden", hide: true)]
[FlowBloxSpecialExplanation("Inline test explanation.\n\n$$CONTINUE$$\n\n# Full test explanation")]
public sealed class NativePropertySettings : FlowBloxReactiveObject
{
    [Display(Name = "Count", Order = 1)]
    [FlowBloxUI(UISelectionButtons.None)]
    [Range(0, 100)]
    public int Count { get; set; } = 7;

    [Display(Name = "Ratio", Order = 2)]
    [FlowBloxUI(UISelectionButtons.None)]
    public double Ratio { get; set; } = 1.5;

    [Display(Name = "Optional count", Order = 3)]
    [FlowBloxUI(UISelectionButtons.None)]
    public long? OptionalCount { get; set; } = 8;

    [Display(Name = "Enabled", Order = 4)]
    [FlowBloxUI(UISelectionButtons.None)]
    public bool? Enabled { get; set; }

    [Display(Name = "Choice", Order = 5)]
    [FlowBloxUI(UISelectionButtons.None)]
    public DayOfWeek? Choice { get; set; } = DayOfWeek.Monday;

    [Display(Name = "Date", Order = 6)]
    [FlowBloxUI(UISelectionButtons.None)]
    public DateTime? Date { get; set; } = new DateTime(2026, 12, 2);

    [Display(Name = "Details", Order = 7)]
    [ActivationCondition(MemberName = nameof(Enabled), Value = true)]
    [FlowBloxUI(UISelectionButtons.None, ReadOnlyMethod = nameof(IsLocked))]
    [DependsOnProperty(MemberName = nameof(Enabled))]
    public string Details { get; set; } = "Draft";

    [Display(Name = "Secret", Order = 8)]
    [FlowBloxUI(UISelectionButtons.None)]
    [FlowBloxTextBox(IsPasswordMethod = nameof(IsLocked))]
    public string Secret { get; set; } = "Example";

    [Display(Name = "Hidden", GroupName = "Hidden")]
    public string Hidden { get; set; } = "Hidden";

    [Display(Name = "Read only", Order = 9)]
    [FlowBloxUI(UISelectionButtons.None)]
    public string ReadOnly => "Read only";

    public bool Locked { get; set; }
    public bool IsLocked() => Locked;

    public void Publish(string propertyName) => OnPropertyChanged(propertyName);
}
