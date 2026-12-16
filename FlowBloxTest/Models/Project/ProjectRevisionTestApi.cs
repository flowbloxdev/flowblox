using FlowBlox.Core.ExternalServices.FlowBloxWebApi;

namespace FlowBloxTest.Models.Project;

internal sealed class ProjectRevisionTestApi : FlowBloxWebApiService, IDisposable
{
    internal ProjectRevisionTestApi(ProjectRevisionHttpHandler handler) : base("https://revision.flowblox.test/")
    {
        _httpClient.Dispose();
        _uploadClient.Dispose();
        _httpClient = new HttpClient(handler);
        _uploadClient = _httpClient;
    }

    public void Dispose() => _httpClient.Dispose();
}
