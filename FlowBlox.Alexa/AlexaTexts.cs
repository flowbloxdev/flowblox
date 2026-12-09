using System.Globalization;
using System.Resources;
using FlowBlox.Integrations;

namespace FlowBlox.Alexa;

/// <summary>
/// Owns all generated Alexa wording; integration messages contain only neutral codes and arguments.
/// </summary>
public static class AlexaTexts
{
    private static readonly ResourceManager Resources = new(
        "FlowBlox.Alexa.Resources.AlexaTexts", typeof(AlexaTexts).Assembly);

    public static string Get(string key, params object[] arguments)
    {
        var text = Resources.GetString(key, CultureInfo.CurrentUICulture);
        if (text == null)
            throw new MissingManifestResourceException(key);
        return arguments.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, arguments);
    }
}