using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Core.Models.Project;

internal static class ProjectContentFingerprint
{
    internal const string Format = "sha256-project-v1";

    internal static string Create(string projectJson, string extensionsJson, string localJson = null)
    {
        var references = new Dictionary<string, string>(StringComparer.Ordinal);
        var payload = new JArray(Normalize(JToken.Parse(projectJson), references), Normalize(JToken.Parse(extensionsJson), new()));
        if (localJson != null)
            payload.Add(Normalize(JToken.Parse(localJson), new()));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload.ToString(Formatting.None))));
    }

    private static JToken Normalize(JToken token, Dictionary<string, string> references)
    {
        if (token is JObject obj)
        {
            var normalized = new JObject();
            foreach (var property in obj.Properties().OrderBy(item => item.Name, StringComparer.Ordinal))
            {
                if (property.Name is "$id" or "$ref" && property.Value.Type == JTokenType.String)
                {
                    var original = property.Value.Value<string>();
                    if (!references.TryGetValue(original, out var canonical))
                    {
                        canonical = (references.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                        references.Add(original, canonical);
                    }
                    normalized.Add(property.Name, canonical);
                }
                else
                {
                    normalized.Add(property.Name, Normalize(property.Value, references));
                }
            }
            return normalized;
        }
        if (token is JArray array)
            return new JArray(array.Select(item => Normalize(item, references)));
        return token.DeepClone();
    }
}
