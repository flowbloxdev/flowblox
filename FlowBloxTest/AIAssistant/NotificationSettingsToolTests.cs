using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Tools.Handler;
using FlowBlox.AIAssistant.Tools.Util;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.FlowBlocks.Logic;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class NotificationSettingsToolTests
{
    [TestMethod]
    public async Task BatchOverrideAndReset_UseEnumDefaultsAndExposeCurrentSettings()
    {
        var project = new FlowBloxProject();
        using var registry = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = project.FlowBloxRegistry.CreateFlowBlockUnregistered<ValidationFlowBlock>();
        project.FlowBloxRegistry.Register(block);
        block.Name = "ValidateInput";
        var context = new AssistantComponentContext(block, project.FlowBloxRegistry, () => true, value => value);
        using var scope = ToolHandlerUtilities.BeginComponentScope(context);
        var initial = await new GetNotificationSettingsHandler().HandleAsync(new JObject { ["flowBlockName"] = block.Name }, default);
        Assert.IsTrue(initial.Ok);
        var entries = (JArray)initial.Result["notifications"]!;
        var error = entries.OfType<JObject>().Single(item => item.Value<string>("key")!.EndsWith(".ValidationError", StringComparison.Ordinal));
        var warning = entries.OfType<JObject>().Single(item => item.Value<string>("key")!.EndsWith(".ValidationWarning", StringComparison.Ordinal));
        var updates = new JArray(
            new JObject { ["key"] = error["key"], ["level"] = "Warning" },
            new JObject { ["key"] = warning["key"], ["level"] = "None" });
        var handler = new UpdateNotificationSettingsHandler();

        var changed = await handler.HandleAsync(new JObject { ["flowBlockName"] = block.Name, ["updates"] = updates }, default);

        Assert.IsTrue(changed.Ok);
        Assert.AreEqual(NotificationType.Warning, block.GetCurrentNotificationType(ValidationFlowBlock.ValidationNotifications.ValidationError));
        Assert.AreEqual(NotificationType.None, block.GetCurrentNotificationType(ValidationFlowBlock.ValidationNotifications.ValidationWarning));
        var reset = await handler.HandleAsync(new JObject
        {
            ["flowBlockName"] = block.Name,
            ["key"] = error["key"],
            ["reset"] = true
        }, default);
        Assert.IsTrue(reset.Ok);
        Assert.AreEqual(NotificationType.Error, block.GetCurrentNotificationType(ValidationFlowBlock.ValidationNotifications.ValidationError));
        Assert.AreEqual(NotificationType.None, block.GetCurrentNotificationType(ValidationFlowBlock.ValidationNotifications.ValidationWarning));
    }

    [TestMethod]
    public async Task InvalidBatch_DoesNotApplyEarlierValidUpdates()
    {
        var project = new FlowBloxProject();
        using var registry = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = project.FlowBloxRegistry.CreateFlowBlockUnregistered<ValidationFlowBlock>();
        project.FlowBloxRegistry.Register(block);
        block.Name = "ValidateInput";
        using var scope = ToolHandlerUtilities.BeginComponentScope(
            new AssistantComponentContext(block, project.FlowBloxRegistry, () => true, value => value));
        var key = NotificationSettings.Key(ValidationFlowBlock.ValidationNotifications.ValidationError);

        var response = await new UpdateNotificationSettingsHandler().HandleAsync(new JObject
        {
            ["flowBlockName"] = block.Name,
            ["updates"] = new JArray(
                new JObject { ["key"] = key, ["level"] = "None" },
                new JObject { ["key"] = "Unknown.Notification", ["level"] = "Warning" })
        }, default);

        Assert.IsFalse(response.Ok);
        Assert.AreEqual(NotificationType.Error, block.GetCurrentNotificationType(ValidationFlowBlock.ValidationNotifications.ValidationError));
        Assert.IsFalse(block.HasOverriddenNotifications);
    }
}
