using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.Avalonia.IntegrationTests;

/// <summary>
/// Exercises typed choice projection, source updates and dynamic suggestion/password modes.
/// </summary>
public sealed class NativePropertyChoiceSettings : FlowBloxReactiveObject
{
    [Display(Name = "Choice")]
    [FlowBloxUI(UISelectionButtons.None)]
    [Required]
    [FlowBloxComboBox(SelectionValueMember = nameof(DisplayItem.Value), DropDownModeMethod = nameof(GetMode))]
    [FlowBloxItemsSource(Method = nameof(GetChoices), DisplayMember = nameof(DisplayItem.DisplayName))]
    [FlowBloxTextBox(IsPasswordMethod = nameof(IsMasked))]
    public string Choice { get; set; } = "one";

    public ObservableCollection<DisplayItem> Choices { get; } = new()
    {
        new DisplayItem { Value = "one", DisplayName = "First" },
        new DisplayItem { Value = "two", DisplayName = "Second" }
    };

    public bool Suggest { get; set; }
    public bool Mask { get; set; }
    public DropDownMode GetMode() => Suggest ? DropDownMode.Suggestion : DropDownMode.SelectionOnly;
    public bool IsMasked() => Mask;
    public ObservableCollection<DisplayItem> GetChoices() => Choices;
    public void Publish(string propertyName) => OnPropertyChanged(propertyName);
}
