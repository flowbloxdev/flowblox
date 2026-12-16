using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace FlowBlox.WebServer.Tests;

internal sealed class SpeechApiTestHandler : HttpMessageHandler
{
    public HttpStatusCode HealthStatus { get; set; } = HttpStatusCode.OK;
    public Exception? HealthFailure { get; set; }
    public ConcurrentQueue<string> Routes { get; } = new();
    public ConcurrentQueue<Uri> RequestUris { get; } = new();
    public TaskCompletionSource HealthRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource PollRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool HealthUsedAuthorization { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        RequestUris.Enqueue(request.RequestUri!);
        token.ThrowIfCancellationRequested();
        var route = Uri.UnescapeDataString(request.RequestUri!.Query.Replace("?route=", string.Empty, StringComparison.Ordinal));
        Routes.Enqueue(route);
        if (route == "health")
        {
            HealthUsedAuthorization = request.Headers.Authorization != null;
            HealthRequested.TrySetResult();
            if (HealthFailure != null)
                throw HealthFailure;

            return new HttpResponseMessage(HealthStatus)
            {
                Content = new StringContent("{\"Version\":1}", Encoding.UTF8, "application/json")
            };
        }

        if (route == "jobs/poll")
        {
            PollRequested.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
        }

        var body = route == "installations" && request.Method == HttpMethod.Post
            ? "{\"InstallationId\":\"demo-installation\",\"Token\":\"demo-token\"}"
            : "{}";
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
    }
}
