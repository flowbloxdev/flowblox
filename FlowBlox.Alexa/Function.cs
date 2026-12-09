using System.Text;
using Alexa.NET;
using Alexa.NET.Request;
using Alexa.NET.Request.Type;
using Alexa.NET.Response;
using Amazon.Lambda.Core;
using FlowBlox.Integrations;
using FlowBlox.Integrations.Models;
using Newtonsoft.Json;

namespace FlowBlox.Alexa;

/// <summary>
/// Alexa Skills Kit Lambda entry point. Grant invocation only to the configured Alexa skill ID.
/// </summary>
public sealed class Function
{
    private readonly ISkillAssistantClient _client;
    private readonly string _skillId;
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(6)
    };

    public Function() : this(
        new FlowBloxSkillApiClient(
            Http,
            Environment.GetEnvironmentVariable("FLOWBLOX_SKILL_API_URL") ?? throw new InvalidOperationException("Skill API URL is missing."),
            Environment.GetEnvironmentVariable("FLOWBLOX_SKILL_SERVICE_SECRET") ?? throw new InvalidOperationException("Service secret is missing.")),
        Environment.GetEnvironmentVariable("FLOWBLOX_ALEXA_SKILL_ID") ?? throw new InvalidOperationException("Alexa skill ID is missing."))
    {
    }

    public Function(ISkillAssistantClient client, string skillId)
    {
        _client = client;
        _skillId = skillId;
    }

    public async Task<Stream> FunctionHandler(Stream input, ILambdaContext context)
    {
        using var reader = new StreamReader(input, Encoding.UTF8);
        var json = await reader.ReadToEndAsync();
        if (json.Length > 65536)
            throw new InvalidDataException("Alexa request exceeds the supported size.");
        var request = JsonConvert.DeserializeObject<global::Alexa.NET.Request.SkillRequest>(json)
            ?? throw new InvalidDataException("Alexa request is empty.");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        var response = await HandleAsync(request, deadline.Token);
        return new MemoryStream(Encoding.UTF8.GetBytes(SerializeResponse(response)));
    }

    public async Task<SkillResponse> HandleAsync(global::Alexa.NET.Request.SkillRequest request, CancellationToken token)
    {
        using var culture = new SpeechCultureScope(request.Request.Locale);
        var application = request.Context?.System?.Application?.ApplicationId;
        var user = request.Context?.System?.User?.UserId;
        if (string.IsNullOrEmpty(_skillId) || !string.Equals(application, _skillId, StringComparison.Ordinal)
            || string.IsNullOrEmpty(user))
            throw new UnauthorizedAccessException("Unexpected Alexa skill or user identity.");
        if ((DateTime.UtcNow - request.Request.Timestamp.ToUniversalTime()).Duration() > TimeSpan.FromSeconds(150))
            throw new UnauthorizedAccessException("Alexa request timestamp is outside the accepted window.");
        if (request.Request is SessionEndedRequest)
            return ResponseBuilder.Empty();
        var attributes = request.Session?.Attributes ?? new Dictionary<string, object>();
        var dialog = attributes.TryGetValue("dialogId", out var value) ? value?.ToString() : null;
        try
        {
            if (request.Request is LaunchRequest)
            {
                var status = await SendAsync("pairStatus", user, request.Request.RequestId, new CommandInvocation(), token);
                return ResponseBuilder.Ask(
                    status.Kind == "paired"
                        ? AlexaTexts.Get("Welcome")
                        : AlexaTexts.Get("PairInstructions"),
                    new Reprompt(AlexaTexts.Get("WhichCommand")));
            }
            if (request.Request is not IntentRequest intent)
                return ResponseBuilder.Tell(AlexaTexts.Get("Unsupported"));
            var name = intent.Intent.Name;
            if (name is "AMAZON.StopIntent" or "AMAZON.CancelIntent")
                return ResponseBuilder.Tell(AlexaTexts.Get("Cancelled"));
            if (name == "AMAZON.HelpIntent")
                return ResponseBuilder.Ask(AlexaTexts.Get("Help"), new Reprompt(AlexaTexts.Get("WhichCommand")));
            if (name == "PairIntent")
            {
                var code = GetSlot(intent, "Code").Replace(" ", string.Empty);
                var result = await _client.SendAssistantAsync(new FlowBlox.Integrations.Models.SkillRequest
                {
                    Operation = "pair",
                    ExternalUserId = user,
                    RequestId = request.Request.RequestId,
                    Code = code
                }, token);
                return ResponseBuilder.Tell(AlexaTexts.Get("CompareCode", string.Join(" ", result.ComparisonCode ?? string.Empty)));
            }
            if (name == "PairStatusIntent")
            {
                var status = await SendAsync("pairStatus", user, request.Request.RequestId, new CommandInvocation(), token);
                return ResponseBuilder.Tell(status.Kind == "paired" ? AlexaTexts.Get("Paired") : AlexaTexts.Get("PairNotConfirmed"));
            }

            var invocation = new CommandInvocation();
            if (name == "CommandIntent")
            {
                invocation.CommandName = GetSlot(intent, "Command");
            }
            else if (name is "AnswerIntent" or "NumberAnswerIntent" or "BooleanAnswerIntent")
            {
                if (string.IsNullOrEmpty(dialog))
                    return ResponseBuilder.Tell(AlexaTexts.Get("StartCommandFirst"));
                invocation.DialogId = dialog;
                invocation.Answer = GetSlot(intent, AnswerSlotName(name));
            }
            else if (name == "AMAZON.NoIntent")
            {
                if (string.IsNullOrEmpty(dialog)
                    || (attributes.TryGetValue("confirmation", out var pending) && pending?.ToString() == "true"))
                    return ResponseBuilder.Tell(AlexaTexts.Get("Cancelled"));
                invocation.DialogId = dialog;
                invocation.Answer = "false";
            }
            else if (name == "AMAZON.YesIntent")
            {
                if (string.IsNullOrEmpty(dialog))
                    return ResponseBuilder.Tell(AlexaTexts.Get("NoConfirmation"));
                invocation.DialogId = dialog;
                if (attributes.TryGetValue("confirmation", out var confirmation) && confirmation?.ToString() == "true")
                    invocation.Confirmed = true;
                else
                    invocation.Answer = "true";
            }
            else
                return ResponseBuilder.Tell(AlexaTexts.Get("UnknownCommand"));
            var response = await SendAsync("invoke", user, request.Request.RequestId, invocation, token);
            return BuildResponse(response);
        }
        catch (SkillApiException error)
        {
            return ResponseBuilder.Tell(error.ErrorCode switch
            {
                "not_paired" => AlexaTexts.Get("PairFirst"),
                "invalid_code" => AlexaTexts.Get("InvalidCode"),
                "rate_limited" => AlexaTexts.Get("RateLimited"),
                "request_expired" => AlexaTexts.Get("RequestExpired"),
                "response_timeout" => AlexaTexts.Get("ResponseTimeout"),
                _ => AlexaTexts.Get("ConnectionUnavailable")
            });
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            return ResponseBuilder.Tell(AlexaTexts.Get("ConnectionInterrupted"));
        }
    }

    private Task<SkillResult> SendAsync(
        string operation,
        string user,
        string requestId,
        CommandInvocation invocation,
        CancellationToken token)
    {
        invocation.Locale = SpeechLanguage.Normalize(System.Globalization.CultureInfo.CurrentUICulture.Name);
        return _client.SendAssistantAsync(new FlowBlox.Integrations.Models.SkillRequest
        {
            Operation = operation,
            ExternalUserId = user,
            RequestId = requestId,
            Payload = invocation
        }, token);
    }

    public static string SerializeResponse(SkillResponse response)
    {
        var document = Newtonsoft.Json.Linq.JObject.Parse(JsonConvert.SerializeObject(response));
        if (response.SessionAttributes?.TryGetValue("answerType", out var answerType) == true
            && answerType?.ToString() != "confirmation")
        {
            var intentName = answerType?.ToString() switch
            {
                "number" => "NumberAnswerIntent",
                "boolean" => "BooleanAnswerIntent",
                _ => "AnswerIntent"
            };
            var slotName = AnswerSlotName(intentName);
            document["response"]!["directives"] = Newtonsoft.Json.Linq.JArray.FromObject(new[]
            {
                new
                {
                    type = "Dialog.ElicitSlot",
                    slotToElicit = slotName,
                    updatedIntent = new
                    {
                        name = intentName,
                        confirmationStatus = "NONE",
                        slots = new Dictionary<string, object>
                        {
                            [slotName] = new { name = slotName, confirmationStatus = "NONE" }
                        }
                    }
                }
            });
        }
        return document.ToString(Formatting.None);
    }

    private static string AnswerSlotName(string intentName) => intentName switch
    {
        "NumberAnswerIntent" => "NumberAnswer",
        "BooleanAnswerIntent" => "BooleanAnswer",
        _ => "TextAnswer"
    };

    private static string GetSlot(IntentRequest request, string name) =>
        request.Intent.Slots.TryGetValue(name, out var slot) ? slot.Value ?? string.Empty : string.Empty;

    public static string RenderSpeech(SkillResult result)
    {
        if (!string.IsNullOrEmpty(result.MessageCode))
            return AlexaTexts.Get(result.MessageCode, result.MessageArguments.Cast<object>().ToArray());
        if (!string.IsNullOrWhiteSpace(result.Speech))
            return result.Speech;
        return AlexaTexts.Get(result.Kind switch
        {
            "started" => "Started",
            "error" => "ExecutionFailed",
            _ => "Processed"
        });
    }

    private static SkillResponse BuildResponse(SkillResult result)
    {
        if (result.Kind == "expired")
            return ResponseBuilder.Tell(AlexaTexts.Get("RequestExpired"));
        var speech = RenderSpeech(result);
        if (result.Kind is not ("question" or "confirmation"))
            return ResponseBuilder.Tell(speech);
        var response = ResponseBuilder.Ask(speech, new Reprompt(speech));
        response.SessionAttributes = new Dictionary<string, object>
        {
            ["dialogId"] = result.DialogId ?? string.Empty,
            ["confirmation"] = result.Kind == "confirmation" ? "true" : "false",
            ["answerType"] = result.Kind == "question" ? result.AnswerType ?? "text" : "confirmation"
        };
        return response;
    }
}