using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed class PortableReleaseScenarioHandler : HttpMessageHandler
{
    public string Version { get; set; } = "30.1.0";
    public bool HasPortableAsset { get; set; } = true;
    public bool Prerelease { get; set; }
    public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri?.AbsolutePath != "/repos/flowbloxdev/flowblox/releases/latest"
            || request.Headers.UserAgent.Count == 0)
            throw new InvalidOperationException("Unexpected portable update request.");

        var assets = HasPortableAsset
            ? $"[{{\"name\":\"FlowBlox_{Version}_win-x64_portable.zip\",\"size\":1024}}]"
            : "[]";
        return Task.FromResult(new HttpResponseMessage(StatusCode)
        {
            Content = new StringContent($"{{\"tag_name\":\"v{Version}\",\"draft\":false,\"prerelease\":{Prerelease.ToString().ToLowerInvariant()},\"assets\":{assets}}}")
        });
    }
}
