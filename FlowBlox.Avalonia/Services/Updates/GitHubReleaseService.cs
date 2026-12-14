using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace FlowBlox.AvaloniaDesktop.Services.Updates;

/// <summary>
/// Checks published stable Windows portable releases without downloading application files.
/// </summary>
internal sealed class GitHubReleaseService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly HttpClient _client;

    public GitHubReleaseService() : this(Client)
    {
    }

    internal GitHubReleaseService(HttpClient client)
    {
        _client = client;
    }

    public async Task<Version> GetLatestPortableVersionAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "https://api.github.com/repos/flowbloxdev/flowblox/releases/latest");
        request.Headers.UserAgent.ParseAdd("FlowBlox-Portable");
        using var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var release = document.RootElement;
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean())
            return null;

        var tag = release.GetProperty("tag_name").GetString();
        if (tag == null || !tag.StartsWith("v", StringComparison.Ordinal)
            || !Version.TryParse(tag.Substring(1), out var version) || version.Build < 0 || version.Revision >= 0)
            return null;

        var assetName = $"FlowBlox_{version}_win-x64_portable.zip";
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() == assetName && asset.GetProperty("size").GetInt64() > 0)
                return version;
        }

        return null;
    }

    public static string GetReleaseUrl(Version version) =>
        $"https://github.com/flowbloxdev/flowblox/releases/tag/v{version}";
}
