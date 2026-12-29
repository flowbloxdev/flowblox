using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.Fields;
using SkiaSharp;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Enums;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.Resources;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

namespace FlowBlox.Core.Models.FlowBlocks.AIRemote.Base
{
    [Display(Name = "AIProviderBase_DisplayName", ResourceType = typeof(FlowBloxTexts))]
    [PluralDisplayName("AIProviderBase_DisplayName_Plural", typeof(FlowBloxTexts))]
    [FlowBloxUIGroup("Global_Groups_Requirements", hide: true)]
    public abstract class AIProviderBase : ManagedObject, IAIProvider
    {
        public event EventHandler<AITransportRetryEventArgs>? TransportRetrying;

        public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.robot_outline, 16, new SKColor(3, 105, 161));

        public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.robot_outline, 32, new SKColor(3, 105, 161));
        [Required]
        [Display(Name = "AIProvider_ApiKey", Description = "AIProvider_ApiKey_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 0)]
        [FlowBloxTextBox(IsPassword = true)]
        [FlowBloxFieldSelection(
            AllowedFieldSelectionModes = FieldSelectionModes.Fields
                | FieldSelectionModes.ProjectProperties
                | FieldSelectionModes.Options
                | FieldSelectionModes.Vault)]
        public string ApiKey { get; set; }

        [Display(Name = "AIProvider_DefaultModel", Description = "AIProvider_DefaultModel_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
        public string DefaultModel { get; set; }

        [Display(Name = "AIProvider_ReasoningEffort", Description = "AIProvider_ReasoningEffort_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
        [ActivationCondition(ActivationMethod = nameof(IsReasoningEffortActive))]
        public AIReasoningEffort ReasoningEffort { get; set; }

        [Display(Name = "AIProvider_TimeoutSeconds", Description = "AIProvider_TimeoutSeconds_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 4)]
        public int TimeoutSeconds { get; set; }

        [Display(Name = "AIProvider_BaseUrl", Description = "AIProvider_BaseUrl_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 5)]
        public string BaseUrl { get; set; }

        public abstract string ProviderType { get; }

        protected virtual bool SupportsReasoningEffort => false;

        public virtual bool SupportsNativeFunctionCallHistory => true;

        protected AIProviderBase()
        {
            ReasoningEffort = AIReasoningEffort.Medium;
            TimeoutSeconds = AiProviderDefaults.DefaultTimeoutSeconds;
        }

        public Task<AIResponse> ExecuteChatAsync(AIChatRequest request, CancellationToken ct)
        {
            return ExecuteChatAsyncInternal(runtime: null, request, ct);
        }

        public async Task<AIResponse> ExecuteChatAsync(BaseRuntime runtime, AIChatRequest request, CancellationToken ct)
        {
            return await ExecuteChatAsyncInternal(runtime, request, ct).ConfigureAwait(false);
        }

        public Task<AIResponse> ExecuteAsync(AIRequest request, CancellationToken ct)
        {
            return ExecuteAsyncInternal(runtime: null, request, ct);
        }

        public async Task<AIResponse> ExecuteAsync(BaseRuntime runtime, AIRequest request, CancellationToken ct)
        {
            return await ExecuteAsyncInternal(runtime, request, ct).ConfigureAwait(false);
        }

        private async Task<AIResponse> ExecuteAsyncInternal(BaseRuntime runtime, AIRequest request, CancellationToken ct)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            if (string.IsNullOrWhiteSpace(request.Prompt))
            {
                return new AIResponse
                {
                    Success = false,
                    Error = "Prompt is empty."
                };
            }

            if (string.IsNullOrWhiteSpace(request.Model))
                request.Model = DefaultModel;

            var chatRequest = new AIChatRequest
            {
                Model = request.Model,
                Temperature = request.Temperature,
                MaxTokens = request.MaxTokens,
                TimeoutSecondsOverride = request.TimeoutSecondsOverride,
                Source = request.Meta.TryGetValue("Source", out var source) ? source?.ToString() ?? string.Empty : string.Empty,
                Meta = request.Meta
            };

            if (!string.IsNullOrWhiteSpace(request.SystemInstruction))
                chatRequest.SystemMessages.AddRange(ReadMessages(request.SystemInstruction, system: true));

            chatRequest.Messages.AddRange(ReadMessages(request.Prompt, system: false));
            return await ExecuteChatAsyncInternal(runtime, chatRequest, ct).ConfigureAwait(false);
        }

        private static List<AIChatMessage> ReadMessages(string text, bool system)
        {
            List<AIChatMessage> AsText() => [new() { Role = system ? "system" : "user", Content = text }];

            if (!text.AsSpan().TrimStart().StartsWith("{", StringComparison.Ordinal))
                return AsText();

            JObject root;
            try
            {
                using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
                root = JObject.Load(reader);
                if (reader.Read())
                    return AsText();
            }
            catch (JsonException)
            {
                return AsText();
            }

            if (root["messages"] is not JArray { Count: > 0 } messages)
                return AsText();

            // Keep the entire input as text if any item is invalid or crosses the role boundary.
            var result = new List<AIChatMessage>(messages.Count);
            foreach (var item in messages)
            {
                if (item is not JObject message)
                    return AsText();

                var role = message.GetValue("role", StringComparison.OrdinalIgnoreCase) is JValue { Value: string name } ? name : null;
                var content = message.GetValue("content", StringComparison.OrdinalIgnoreCase);
                if (system ? role != "system" : role is not ("user" or "assistant"))
                    return AsText();
                if (content?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)content))
                    return AsText();

                result.Add(new AIChatMessage { Role = role, Content = (string)content });
            }

            return result;
        }

        private async Task<AIResponse> ExecuteChatAsyncInternal(BaseRuntime runtime, AIChatRequest request, CancellationToken ct)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            if ((request.Messages == null || request.Messages.Count == 0) &&
                (request.SystemMessages == null || request.SystemMessages.Count == 0))
            {
                return new AIResponse
                {
                    Success = false,
                    Error = "Chat request is empty."
                };
            }

            if (string.IsNullOrWhiteSpace(request.Model))
                request.Model = DefaultModel;

            var timeoutSeconds = ResolveTimeoutSeconds(request);

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            try
            {
                var response = await ExecuteChatWithTransportRetriesAsync(request, cts.Token).ConfigureAwait(false);
                if (response.Success && string.IsNullOrWhiteSpace(response.Text))
                {
                    response.Success = false;
                    response.IsEmptyResponse = true;
                    response.Exception = new AIEmptyResponseException(ProviderType, response.StopReason);
                    response.Error = response.Exception.Message;
                    if (runtime == null)
                    {
                        Logging.FlowBloxLogManager.Instance.GetLogger().Warn(
                            $"AI provider returned an empty response: provider={ProviderType}, stopReason={response.StopReason ?? "unknown"}.");
                    }
                }
                return response;
            }
            catch (Exception ex) when (IsRequestCancellation(ex, cts.Token))
            {
                var innerMessage = ex.InnerException?.Message;

                if (ct.IsCancellationRequested)
                {
                    return new AIResponse
                    {
                        Success = false,
                        Exception = ex,
                        Error = string.IsNullOrWhiteSpace(innerMessage)
                            ? "AI request was cancelled."
                            : $"AI request was cancelled. Details: {innerMessage}"
                    };
                }
                else
                {
                    return new AIResponse
                    {
                        Success = false,
                        Exception = ex,
                        Error = string.IsNullOrWhiteSpace(innerMessage)
                            ? $"AI request timed out after {timeoutSeconds}s."
                            : $"AI request timed out after {timeoutSeconds}s. Details: {innerMessage}"
                    };
                }
            }
            catch (HttpRequestException ex)
            {
                return new AIResponse
                {
                    Success = false,
                    Exception = ex,
                    Error = ex.ToString()
                };
            }
            catch (Exception ex)
            {
                return new AIResponse
                {
                    Success = false,
                    Exception = ex,
                    Error = ex.ToString()
                };
            }
        }

        private static bool IsRequestCancellation(Exception exception, CancellationToken cancellationToken)
        {
            if (exception is OperationCanceledException)
                return true;

            return exception is HttpRequestException && cancellationToken.IsCancellationRequested;
        }

        private async Task<AIResponse> ExecuteChatWithTransportRetriesAsync(AIChatRequest request, CancellationToken ct)
        {
            for (var retry = 0; ; retry++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    return await ExecuteChatCoreAsync(request, ct).ConfigureAwait(false);
                }
                catch (Exception exception) when (!ct.IsCancellationRequested &&
                    retry < request.TransportRetryCount && IsTransientTransportFailure(exception))
                {
                    var delay = TimeSpan.FromSeconds(Math.Pow(2, Math.Min(retry, 3)));
                    Logging.FlowBloxLogManager.Instance.GetLogger().Warn(
                        $"AI provider transport failure: provider={ProviderType}, retry={retry + 1}/{request.TransportRetryCount}, delaySeconds={delay.TotalSeconds}.",
                        exception);
                    TransportRetrying?.Invoke(this, new AITransportRetryEventArgs(retry + 1, request.TransportRetryCount));
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                }
            }
        }

        private static bool IsTransientTransportFailure(Exception exception)
        {
            var isHttpFailure = false;
            for (Exception? cause = exception; cause != null; cause = cause.InnerException)
            {
                // An aggregate can represent exhausted SDK retries; do not multiply that retry budget.
                if (cause is AggregateException)
                    return false;

                if (cause is HttpRequestException requestException)
                {
                    if (requestException.StatusCode.HasValue)
                        return false;

                    isHttpFailure = true;
                    if (requestException.HttpRequestError is HttpRequestError.NameResolutionError or
                        HttpRequestError.ConnectionError or HttpRequestError.ResponseEnded)
                        return true;
                }

                if (cause is HttpIOException ioException && ioException.HttpRequestError == HttpRequestError.ResponseEnded)
                    return true;

                if (isHttpFailure && cause is System.Net.Sockets.SocketException socketException &&
                    socketException.SocketErrorCode is System.Net.Sockets.SocketError.HostNotFound or
                        System.Net.Sockets.SocketError.TryAgain or System.Net.Sockets.SocketError.NetworkUnreachable or
                        System.Net.Sockets.SocketError.ConnectionReset or System.Net.Sockets.SocketError.ConnectionAborted)
                    return true;
            }

            return false;
        }

        public override void RuntimeStarted(BaseRuntime runtime)
        {
            OnBeforeExecution();
            base.RuntimeStarted(runtime);
        }

        public override void RuntimeFinished(BaseRuntime runtime)
        {
            OnAfterExecution();
            base.RuntimeFinished(runtime);
        }

        public void PrepareExecution()
        {
            OnBeforeExecution();
        }

        public void CompleteExecution()
        {
            OnAfterExecution();
        }

        protected virtual void OnBeforeExecution()
        {
        }

        protected virtual void OnAfterExecution()
        {
        }

        public bool IsReasoningEffortActive() => SupportsReasoningEffort;

        public virtual IReadOnlyDictionary<string, object>? BuildChatMessageMetadata(AIChatMessageMetadata? metadata)
        {
            return null;
        }

        public virtual bool TryParseInstruction(
            string output,
            Exception? primaryParseException,
            out JObject instructionJson)
        {
            instructionJson = new JObject();
            return false;
        }

        protected int ResolveTimeoutSeconds(AIChatRequest request)
        {
            var timeoutSeconds = request?.TimeoutSecondsOverride
                ?? this.Resolve(provider => provider.TimeoutSeconds);
            return timeoutSeconds > 0
                ? timeoutSeconds
                : AiProviderDefaults.DefaultTimeoutSeconds;
        }

        protected AIReasoningEffort GetRuntimeReasoningEffort() =>
            this.Resolve(provider => provider.ReasoningEffort);

        protected static string ToReasoningEffortValue(AIReasoningEffort reasoningEffort)
        {
            return reasoningEffort switch
            {
                AIReasoningEffort.Low => "low",
                AIReasoningEffort.Medium => "medium",
                AIReasoningEffort.High => "high",
                _ => throw new InvalidOperationException(
                    $"Reasoning effort '{reasoningEffort}' does not have a provider request value.")
            };
        }

        protected abstract Task<AIResponse> ExecuteChatCoreAsync(AIChatRequest request, CancellationToken ct);
    }
}
