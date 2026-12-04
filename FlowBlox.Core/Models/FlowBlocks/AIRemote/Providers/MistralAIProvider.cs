using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Util.Resources;
using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Core.Models.FlowBlocks.AIRemote.Providers
{
    [Display(Name = "MistralAIProvider_DisplayName", Description = "MistralAIProvider_Description", ResourceType = typeof(FlowBloxTexts))]
    [PluralDisplayName("MistralAIProvider_DisplayName_Plural", typeof(FlowBloxTexts))]
    public sealed class MistralAIProvider : OpenAICompatibleProviderBase
    {
        public override string ProviderType => "Mistral";

        protected override string ProviderDisplayName => "Mistral";

        protected override IReadOnlyList<string> PreservedAssistantMessageFields => ["content"];

        protected override bool NormalizeChatResponsePayload(JObject payload)
        {
            var message = payload["choices"]?.First?["message"];
            if (message?["content"] is not JArray chunks)
                return false;

            // Keep the original chunks in metadata; expose only answer text to the compatibility SDK.
            message["content"] = string.Concat(chunks.OfType<JObject>()
                .Where(chunk => (string?)chunk["type"] == "text")
                .Select(chunk => (string?)chunk["text"]));
            return true;
        }

        public MistralAIProvider() : base("https://api.mistral.ai/v1", "mistral-large-4")
        {
        }
    }
}
