using System.Globalization;

namespace FlowBlox.Integrations;

/// <summary>
/// Applies a request's speech culture and restores the caller's culture on exit.
/// </summary>
public sealed class SpeechCultureScope : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

    public SpeechCultureScope(string? locale)
    {
        CultureInfo.CurrentCulture = SpeechLanguage.Culture(locale);
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }
}