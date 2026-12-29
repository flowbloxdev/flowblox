using Newtonsoft.Json.Linq;
using FlowBlox.Core.Models.Components.Modifier;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Components.IO;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.Agents;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.Project;


namespace FlowBloxTest.Models;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public class AgentConversationTests
{
    [TestMethod]
    public void ConversationCorpusUsesTheConfiguredSourceSeparator()
    {
        var messages = new[]
        {
            new AIChatMessage { Role = "user", Content = "Question" },
            new AIChatMessage { Role = "assistant", Content = "Reply" }
        };

        Assert.AreEqual("--- SOURCE ---\nuser\nQuestion\n--- SOURCE ---\nassistant\nReply",
            ConversationFile.FormatCorpus(messages, new ConversationFile().SourceSeparator));
        Assert.AreEqual("=== TURN ===\nuser\nQuestion\n=== TURN ===\nassistant\nReply",
            ConversationFile.FormatCorpus(messages, "=== TURN ==="));
    }

    [TestMethod]
    public void ToolParameterGridUsesOutputFieldTypesAndRequiredProperties()
    {
        var block = new ToolApiCallFlowBlock
        {
            Parameters =
            [
                new ToolApiParameter { Name = "values", IsArray = true, IsRequired = true, Description = "Selected values", Field = new FieldElement { FieldType = new TypeElement { FieldType = FieldTypes.Text } } },
                new ToolApiParameter { Name = "updates" },
                new ToolApiParameter { Name = "recursive", Field = new FieldElement { FieldType = new TypeElement { FieldType = FieldTypes.Boolean } } }
            ]
        };

        var schema = block.CreateParameterSchema();
        Assert.AreEqual("array", (string)schema.SelectToken("properties.values.type"));
        Assert.IsNull(block.Parameters[1].Type);
        Assert.AreEqual("Selected values", (string)schema.SelectToken("properties.values.description"));
        Assert.IsNull(schema.SelectToken("properties.updates.type"));
        Assert.AreEqual("boolean", (string)schema.SelectToken("properties.recursive.type"));
        CollectionAssert.AreEqual(new[] { "values" }, schema["required"].Values<string>().ToArray());
        block.Parameters.Add(new ToolApiParameter { Name = "values" });
        Assert.ThrowsExactly<InvalidDataException>(() => block.CreateParameterSchema());
    }

    [TestMethod]
    public void ToolParameterFieldsExposeScalarsAndCompactJson()
    {
        var values = new FieldElement { Name = "Values" };
        var recursive = new FieldElement { Name = "Recursive" };
        var options = new FieldElement { Name = "Options" };
        var block = new ToolApiCallFlowBlock
        {
            Parameters =
            [
                new ToolApiParameter { Name = "values", IsArray = true, Field = values },
                new ToolApiParameter { Name = "recursive", Field = recursive },
                new ToolApiParameter { Name = "options", Field = options }
            ]
        };

        var result = block.MapArguments(JObject.Parse("""{"values":["Value1","Value2"],"recursive":true,"options":{"limit":5}}"""));
        CollectionAssert.AreEqual(new[] { values, recursive, options }, block.Fields);
        Assert.AreEqual("""["Value1","Value2"]""", result[values]);
        Assert.AreEqual("True", result[recursive]);
        Assert.AreEqual("""{"limit":5}""", result[options]);
        Assert.IsNull(block.MapArguments(new JObject())[recursive]);
    }

    [TestMethod]
    public void AgentBranchCanRestoreVersionIndependentNotificationOverride()
    {
        var block = new ToolApiCallFlowBlock();
        const BaseFlowBlock.BaseFlowBlockNotifications skipped = BaseFlowBlock.BaseFlowBlockNotifications.PreconditionsNotMet;
        block.OverriddenNotificationEntries.Add(new OverriddenNotificationEntry
        {
            TypeName = "FlowBlox.Core.Models.FlowBlocks.Base.BaseFlowBlock+BaseFlowBlockNotifications, FlowBlox.Core",
            Overrides = { [(long)skipped] = NotificationType.None }
        });

        Assert.AreEqual(NotificationType.None, block.GetCurrentNotificationType(skipped));
        Assert.AreEqual(NotificationType.Error, block.GetCurrentNotificationType(BaseFlowBlock.BaseFlowBlockNotifications.UnexpectedError));
        block.OverrideNotificationType(skipped, NotificationType.Warning);
        Assert.IsFalse(block.HasOverriddenNotifications);
    }

    [TestMethod]
    public void CompactionPreservesTheLastRequestAndToolResultForTheNextPrompt()
    {
        var history = new AgentConversation();
        history.Messages.Add(new AIChatMessage { Role = "user", Content = new string('a', 1100) });
        history.Messages.Add(new AIChatMessage { Role = "assistant", Content = "request" });
        history.Messages.Add(new AIChatMessage { Role = "user", Content = "result" });
        Assert.IsFalse(history.NeedsSummary(0));
        Assert.IsTrue(history.NeedsSummary(1024));
        history.ApplySummary("notes");
        Assert.AreEqual("notes", history.Summary);
        CollectionAssert.AreEqual(new[] { "assistant", "user" }, history.Messages.Select(message => message.Role).ToArray());
        CollectionAssert.AreEqual(new[] { "request", "result" }, history.Messages.Select(message => message.Content).ToArray());
    }

    [TestMethod]
    public void StartingOverArchivesThePreviousConversation()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(root.FullName, "session.json");
            var first = new AgentConversation();
            first.Messages.Add(new AIChatMessage { Role = "user", Content = "previous" });
            first.Save(path, false);

            var next = AgentConversation.Load(path, false);
            next.Messages.Add(new AIChatMessage { Role = "user", Content = "new" });
            next.Save(path, true);

            var archived = AgentConversation.Load(Directory.GetFiles(root.FullName, "*.bak").Single(), true);
            Assert.AreEqual("previous", archived.Messages.Single().Content);
            Assert.AreEqual("new", AgentConversation.Load(path, true).Messages.Single().Content);
            Assert.AreNotEqual(first.Revision, next.Revision);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [TestMethod]
    public void ParsesDsmlWhenJsonIsUnavailable()
    {
        var dsml = """
            <||DSML||tool_calls><||DSML||invoke name="inspect"><||DSML||parameter name="recursive" string="false">true</||DSML||parameter></||DSML||invoke></||DSML||tool_calls>
            """;
        var modifier = new DsmlToJsonModifier();
        var parsed = JObject.Parse(modifier.Modify(null, dsml));
        var quoted = new JObject { ["example"] = dsml }.ToString();
        Assert.AreEqual(quoted, modifier.Modify(null, quoted));
        Assert.AreEqual("plain text", modifier.Modify(null, "plain text"));
        Assert.IsTrue(parsed.SelectToken("toolCalls[0].arguments.recursive")!.Value<bool>());
    }

    [TestMethod]
    public void ResponseModifierParsesFencedJsonAndRejectsBatchedCalls()
    {
        var stripFence = new RegexReplaceModifier { Search = @"(?is)\A\s*```(?:json|dsml)?[ \t]*\r?\n(.*?)\s*```\s*\z", Replace = "$1" };
        var modifier = new DsmlToJsonModifier { ValidateAgentResponse = true };
        var result = modifier.Modify(null, stripFence.Modify(null, "```json\n{\"final\":true,\"assistantMessage\":\"done\"}\n```"));
        Assert.IsFalse(JObject.Parse(result).Value<bool>("answerExpected"));
        Assert.ThrowsExactly<InvalidDataException>(() => modifier.Modify(null, """
            {"final":false,"toolCalls":[{"toolName":"read","arguments":{}},{"toolName":"read","arguments":{}}]}
            """));
    }

    [TestMethod]
    public void InfersMissingFinalOnlyForAnUnambiguousToolRequest()
    {
        var request = AgentConversation.Parse("""{"toolCalls":[{"toolName":"read","arguments":{}}]}""");
        Assert.AreEqual(JTokenType.Boolean, request["final"]!.Type);
        Assert.IsFalse(request.Value<bool>("final"));
        Assert.ThrowsExactly<InvalidDataException>(() => AgentConversation.Parse("""
            {"assistantMessage":"done","toolCalls":[{"toolName":"read","arguments":{}}]}
            """));
        Assert.ThrowsExactly<InvalidDataException>(() => AgentConversation.Parse("""
            {"final":"false","toolCalls":[{"toolName":"read","arguments":{}}]}
            """));
    }

    [TestMethod]
    public void RejectsConflictingFinalAndToolCall()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => AgentConversation.Parse("""
            {"final":true,"assistantMessage":"done","toolCalls":[{"toolName":"read","arguments":{}}]}
            """));
    }

    [TestMethod]
    public void FieldConditionOnlyAcceptsExistingFilesUnderTheSpecifiedDirectory()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var folder = root.CreateSubdirectory("data");
            var child = folder.CreateSubdirectory("nested");
            File.WriteAllText(Path.Combine(child.FullName, "valid..txt"), "data");
            File.WriteAllText(Path.Combine(root.FullName, "private.txt"), "private");
            var condition = new ComparisonCondition { Operator = ComparisonOperator.FileWithinDirectory, Value = folder.FullName };
            Assert.IsTrue(condition.Compare("nested/valid..txt"));
            Assert.IsFalse(condition.Compare("../private.txt"));
            Assert.IsFalse(condition.Compare(@"..\\private.txt"));
            Assert.IsFalse(condition.Compare("nested/../../private.txt"));
            Assert.IsFalse(condition.Compare(Path.Combine(child.FullName, "valid..txt")));
            Assert.IsFalse(condition.Compare("nested"));
            Assert.IsFalse(condition.Compare("missing.txt"));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [TestMethod]
    public void ParentDirectoriesApplyToPlaceholdersWithoutChangingProjectIdentity()
    {
        var project = new FlowBloxProject
        {
            ProjectName = "Child",
            ParentInputDirectory = "input",
            ParentOutputDirectory = "output"
        };
        var fields = project.GetProjectPropertyElements().ToDictionary(item => item.Key, item => item.Value);
        Assert.AreEqual("Child", fields["Name"]);
        Assert.AreEqual("input", fields["InputDirectory"]);
        Assert.AreEqual("output", fields["OutputDirectory"]);
    }
}
