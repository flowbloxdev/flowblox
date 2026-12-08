namespace FlowBlox.UICore.PopUp.Utilities;

/// <summary>
/// Unlocalized metadata retained for the application lifetime.
/// </summary>
internal sealed class ChromeDriverDownload
{
    public ChromeDriverDownload(string version, Uri url)
    {
        Version = version;
        Url = url;
    }

    public string Version { get; }
    public Uri Url { get; }
}
