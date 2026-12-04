using FlowBlox.Core.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using FlowBlox.Core.Constants;

namespace FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;

/// <summary>
/// Captures raw provider usage and invokes provider-owned compatibility callbacks at the SDK boundary.
/// </summary>
internal sealed class AIUsageCaptureHandler : DelegatingHandler
{
    private readonly bool _anthropic;
    private readonly Func<JObject, bool>? _prepareRequest;
    private readonly Func<JObject, bool>? _prepareResponse;
    private readonly string _traceId = Guid.NewGuid().ToString("N");
    private int _attempt;
    public AIUsage Usage { get; private set; } = new();
    public string? FinishReason { get; private set; }
    public long? ReasoningTokens { get; private set; }

    public AIUsageCaptureHandler(
        bool anthropic,
        Func<JObject, bool>? prepareRequest = null,
        Func<JObject, bool>? prepareResponse = null) : base(new HttpClientHandler())
    {
        _anthropic = anthropic;
        _prepareRequest = prepareRequest;
        _prepareResponse = prepareResponse;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var attempt = Interlocked.Increment(ref _attempt);
        if ((_prepareRequest != null || TraceSettings.AiAssistantEnabled) && request.Content != null)
        {
            var payload = JObject.Parse(await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            if (_prepareRequest?.Invoke(payload) == true)
                request.Content = ReplaceJsonContent(request.Content, payload);
            if (TraceSettings.AiAssistantEnabled)
                FlowBloxLogManager.Instance.GetLogger().Info(
                    $"AI provider wire request: id={_traceId}, attempt={attempt}, api={(_anthropic ? "Anthropic" : "ChatCompletions")}, {DescribeRequest(payload)}.");
        }

        var exchange = System.Diagnostics.Stopwatch.StartNew();
        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            if (TraceSettings.AiAssistantEnabled)
            {
                var cause = exception.GetBaseException();
                var socketCode = cause is System.Net.Sockets.SocketException socketException
                    ? socketException.SocketErrorCode.ToString()
                    : "none";
                FlowBloxLogManager.Instance.GetLogger().Warn(
                    $"AI provider HTTP exchange failed before response headers: id={_traceId}, attempt={attempt}, elapsedMs={exchange.ElapsedMilliseconds}, requestBytes={request.Content?.Headers.ContentLength?.ToString() ?? "unknown"}, requestedHttpVersion={request.Version}, chunked={request.Headers.TransferEncodingChunked}, requestError={exception.HttpRequestError}, causeType={cause.GetType().Name}, socketError={socketCode}.",
                    exception);
            }
            throw;
        }
        if (response.Content != null)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            JObject? payload = null;
            try
            {
                payload = JObject.Parse(body);
                Usage = AIUsage.FromResponse(payload, _anthropic);
                FinishReason = (string?)payload["stop_reason"]
                    ?? (string?)((payload["choices"] as JArray)?.First as JObject)?["finish_reason"];
                ReasoningTokens = (long?)payload["usage"]?["completion_tokens_details"]?["reasoning_tokens"];
            }
            catch (Exception ex) when (ex is JsonException or FormatException or OverflowException or InvalidCastException)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn("Failed to read AI provider usage metadata; measurements are unavailable.", ex);
            }
            if (TraceSettings.AiAssistantEnabled)
            {
                var content = _anthropic ? payload?["content"] : payload?["choices"]?.First?["message"]?["content"];
                var blocks = content as JArray;
                var text = content?.Type == JTokenType.String ? content.Value<string>() : null;
                var textBlocks = blocks?.OfType<JObject>().Where(block => (string?)block["type"] == "text").ToArray() ?? [];
                var textCharacters = text?.Length ?? textBlocks.Sum(block => ((string?)block["text"])?.Length ?? 0);
                FlowBloxLogManager.Instance.GetLogger().Info(
                    $"AI provider wire response: id={_traceId}, attempt={attempt}, httpStatus={(int)response.StatusCode}, stopReason={FinishReason ?? "unknown"}, bodyCharacters={body.Length}, contentBlocks={blocks?.Count ?? (content == null ? 0 : 1)}, blockTypes={DescribeBlockTypes(blocks)}, textCharacters={textCharacters}, emptyText={string.IsNullOrWhiteSpace(text) && textBlocks.All(block => string.IsNullOrWhiteSpace((string?)block["text"]))}, inputTokens={Usage.TotalInputTokens}, cacheReadTokens={Usage.CachedInputTokens}, cacheWriteTokens={Usage.CacheWriteInputTokens}, outputTokens={Usage.OutputTokens}.");
            }
            if (payload != null && response.IsSuccessStatusCode && _prepareResponse?.Invoke(payload) == true)
                response.Content = ReplaceJsonContent(response.Content, payload);
        }
        return response;
    }

    private static string DescribeRequest(JObject payload)
    {
        var messages = payload["messages"] as JArray ?? new JArray();
        var descriptions = new List<string>();
        var pendingCalls = new HashSet<string>(StringComparer.Ordinal);
        var unmatchedResults = 0;
        var textAfterResults = 0;
        for (var index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            var blocks = message["content"] as JArray;
            var seenResult = false;
            foreach (var block in blocks?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
            {
                var type = (string?)block["type"];
                if (type == "tool_use" && block["id"]?.Type == JTokenType.String)
                    pendingCalls.Add((string)block["id"]!);
                if (type == "tool_result")
                {
                    seenResult = true;
                    if (!pendingCalls.Remove((string?)block["tool_use_id"] ?? string.Empty)) unmatchedResults++;
                }
                if (seenResult && type == "text") textAfterResults++;
            }
            foreach (var call in (message["tool_calls"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
                if (call["id"]?.Type == JTokenType.String) pendingCalls.Add((string)call["id"]!);
            if ((string?)message["role"] == "tool" && !pendingCalls.Remove((string?)message["tool_call_id"] ?? string.Empty))
                unmatchedResults++;

            if (index >= messages.Count - 4)
            {
                var role = (string?)message["role"];
                if (role is not ("system" or "developer" or "user" or "assistant" or "tool")) role = "other";
                var textCharacters = blocks == null && message["content"]?.Type == JTokenType.String
                    ? ((string?)message["content"])?.Length ?? 0
                    : blocks?.OfType<JObject>().Where(block => (string?)block["type"] == "text")
                        .Sum(block => ((string?)block["text"])?.Length ?? 0) ?? 0;
                descriptions.Add($"{index}:role={role},types={DescribeBlockTypes(blocks)},textCharacters={textCharacters},toolCalls={(message["tool_calls"] as JArray)?.Count ?? 0}");
            }
        }
        return $"messages={messages.Count}, unmatchedToolResults={unmatchedResults}, pendingToolCalls={pendingCalls.Count}, textBlocksAfterToolResults={textAfterResults}, tail=[{string.Join("; ", descriptions)}]";
    }

    private static string DescribeBlockTypes(JArray? blocks)
    {
        if (blocks == null) return "none";
        return string.Join(",", blocks.OfType<JObject>().Take(16).Select(block =>
        {
            var type = (string?)block["type"];
            return type is "text" or "thinking" or "redacted_thinking" or "tool_use" or "tool_result"
                or "image" or "document" or "server_tool_use" ? type : "other";
        }));
    }

    private static HttpContent ReplaceJsonContent(HttpContent original, JObject payload)
    {
        var content = new StringContent(payload.ToString(Formatting.None), Encoding.UTF8, "application/json");
        foreach (var header in original.Headers)
            if (!string.Equals(header.Key, "Content-Length", StringComparison.OrdinalIgnoreCase))
            {
                content.Headers.Remove(header.Key);
                content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        original.Dispose();
        return content;
    }
}
