using System.Net;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.Models.Project;

internal sealed class ProjectRevisionHttpHandler : HttpMessageHandler
{
    internal long Revision { get; set; } = 8;
    internal HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    internal int Calls { get; private set; }
    internal JObject? LastBody { get; private set; }
    internal Action? DuringUpload { get; set; }
    internal TaskCompletionSource<HttpResponseMessage>? PendingResponse { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        if (PendingResponse != null)
            return await PendingResponse.Task;
        if (request.Content != null)
        {
            LastBody = JObject.Parse(await request.Content.ReadAsStringAsync(cancellationToken));
            DuringUpload?.Invoke();
        }
        return Reply(Revision, Status);
    }

    internal static HttpResponseMessage Reply(long revision, HttpStatusCode status = HttpStatusCode.OK) => new(status)
    {
        Content = new StringContent(new JObject
        {
            ["Revision"] = revision,
            ["UpdatedAt"] = "2026-12-01T10:00:00Z",
            ["errorCode"] = status == HttpStatusCode.Conflict ? "PROJECT_REVISION_CONFLICT" : null,
            ["error"] = status == HttpStatusCode.OK ? null : "Test request failed"
        }.ToString())
    };
}
