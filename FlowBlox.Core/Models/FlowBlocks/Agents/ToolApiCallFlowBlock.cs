using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.Json;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.Resources;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Agents;

[Display(Name = "ToolApiCallFlowBlock_DisplayName", ResourceType = typeof(FlowBloxTexts))]
public sealed class ToolApiCallFlowBlock : BaseResultFlowBlock
{
    [Display(Name = "ToolApiCallFlowBlock_AssociatedDescription", ResourceType = typeof(FlowBloxTexts))]
    [AssociatedFlowBlockResolvable]
    [FlowBloxAssociation(Operations = UIOperations.Link | UIOperations.Unlink)]
    [FlowBloxItemsSource(Method = nameof(GetDescriptions), DisplayMember = nameof(Name))]
    public ToolApiDescriptionFlowBlock AssociatedDescription { get; set; }

    [Display(Name = "ToolApiCallFlowBlock_ToolName", ResourceType = typeof(FlowBloxTexts))]
    [Required, FlowBloxUI(UISelectionButtons.None)]
    public string ToolName { get; set; }

    [Display(Name = "ToolApiCallFlowBlock_ToolDescription", ResourceType = typeof(FlowBloxTexts))]
    [Required, FlowBloxUI(UISelectionButtons.None)]
    public string ToolDescription { get; set; }

    [Display(Name = "ToolApiCallFlowBlock_Parameters", ResourceType = typeof(FlowBloxTexts))]
    [FlowBloxDataGrid(IsMovable = true)]
    public ObservableCollection<ToolApiParameter> Parameters { get; set; } = [];

    public override List<FieldElement> Fields => Parameters
        .Select(parameter => parameter.Field)
        .OfType<FieldElement>()
        .ToList();

    internal Dictionary<FieldElement, string> MapArguments(JObject arguments)
    {
        var result = new Dictionary<FieldElement, string>();
        foreach (var parameter in Parameters)
        {
            if (parameter.Field != null)
                result.Add(parameter.Field, arguments.TryGetValue(parameter.Name, out var value)
                    ? JPathTokenSerializer.Serialize(value, parameter.Field)
                    : null);
        }

        return result;
    }

    internal JObject CreateParameterSchema()
    {
        var properties = new JObject();
        var required = new JArray();
        foreach (var parameter in Parameters)
        {
            if (string.IsNullOrWhiteSpace(parameter.Name) || properties.ContainsKey(parameter.Name))
                throw new InvalidDataException(FlowBloxTexts.ToolApiParameter_InvalidName);

            properties.Add(parameter.Name, parameter.CreateSchema());
            if (parameter.IsRequired)
                required.Add(parameter.Name);
        }

        return new JObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = required
        };
    }

    [Display(Name = "ToolApiCallFlowBlock_Example", ResourceType = typeof(FlowBloxTexts))]
    [Required, FlowBloxUI(UISelectionButtons.None)]
    public string Example { get; set; } = "{}";

    [Display(Name = "ToolApiCallFlowBlock_Instruction", ResourceType = typeof(FlowBloxTexts))]
    [Required]
    public string Instruction { get; set; }

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.code_braces, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.code_braces, 32, SKColors.Teal);
    public override FlowBlockCategory GetCategory() => FlowBlockCategory.Agents;
    public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.One;

    public IEnumerable<ToolApiDescriptionFlowBlock> GetDescriptions() =>
        FlowBloxRegistryProvider.GetRegistry().GetFlowBlocks<ToolApiDescriptionFlowBlock>();

    [JsonIgnore]
    internal ToolApiDescriptionFlowBlock DescriptionBlock =>
        AssociatedDescription ?? GetPreviousFlowBlockOnPath<ToolApiDescriptionFlowBlock>(this);

    public override List<string> GetDisplayableProperties() =>
        [.. base.GetDisplayableProperties(), nameof(ToolName), nameof(AssociatedDescription)];

    protected override bool ValidateRequirements(List<string> messages)
    {
        if (!base.ValidateRequirements(messages))
            return false;

        var response = this.Resolve(x => x.Instruction);
        if (!string.IsNullOrWhiteSpace(response))
        {
            var call = AgentConversation.Parse(response)["toolCalls"]?.First;
            var selected = call?.Value<string>("toolName");
            if (selected != null && DescriptionBlock != null &&
                !DescriptionBlock.AssociatedToolApiCalls.Any(item => string.Equals(item.ToolName, selected, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"Unknown tool '{selected}'.");

            if (string.Equals(selected, ToolName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        messages.Add("The agent did not select this tool.");
        return false;
    }

    public override bool Execute(BaseRuntime runtime, object data)
    {
        return Invoke(runtime, data, () =>
        {
            var reply = AgentConversation.Parse(this.Resolve(x => x.Instruction));
            var arguments = (JObject)reply["toolCalls"][0]["arguments"];
            GenerateResult(runtime, [MapArguments(arguments)]);
        });
    }
}
