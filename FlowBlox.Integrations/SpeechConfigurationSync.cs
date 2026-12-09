using FlowBlox.Integrations.Models;
namespace FlowBlox.Integrations;

public static class SpeechConfigurationSync
{
    public static IReadOnlyList<string> Synchronize(SpeechProjectConfiguration configuration, IEnumerable<string> fieldNames)
    {
        var names = fieldNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var removed = configuration.Parameters
            .Where(parameter => !names.Contains(parameter.FieldName, StringComparer.OrdinalIgnoreCase))
            .Select(parameter => parameter.FieldName)
            .ToList();
        // Keep removed metadata for recovery, but consumers always intersect with current project fields.
        foreach (var name in names)
        {
            if (!configuration.Parameters.Any(parameter => string.Equals(parameter.FieldName, name, StringComparison.OrdinalIgnoreCase)))
                configuration.Parameters.Add(new SpeechParameter { FieldName = name });
        }
        return removed;
    }

    public static bool Matches(SpeechCommand command, string spoken)
    {
        var name = NormalizeCommand(spoken);
        return string.Equals(NormalizeCommand(command.Name), name, StringComparison.OrdinalIgnoreCase)
            || command.Aliases.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(alias => string.Equals(NormalizeCommand(alias), name, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeCommand(string value)
    {
        var normalized = System.Text.RegularExpressions.Regex.Replace(value.Trim(), @"\s+", " ").TrimEnd('.', '!', '?');
        if (normalized.StartsWith("führe ", StringComparison.OrdinalIgnoreCase)
            && normalized.EndsWith(" aus", StringComparison.OrdinalIgnoreCase))
            normalized = normalized[6..^4].Trim();
        else
        {
            foreach (var prefix in new[] { "schalte ", "starte " })
            {
                if (!normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                normalized = normalized[prefix.Length..].Trim();
                break;
            }
        }
        foreach (var article in new[] { "die ", "den ", "das ", "der " })
        {
            if (!normalized.StartsWith(article, StringComparison.OrdinalIgnoreCase)) continue;
            normalized = normalized[article.Length..].Trim();
            break;
        }
        return normalized;
    }
}