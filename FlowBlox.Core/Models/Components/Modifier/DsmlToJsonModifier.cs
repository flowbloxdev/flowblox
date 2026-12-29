using FlowBlox.Core.Models.FlowBlocks.Agents;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Providers;
using FlowBlox.Core.Models.Runtime;
using Newtonsoft.Json;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.Components.Modifier;

[Display(Name = "DsmlToJsonModifier_DisplayName", ResourceType = typeof(FlowBloxTexts))]
public sealed class DsmlToJsonModifier : ModifierBase
{
    [Display(Name = "DsmlToJsonModifier_ValidateAgentResponse", ResourceType = typeof(FlowBloxTexts))]
    public bool ValidateAgentResponse { get; set; }

    public override string Modify(BaseRuntime runtime, string value)
    {
        if (ValidateAgentResponse)
            return AgentConversation.Parse(value).ToString(Formatting.None);

        if (string.IsNullOrWhiteSpace(value))
            return value;

        try
        {
            var result = DeepSeekDsmlInstructionParser.ParseJsonOrDsml(value, out var converted);
            return converted ? result.ToString(Formatting.None) : value;
        }
        catch (JsonException)
        {
            return value;
        }
    }

    public override string ToString() => FlowBloxTexts.DsmlToJsonModifier_DisplayName;
}
