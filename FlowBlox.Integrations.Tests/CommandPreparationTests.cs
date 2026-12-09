using FlowBlox.Integrations.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FlowBlox.Integrations.Tests;

[TestClass]
public sealed class CommandPreparationTests
{
    [TestMethod]
    public void MissingOptionalInputDoesNotPrompt()
    {
        var result = CommandPreparation.Prepare(
            [new CommandField { Name = "optional" }, new CommandField { Name = "flag", Required = true, Value = "false" }],
            [], new Dictionary<string, string>());
        Assert.AreEqual("ready", result.Kind);
    }

    [TestMethod]
    public void MissingRequiredInputUsesConfiguredQuestion()
    {
        var result = CommandPreparation.Prepare(
            [new CommandField { Name = "year", Required = true }],
            [new SpeechParameter { FieldName = "year", AllowInput = true, Question = "Welches Jahr?" }],
            new Dictionary<string, string>());
        Assert.AreEqual("question", result.Kind);
        Assert.AreEqual("Welches Jahr?", result.Speech);
        Assert.AreEqual("year", result.FieldName);
    }

    [TestMethod]
    public void SecretRequiredInputNeverEntersVoiceDialog()
    {
        var result = CommandPreparation.Prepare(
            [new CommandField { Name = "secret", Required = true, Secret = true }],
            [new SpeechParameter { FieldName = "secret", AllowInput = true }],
            new Dictionary<string, string>());
        Assert.AreEqual("error", result.Kind);
    }

    [TestMethod]
    public void FixedProfileValueCannotBeOverridden()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => CommandPreparation.Prepare(
            [new CommandField { Name = "flag", Value = "true" }], [],
            new Dictionary<string, string> { ["flag"] = "false" }));
    }

    [TestMethod]
    public void RemovedFieldCannotBeSuppliedUsingStaleMetadata()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => CommandPreparation.Prepare(
            [], [new SpeechParameter { FieldName = "old", AllowInput = true }],
            new Dictionary<string, string> { ["old"] = "value" }));
    }

    [TestMethod]
    public void BooleanFalseIsAcceptedAndNormalized()
    {
        var fields = new[] { new CommandField { Name = "flag", Required = true } };
        var result = CommandPreparation.Prepare(fields,
            [new SpeechParameter { FieldName = "flag", AllowInput = true, AnswerType = "boolean" }],
            new Dictionary<string, string> { ["flag"] = "nein" });
        Assert.AreEqual("ready", result.Kind);
        Assert.AreEqual("false", fields[0].Value);
    }

    [TestMethod]
    public void InvalidChoicePromptsAgain()
    {
        var result = CommandPreparation.Prepare(
            [new CommandField { Name = "mode", Required = true, AllowedValues = ["on", "off"] }],
            [new SpeechParameter { FieldName = "mode", AllowInput = true }],
            new Dictionary<string, string> { ["mode"] = "invalid" });
        Assert.AreEqual("question", result.Kind);
    }

    [TestMethod]
    public void SynchronizationAddsFieldsWithoutLosingExistingQuestions()
    {
        var configuration = new SpeechProjectConfiguration
        {
            Parameters = [new SpeechParameter { FieldName = "old", Question = "Existing?" }]
        };
        var removed = SpeechConfigurationSync.Synchronize(configuration, ["new"]);
        CollectionAssert.AreEqual(new[] { "old" }, removed.ToArray());
        Assert.AreEqual("Existing?", configuration.Parameters.Single(item => item.FieldName == "old").Question);
        Assert.IsTrue(configuration.Parameters.Any(item => item.FieldName == "new"));
    }

    [TestMethod]
    public void FullSpokenSentenceMatchesExtractedCommandWithoutLosingOnOffMeaning()
    {
        var on = new SpeechCommand { Name = "Schalte die Alarmanlage ein" };
        Assert.IsTrue(SpeechConfigurationSync.Matches(on, "die Alarmanlage ein"));
        Assert.IsTrue(SpeechConfigurationSync.Matches(on, "Alarmanlage ein"));
        Assert.IsFalse(SpeechConfigurationSync.Matches(on, "die Alarmanlage aus"));
    }

    [TestMethod]
    public void RequiredInputWithoutCustomQuestionUsesFieldSpecificDefault()
    {
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        var result = CommandPreparation.Prepare(
            [new CommandField { Name = "XY", Required = true }],
            [new SpeechParameter { FieldName = "XY", AllowInput = true }],
            new Dictionary<string, string>());
        Assert.AreEqual("question", result.Kind);
        Assert.AreEqual("FieldQuestion", result.MessageCode);
        CollectionAssert.AreEqual(new[] { "XY" }, result.MessageArguments);
        Assert.AreEqual(string.Empty, result.Speech);
    }
}