using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FlowBlox.Integrations.Tests;

[TestClass]
public sealed class AlexaModelContractTests
{
    [TestMethod]
    [DataRow("en-US")]
    [DataRow("en-GB")]
    [DataRow("de-DE")]
    [DataRow("fr-FR")]
    [DataRow("ja-JP")]
    [DataRow("es-ES")]
    public void LanguageAndDialogModelsUseConsistentUnambiguousSlotTypes(string locale)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Models", locale + ".json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var model = document.RootElement.GetProperty("interactionModel");
        var intents = model.GetProperty("languageModel").GetProperty("intents")
            .EnumerateArray().ToDictionary(intent => intent.GetProperty("name").GetString()!);
        var typesBySlot = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var intent in intents.Values)
        {
            if (!intent.TryGetProperty("slots", out var slots))
                continue;
            foreach (var slot in slots.EnumerateArray())
            {
                var name = slot.GetProperty("name").GetString()!;
                var type = slot.GetProperty("type").GetString()!;
                if (typesBySlot.TryGetValue(name, out var previousType))
                    Assert.AreEqual(previousType, type, $"Conflicting types for slot {name} in {locale}.");
                typesBySlot[name] = type;
            }
        }

        foreach (var dialogIntent in model.GetProperty("dialog").GetProperty("intents").EnumerateArray())
        {
            var name = dialogIntent.GetProperty("name").GetString()!;
            var languageSlots = intents[name].GetProperty("slots").EnumerateArray()
                .ToDictionary(slot => slot.GetProperty("name").GetString()!);
            foreach (var slot in dialogIntent.GetProperty("slots").EnumerateArray())
            {
                var slotName = slot.GetProperty("name").GetString()!;
                Assert.IsTrue(languageSlots.ContainsKey(slotName), $"Dialog slot {slotName} is missing in {locale}.");
                Assert.AreEqual(
                    languageSlots[slotName].GetProperty("type").GetString(),
                    slot.GetProperty("type").GetString());
            }
        }
    }
}