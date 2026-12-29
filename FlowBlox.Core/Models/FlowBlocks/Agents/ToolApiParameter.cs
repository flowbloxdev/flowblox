using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Util.DeepCopier;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Agents;

public sealed class ToolApiParameter : FlowBloxReactiveObject
{
    private FieldElement _field;

    [Required]
    [Display(Name = "ToolApiParameter_Name", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    public string Name { get; set; }

    [Display(Name = "ToolApiParameter_Type", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    [FlowBloxUI(UISelectionButtons.None, ReadOnly = true)]
    [JsonIgnore, DeepCopierIgnore]
    public FieldTypes? Type => Field?.FieldType?.FieldType;

    [Display(Name = "ToolApiParameter_IsArray", Description = "ToolApiParameter_IsArray_Tooltip",
        ResourceType = typeof(FlowBloxTexts), Order = 2)]
    public bool IsArray { get; set; }

    [Display(Name = "ToolApiParameter_IsRequired", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public bool IsRequired { get; set; }

    [Display(Name = "ToolApiParameter_Description", ResourceType = typeof(FlowBloxTexts), Order = 4)]
    public string Description { get; set; }

    [Required]
    [Display(Name = "Global_FieldElement", ResourceType = typeof(FlowBloxTexts), Order = 5)]
    [FlowBloxAssociation(Operations = UIOperations.Create | UIOperations.Edit | UIOperations.Delete)]
    public FieldElement Field
    {
        get => _field;
        set
        {
            if (_field == value)
                return;

            _field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Type));
        }
    }

    public override string ToString() => Name ?? string.Empty;

    internal JObject CreateSchema()
    {
        var schema = new JObject();
        if (Type is { } fieldType)
        {
            // Arrays are emitted as JSON text and can contain values of any JSON type.
            schema["type"] = IsArray ? "array" : fieldType switch
            {
                FieldTypes.Boolean => "boolean",
                FieldTypes.Integer or FieldTypes.Long => "integer",
                FieldTypes.Float or FieldTypes.Double => "number",
                _ => "string"
            };
        }

        if (!string.IsNullOrWhiteSpace(Description))
            schema["description"] = Description;

        return schema;
    }
}
