using System.Globalization;
using FlowBlox.Integrations.Models;
namespace FlowBlox.Integrations;

/// <summary>
/// Applies only allowed voice inputs and asks exclusively for missing required project fields.
/// </summary>
public static class CommandPreparation
{
    public static SkillResult Prepare(
        IReadOnlyList<CommandField> fields,
        IReadOnlyList<SpeechParameter> parameters,
        IReadOnlyDictionary<string, string> inputs)
    {
        foreach (var input in inputs)
        {
            var field = fields.SingleOrDefault(item => string.Equals(item.Name, input.Key, StringComparison.OrdinalIgnoreCase));
            var parameter = parameters.SingleOrDefault(item => string.Equals(item.FieldName, input.Key, StringComparison.OrdinalIgnoreCase));
            if (field == null || field.Secret || parameter?.AllowInput != true)
                throw new InvalidOperationException("Input is not available to voice assistants.");
            var value = input.Value.Trim();
            if (parameter.AnswerType == "boolean")
                value = NormalizeBoolean(value);
            if (parameter.AnswerType == "number"
                && !IsNumber(value))
                return Question(field, parameter, "NumberRequired");
            if (field.AllowedValues.Count > 0)
            {
                var allowed = field.AllowedValues.FirstOrDefault(item => string.Equals(item, value, StringComparison.OrdinalIgnoreCase));
                if (allowed == null)
                    return Question(field, parameter, "ChooseValue", string.Join(", ", field.AllowedValues));
                value = allowed;
            }
            if (parameter.AnswerType == "boolean" && value != "true" && value != "false")
                return Question(field, parameter, "BooleanRequired");
            field.Value = value;
        }
        foreach (var field in fields)
        {
            if (!string.IsNullOrWhiteSpace(field.Value) && field.AllowedValues.Count > 0
                && !field.AllowedValues.Contains(field.Value, StringComparer.Ordinal))
                throw new InvalidOperationException("A profile input is no longer an allowed value.");
            if (!field.Required || !string.IsNullOrWhiteSpace(field.Value))
                continue;
            var parameter = parameters.SingleOrDefault(item => string.Equals(item.FieldName, field.Name, StringComparison.OrdinalIgnoreCase));
            if (field.Secret || parameter?.AllowInput != true)
                return new SkillResult { Kind = "error", MessageCode = "ConfigureRequired" };
            return Question(field, parameter, string.Empty);
        }
        return new SkillResult { Kind = "ready" };
    }

    private static SkillResult Question(
        CommandField field,
        SpeechParameter parameter,
        string messageCode,
        params string[] arguments)
    {
        var result = new SkillResult
        {
            Kind = field.Required ? "question" : "error",
            FieldName = field.Name,
            AnswerType = parameter.AnswerType
        };
        if (!field.Required)
            result.MessageCode = "InvalidOptional";
        else if (!string.IsNullOrEmpty(messageCode))
        {
            result.MessageCode = messageCode;
            result.MessageArguments = arguments.ToList();
        }
        else if (!string.IsNullOrWhiteSpace(parameter.Question))
            result.Speech = parameter.Question;
        else
        {
            result.MessageCode = "FieldQuestion";
            result.MessageArguments = [field.Name];
        }
        return result;
    }

    private static bool IsNumber(string value)
    {
        const NumberStyles styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        // AMAZON.NUMBER may provide a normalized decimal point; direct API inputs may use the request's decimal separator.
        return decimal.TryParse(value, styles, SpeechLanguage.Culture(CultureInfo.CurrentUICulture.Name), out _)
            || decimal.TryParse(value, styles, CultureInfo.InvariantCulture, out _);
    }

    private static string NormalizeBoolean(string value) => value.ToLowerInvariant() switch
    {
        "ja" or "ein" or "an" or "aktiv" or "wahr" or "yes" or "on" or "oui" or "vrai" or "sí" or "si" or "verdadero" or "はい" or "有効" or "true" => "true",
        "nein" or "aus" or "inaktiv" or "falsch" or "no" or "off" or "non" or "faux" or "falso" or "いいえ" or "無効" or "false" => "false",
        _ => value
    };
}