using FlowBlox.Alexa;
using FlowBlox.Integrations.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Integrations.Tests;

[TestClass]
public sealed class AlexaDialogTests
{
    [TestMethod]
    public async Task OldAlexaRequestIsRejectedBeforeRelayCall()
    {
        var client = new FakeClient();
        var function = new Function(client, "expected");
        var request = Request("expected", "LaunchRequest");
        request.Request.Timestamp = DateTime.UtcNow.AddMinutes(-10);
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => function.HandleAsync(request, CancellationToken.None));
        Assert.IsNull(client.Last);
    }

    [TestMethod]
    public async Task ForeignSkillIsRejectedBeforeRelayCall()
    {
        var client = new FakeClient();
        var function = new Function(client, "expected");
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            function.HandleAsync(Request("other", "LaunchRequest"), CancellationToken.None));
        Assert.IsNull(client.Last);
    }

    [TestMethod]
    public async Task SpokenCommandUsesAuthenticatedAlexaUser()
    {
        var client = new FakeClient { Result = new SkillResult { Kind = "started", Speech = "Started." } };
        var function = new Function(client, "expected");
        await function.HandleAsync(Request("expected", "IntentRequest", "CommandIntent", "Command", "synthetic"), CancellationToken.None);
        Assert.AreEqual("synthetic-user", client.Last!.ExternalUserId);
        Assert.AreEqual("synthetic", client.Last.Payload.CommandName);
    }

    [TestMethod]
    [DataRow("text", "AnswerIntent", "TextAnswer")]
    [DataRow("number", "NumberAnswerIntent", "NumberAnswer")]
    [DataRow("boolean", "BooleanAnswerIntent", "BooleanAnswer")]
    public async Task MissingRequiredValueProducesSlotElicitation(string answerType, string expectedIntent, string expectedSlot)
    {
        var client = new FakeClient
        {
            Result = new SkillResult { Kind = "question", DialogId = "dialog", FieldName = "year", AnswerType = answerType, Speech = "Which year?" }
        };
        var function = new Function(client, "expected");
        var response = await function.HandleAsync(Request("expected", "IntentRequest", "CommandIntent", "Command", "synthetic"), CancellationToken.None);
        var json = JObject.Parse(Function.SerializeResponse(response));
        Assert.AreEqual("Dialog.ElicitSlot", (string?)json["response"]?["directives"]?[0]?["type"]);
        Assert.AreEqual(expectedIntent, (string?)json["response"]?["directives"]?[0]?["updatedIntent"]?["name"]);
        Assert.AreEqual(expectedSlot, (string?)json["response"]?["directives"]?[0]?["slotToElicit"]);
        Assert.AreEqual(expectedSlot, (string?)json["response"]?["directives"]?[0]?["updatedIntent"]?["slots"]?[expectedSlot]?["name"]);
        Assert.AreEqual("dialog", (string?)json["sessionAttributes"]?["dialogId"]);
    }

    [TestMethod]
    public async Task NoIsAValueWhenBooleanQuestionIsOpen()
    {
        var client = new FakeClient();
        var function = new Function(client, "expected");
        var request = Request("expected", "IntentRequest", "AMAZON.NoIntent");
        request.Session.Attributes = new Dictionary<string, object> { ["dialogId"] = "dialog", ["confirmation"] = "false" };
        await function.HandleAsync(request, CancellationToken.None);
        Assert.AreEqual("false", client.Last!.Payload.Answer);
        Assert.IsFalse(client.Last.Payload.Confirmed);
    }

    [TestMethod]
    public async Task NoCancelsExecutionConfirmationWithoutRelayCall()
    {
        var client = new FakeClient();
        var function = new Function(client, "expected");
        var request = Request("expected", "IntentRequest", "AMAZON.NoIntent");
        request.Session.Attributes = new Dictionary<string, object> { ["dialogId"] = "dialog", ["confirmation"] = "true" };
        await function.HandleAsync(request, CancellationToken.None);
        Assert.IsNull(client.Last);
    }

    [TestMethod]
    public async Task ExpiredRequestIsReportedAsDiscardedInsteadOfStarted()
    {
        using var culture = new SpeechCultureScope("de-DE");
        var client = new FakeClient { Result = new SkillResult { Kind = "expired" } };
        var function = new Function(client, "expected");
        var response = await function.HandleAsync(
            Request("expected", "IntentRequest", "CommandIntent", "Command", "synthetic"),
            CancellationToken.None);
        var json = JObject.Parse(Function.SerializeResponse(response));
        Assert.AreEqual(AlexaTexts.Get("RequestExpired"), (string?)json["response"]?["outputSpeech"]?["text"]);
    }

    [TestMethod]
    [DataRow("en-US", "Started. Details are in the web app.", "en-US")]
    [DataRow("en-GB", "Started. Details are in the web app.", "en-US")]
    [DataRow("de-DE", "Gestartet. Details findest du in der Web-App.", "de-DE")]
    [DataRow("fr-FR", "C'est lancé. Les détails sont dans l'application web.", "fr-FR")]
    [DataRow("ja-JP", "開始しました。詳細はウェブアプリで確認できます。", "ja-JP")]
    [DataRow("es-ES", "Iniciado. Los detalles están en la aplicación web.", "es-ES")]
    [DataRow("it-IT", "Started. Details are in the web app.", "en-US")]
    public async Task NeutralStartResultIsVoicedInTheRequestLanguage(
        string locale,
        string expectedSpeech,
        string expectedRelayLocale)
    {
        using var callerCulture = new SpeechCultureScope("de-DE");
        var client = new FakeClient { Result = new SkillResult { Kind = "started", MessageCode = "Started" } };
        var function = new Function(client, "expected");
        var request = Request("expected", "IntentRequest", "CommandIntent", "Command", "Alarmanlage ein");
        request.Request.Locale = locale;
        var response = await function.HandleAsync(request, CancellationToken.None);
        var json = JObject.Parse(Function.SerializeResponse(response));
        Assert.AreEqual(expectedSpeech, (string?)json["response"]?["outputSpeech"]?["text"]);
        Assert.AreEqual(expectedRelayLocale, client.Last!.Payload.Locale);
        Assert.AreEqual("Alarmanlage ein", client.Last.Payload.CommandName);
        Assert.AreEqual("de-DE", System.Globalization.CultureInfo.CurrentUICulture.Name);
    }

    [TestMethod]
    [DataRow("en-US", "What is the value for input parameter year?")]
    [DataRow("de-DE", "Wie lautet der Wert für Eingabeparameter year?")]
    [DataRow("fr-FR", "Quelle est la valeur du paramètre d'entrée year ?")]
    [DataRow("ja-JP", "入力パラメーターyearの値を教えてください。")]
    [DataRow("es-ES", "¿Cuál es el valor del parámetro de entrada year?")]
    public void RequiredQuestionIsNeutralUntilAlexaRendersIt(string locale, string expectedSpeech)
    {
        using var culture = new SpeechCultureScope(locale);
        var result = CommandPreparation.Prepare(
            [new CommandField { Name = "year", Required = true }],
            [new SpeechParameter { FieldName = "year", AllowInput = true }],
            new Dictionary<string, string>());
        Assert.AreEqual("question", result.Kind);
        Assert.AreEqual(string.Empty, result.Speech);
        Assert.AreEqual(expectedSpeech, Function.RenderSpeech(result));
    }

    [TestMethod]
    public void CustomQuestionRemainsExactlyAsConfiguredInAnotherLanguage()
    {
        using var culture = new SpeechCultureScope("ja-JP");
        var result = CommandPreparation.Prepare(
            [new CommandField { Name = "year", Required = true }],
            [new SpeechParameter { FieldName = "year", AllowInput = true, Question = "Welches Jahr möchtest du?" }],
            new Dictionary<string, string>());
        Assert.IsNull(result.MessageCode);
        Assert.AreEqual("Welches Jahr möchtest du?", Function.RenderSpeech(result));
    }

    [TestMethod]
    [DataRow("en-US", "yes", "3.5")]
    [DataRow("de-DE", "ja", "3,5")]
    [DataRow("fr-FR", "oui", "3,5")]
    [DataRow("ja-JP", "はい", "3.5")]
    [DataRow("es-ES", "sí", "3,5")]
    public void LocalizedAnswersAreAcceptedWithoutTreatingZeroOrFalseAsMissing(
        string locale,
        string booleanAnswer,
        string numberAnswer)
    {
        using var culture = new SpeechCultureScope(locale);
        var fields = new[]
        {
            new CommandField { Name = "flag", Required = true },
            new CommandField { Name = "amount", Required = true },
            new CommandField { Name = "zero", Required = true, Value = "0" },
            new CommandField { Name = "disabled", Required = true, Value = "false" }
        };
        var result = CommandPreparation.Prepare(fields,
            [
                new SpeechParameter { FieldName = "flag", AllowInput = true, AnswerType = "boolean" },
                new SpeechParameter { FieldName = "amount", AllowInput = true, AnswerType = "number" }
            ],
            new Dictionary<string, string> { ["flag"] = booleanAnswer, ["amount"] = numberAnswer });
        Assert.AreEqual("ready", result.Kind);
        Assert.AreEqual("true", fields[0].Value);
        Assert.AreEqual(numberAnswer, fields[1].Value);
    }

    [TestMethod]
    [DataRow("AnswerIntent", "TextAnswer", "A sample value")]
    [DataRow("NumberAnswerIntent", "NumberAnswer", "2026")]
    [DataRow("BooleanAnswerIntent", "BooleanAnswer", "true")]
    public async Task TypedAnswerUsesTheSlotRequestedByTheDialog(
        string intent,
        string slot,
        string answer)
    {
        var client = new FakeClient();
        var request = Request("expected", "IntentRequest", intent, slot, answer);
        request.Session.Attributes = new Dictionary<string, object> { ["dialogId"] = "dialog" };
        await new Function(client, "expected").HandleAsync(request, CancellationToken.None);
        Assert.AreEqual(answer, client.Last!.Payload.Answer);
        Assert.AreEqual("dialog", client.Last.Payload.DialogId);
    }

    private static global::Alexa.NET.Request.SkillRequest Request(
        string skill,
        string type,
        string? intent = null,
        string? slot = null,
        string? value = null)
    {
        var json = new JObject
        {
            ["version"] = "1.0",
            ["context"] = new JObject { ["System"] = new JObject
            {
                ["application"] = new JObject { ["applicationId"] = skill },
                ["user"] = new JObject { ["userId"] = "synthetic-user" }
            }},
            ["session"] = new JObject { ["attributes"] = new JObject() },
            ["request"] = new JObject
            {
                ["type"] = type,
                ["requestId"] = "synthetic-request",
                ["timestamp"] = DateTime.UtcNow.ToString("O"),
                ["locale"] = "de-DE"
            }
        };
        if (intent != null)
            json["request"]!["intent"] = new JObject
            {
                ["name"] = intent,
                ["slots"] = slot == null ? new JObject() : new JObject { [slot] = new JObject { ["name"] = slot, ["value"] = value } }
            };
        return JsonConvert.DeserializeObject<global::Alexa.NET.Request.SkillRequest>(json.ToString())!;
    }

    private sealed class FakeClient : ISkillAssistantClient
    {
        public Models.SkillRequest? Last { get; private set; }
        public SkillResult Result { get; set; } = new() { Kind = "started", Speech = "Started." };

        public Task<SkillResult> SendAssistantAsync(Models.SkillRequest request, CancellationToken cancellationToken)
        {
            Last = request;
            return Task.FromResult(Result);
        }
    }
}