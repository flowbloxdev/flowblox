using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;

namespace FlowBloxTest.Services;

internal sealed class TransportFailureTestProvider : AIProviderBase
{
    public override string ProviderType => "TransportFixture";
    public int Attempts { get; private set; }
    public int FailuresRemaining { get; set; }
    public Exception Failure { get; set; } = new HttpRequestException(HttpRequestError.ConnectionError, "Synthetic connection loss");
    public Action? OnAttempt { get; set; }
    public List<AIChatRequest> Requests { get; } = [];

    protected override Task<AIResponse> ExecuteChatCoreAsync(AIChatRequest request, CancellationToken ct)
    {
        Attempts++;
        Requests.Add(request);
        OnAttempt?.Invoke();
        if (FailuresRemaining-- > 0)
            return Task.FromException<AIResponse>(Failure);

        return Task.FromResult(new AIResponse
        {
            Success = true,
            Text = """{"assistantMessage":"Recovered","final":true,"toolCalls":[]}""",
            Usage = new AIUsage
            {
                TotalInputTokens = 100,
                CachedInputTokens = 0,
                UncachedInputTokens = 100,
                CacheWriteInputTokens = 0,
                OutputTokens = 10
            }
        });
    }
}
