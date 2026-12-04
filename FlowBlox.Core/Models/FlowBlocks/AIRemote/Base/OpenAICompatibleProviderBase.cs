using FlowBlox.Core.Extensions;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Enums;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.Resources;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using FlowBlox.Core.Constants;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Core.Models.FlowBlocks.AIRemote.Base
{
    [PluralDisplayName("OpenAICompatibleProviderBase_DisplayName_Plural", typeof(FlowBloxTexts))]
    public abstract class OpenAICompatibleProviderBase : AIProviderBase
    {
        protected abstract string ProviderDisplayName { get; }

        protected virtual string? OrganizationIdForRequest => null;

        protected override bool SupportsReasoningEffort => true;

        protected virtual IReadOnlyList<string> PreservedAssistantMessageFields => [];

        protected OpenAICompatibleProviderBase(string baseUrl, string defaultModel)
        {
            BaseUrl = baseUrl;
            DefaultModel = defaultModel;
        }

        protected override async Task<AIResponse> ExecuteChatCoreAsync(AIChatRequest request, CancellationToken ct)
        {
            var apiKey = this.Resolve(owner => owner.ApiKey);
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return new AIResponse
                {
                    Success = false,
                    Error = $"{ProviderDisplayName} API key is empty after field resolution."
                };
            }

            var model = FlowBloxFieldHelper.ReplaceFieldsInString(request.Model);
            if (string.IsNullOrWhiteSpace(model))
                model = this.Resolve(owner => owner.DefaultModel);

            var baseUrl = this.Resolve(owner => owner.BaseUrl, required: true);

            var organizationId = this.Resolve(x => x.OrganizationIdForRequest);
            var timeoutSeconds = ResolveTimeoutSeconds(request);
            var responseMetadata = new AIChatMessageMetadata();
            using var usageCapture = new AIUsageCaptureHandler(false,
                PreservedAssistantMessageFields.Count > 0 ? payload => PrepareChatRequestPayload(payload, request) : null,
                PreservedAssistantMessageFields.Count > 0 ? payload =>
                {
                    responseMetadata = ReadChatResponseMetadata(payload);
                    return NormalizeChatResponsePayload(payload);
                } : null);
            using var httpClient = new HttpClient(usageCapture)
            {
                Timeout = TimeSpan.FromSeconds(timeoutSeconds)
            };

#pragma warning disable SKEXP0010
            var chatService = string.Equals(baseUrl.TrimEnd('/'), "https://api.openai.com/v1", StringComparison.OrdinalIgnoreCase)
                ? new OpenAIChatCompletionService(model, apiKey, organizationId, httpClient, loggerFactory: null)
                : new OpenAIChatCompletionService(model, new Uri(baseUrl.TrimEnd('/')), apiKey, organizationId, httpClient, loggerFactory: null);
#pragma warning restore SKEXP0010

            var response = await SendChatMessageContentAsync(
                chatService,
                request,
                AIChatHistoryBuilder.Build(request),
                BuildExecutionSettings(request),
                ct).ConfigureAwait(false);

            var usage = new OpenAICompatibleUsageReporter(ProviderDisplayName).ReportUsage(response);
            if (TraceSettings.AiAssistantEnabled &&
                request.Source?.StartsWith("FlowBloxAIAssistant", StringComparison.Ordinal) == true)
            {
                Logging.FlowBloxLogManager.Instance.GetLogger().Info(
                    $"AI Assistant provider response: source={request.Source}, finishReason={usageCapture.FinishReason}, reasoningTokens={usageCapture.ReasoningTokens}, outputTokens={usageCapture.Usage.OutputTokens}, outputCharacters={response?.Content?.Length ?? 0}.");
            }

            return new AIResponse
            {
                Success = true,
                Text = response?.Content ?? string.Empty,
                StopReason = usageCapture.FinishReason,
                Usage = usageCapture.Usage,
                MessageMetadata = responseMetadata,
                PromptTokens = usage.PromptTokens,
                CompletionTokens = usage.CompletionTokens
            };
        }

        public override IReadOnlyDictionary<string, object>? BuildChatMessageMetadata(AIChatMessageMetadata? metadata)
        {
            var values = new Dictionary<string, object>();
            foreach (var field in PreservedAssistantMessageFields)
                if (metadata?.Values.TryGetValue($"{ProviderType}.{field}", out var value) == true)
                    values[field] = value;
            return values.Count > 0 ? values : null;
        }

        protected virtual bool PrepareChatRequestPayload(JObject payload, AIChatRequest request)
        {
            var assistantMessages = request.SystemMessages.Concat(request.Messages)
                .Where(message => string.Equals(message.Role, "assistant", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (!assistantMessages.Any(message => PreservedAssistantMessageFields.Any(field =>
                message.SemanticContent?.Metadata?.ContainsKey(field) == true)))
                return false;

            var wireMessages = ((JArray)payload["messages"]!).OfType<JObject>()
                .Where(message => (string?)message["role"] == "assistant")
                .ToArray();
            if (wireMessages.Length != assistantMessages.Length)
                throw new InvalidOperationException($"{ProviderType} assistant message metadata does not match the serialized conversation.");

            for (var index = 0; index < wireMessages.Length; index++)
            {
                var metadata = assistantMessages[index].SemanticContent?.Metadata;
                foreach (var field in PreservedAssistantMessageFields)
                    if (metadata?.TryGetValue(field, out var value) == true)
                        wireMessages[index][field] = JToken.Parse((string)value);
            }
            return true;
        }

        protected virtual AIChatMessageMetadata ReadChatResponseMetadata(JObject payload)
        {
            var metadata = new AIChatMessageMetadata();
            var message = payload["choices"]?.First?["message"];
            foreach (var field in PreservedAssistantMessageFields)
            {
                var value = message?[field];
                if (value != null && value.Type != JTokenType.Null && (field != "content" || value is JArray))
                    metadata.Values[$"{ProviderType}.{field}"] = value.ToString(Formatting.None);
            }
            return metadata;
        }

        protected virtual bool NormalizeChatResponsePayload(JObject payload) => false;

        protected virtual OpenAIPromptExecutionSettings BuildExecutionSettings(AIChatRequest request)
        {
            var settings = new OpenAIPromptExecutionSettings();
            if (request.Temperature is >= 0 and <= 2)
                settings.Temperature = request.Temperature;

            if (request.MaxTokens is > 0)
                settings.MaxTokens = request.MaxTokens;

            if (GetRuntimeReasoningEffort() != AIReasoningEffort.None)
                settings.ReasoningEffort = GetReasoningEffortValue();

            ConfigureExecutionSettings(settings, request);

            return settings;
        }

        protected virtual string GetReasoningEffortValue()
        {
            return ToReasoningEffortValue(GetRuntimeReasoningEffort());
        }

        protected virtual void ConfigureExecutionSettings(OpenAIPromptExecutionSettings settings, AIChatRequest request)
        {
        }

        protected virtual Task<ChatMessageContent> SendChatMessageContentAsync(
            IChatCompletionService chatService,
            AIChatRequest request,
            ChatHistory chatHistory,
            OpenAIPromptExecutionSettings executionSettings,
            CancellationToken ct)
        {
            return chatService.GetChatMessageContentAsync(
                chatHistory,
                executionSettings,
                kernel: null,
                cancellationToken: ct);
        }
    }
}
