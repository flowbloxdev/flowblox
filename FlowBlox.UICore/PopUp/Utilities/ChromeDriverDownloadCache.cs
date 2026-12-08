using System.Net.Http;
using System.Text.Json;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Logging;

namespace FlowBlox.UICore.PopUp.Utilities;

/// <summary>
/// Makes one synchronous metadata request and retains its result, including failure, for every subsequent caller.
/// </summary>
internal sealed class ChromeDriverDownloadCache
{
    private readonly HttpClient _downloadHttpClient;
    private readonly Lazy<ChromeDriverDownload?> _download;

    public ChromeDriverDownloadCache(HttpClient downloadHttpClient)
    {
        _downloadHttpClient = downloadHttpClient ?? throw new ArgumentNullException(nameof(downloadHttpClient));
        _download = new Lazy<ChromeDriverDownload?>(Fetch, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public ChromeDriverDownload? Get() => _download.Value;

    private ChromeDriverDownload? Fetch()
    {
        if (!OperatingSystem.IsWindows())
            return null;

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var request = new HttpRequestMessage(HttpMethod.Get, GlobalUrls.ChromeForTestingStableMetadata);
            using var response = _downloadHttpClient.Send(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            using var content = response.Content.ReadAsStream(timeout.Token);
            using var document = JsonDocument.Parse(content);
            var stable = document.RootElement.GetProperty("channels").GetProperty("Stable");
            var version = stable.GetProperty("version").GetString();
            if (string.IsNullOrWhiteSpace(version))
                return null;

            var platform = Environment.Is64BitOperatingSystem ? "win64" : "win32";
            foreach (var download in stable.GetProperty("downloads").GetProperty("chromedriver").EnumerateArray())
            {
                if (download.GetProperty("platform").GetString() != platform)
                    continue;

                var url = download.GetProperty("url").GetString();
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                    return null;

                return new ChromeDriverDownload(version, uri);
            }
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to resolve the latest ChromeDriver Quick Start download.", exception);
        }

        return null;
    }
}
