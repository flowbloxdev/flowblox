using System.Globalization;

namespace FlowBlox.Integrations;

/// <summary>
/// Selects a supported speech language independently of the desktop or web UI language.
/// </summary>
public static class SpeechLanguage
{
    public const string DefaultLocale = "en-US";

    public static string Normalize(string? locale) => locale?.Trim().Replace('_', '-').Split('-')[0].ToLowerInvariant() switch
    {
        "de" => "de-DE",
        "fr" => "fr-FR",
        "ja" => "ja-JP",
        "es" => "es-ES",
        _ => DefaultLocale
    };

    public static CultureInfo Culture(string? locale) => CultureInfo.GetCultureInfo(Normalize(locale));
}