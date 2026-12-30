using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;

namespace FlowBlox.Avalonia.IntegrationTests;

/// <summary>
/// Keeps configured text separate from its displayed fallback for native document-update checks.
/// </summary>
public sealed class NativePropertyCodeSettings : FlowBloxReactiveObject
{
    private string _code = "select 1;";

    [Display(Name = "Code")]
    [FlowBloxUI(UISelectionButtons.None, Maximize = true)]
    [FlowBloxTextBox(IsCodingMode = true, IsMultilineMember = nameof(Multiline),
        SyntaxHighlightingMember = nameof(Language), DefaultValueMember = nameof(Fallback))]
    public string Code
    {
        get => string.IsNullOrEmpty(_code) ? Fallback : _code;
        set => _code = value;
    }

    public string RawCode => _code;
    public string Language { get; set; } = "FlowBlox.UICore.Resources.Highlighting.SQL.xshd";
    public string Fallback { get; set; } = "select 0;";
    public bool Multiline { get; set; } = true;
    public void Publish(string propertyName) => OnPropertyChanged(propertyName);
}
