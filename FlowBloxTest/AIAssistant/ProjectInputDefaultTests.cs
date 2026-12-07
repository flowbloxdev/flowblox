using FlowBlox.AIAssistant.Tools.Util;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Runner;
using FlowBlox.Core.Runner.Contracts;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ProjectInputDefaultTests
{
    [TestMethod]
    public void MissingInputs_StayOmittedAndMetadataExposesOnlyProjectDefaults()
    {
        var project = new FlowBloxProject
        {
            FlowBlocks = [],
            UserFields =
            [
                CreateInput("Input", "Default", "Local override"),
                CreateInput("Password", null, "Local password", password: true)
            ]
        };

        var inputs = ProjectExecutionToolUtilities.ResolveInputParameters(null, project);
        var metadata = SkillProjectMetadataReader.Read(project, "project.fbprj");

        Assert.IsEmpty(inputs);
        Assert.AreEqual("Default", metadata.InputFieldMetadata["Input"].DefaultValue);
        Assert.IsNull(metadata.InputFieldMetadata["Password"].DefaultValue);
    }

    [TestMethod]
    [DataRow(null, "")]
    [DataRow("", "")]
    [DataRow("Explicit", "Explicit")]
    public void InputResolution_PreservesExplicitValuesForRuntimeFallback(string? value, string expected)
    {
        var project = new FlowBloxProject { UserFields = [CreateInput("Input", "Default", "Local")] };

        var inputs = ProjectExecutionToolUtilities.ResolveInputParameters(new JObject { ["Input"] = value }, project);

        Assert.AreEqual(expected, inputs["Input"]);
    }

    [TestMethod]
    public void InputResolution_FalseAndZeroOverrideDefaults()
    {
        var project = new FlowBloxProject
        {
            UserFields = [CreateInput("Boolean", "True", null), CreateInput("Number", "42", null)]
        };

        var inputs = ProjectExecutionToolUtilities.ResolveInputParameters(
            new JObject { ["Boolean"] = false, ["Number"] = 0 }, project);

        Assert.AreEqual("False", inputs["Boolean"]);
        Assert.AreEqual("0", inputs["Number"]);
    }

    [TestMethod]
    public void DebugInputs_PreserveLocalVaultReferencesWhenOverlayingResolvedParameters()
    {
        var project = new FlowBloxProject
        {
            UserFields =
            [
                CreateInput("Patient", null, "Local patient"),
                CreateInput("Password", null, "$Vault::LoginPassword", password: true)
            ]
        };
        var parameters = new JObject();
        parameters.AddAnnotation(new ProjectExecutionToolUtilities.ResolvedInputParameters(
            new Dictionary<string, string> { ["Patient"] = "Test patient" }));

        var inputs = ProjectExecutionToolUtilities.ResolveInputParameters(parameters, project, useLocalInputValues: true);

        Assert.AreEqual("Test patient", inputs["Patient"]);
        Assert.AreEqual("$Vault::LoginPassword", inputs["Password"]);
        Assert.AreEqual("Local patient", project.UserFields[0].StringValue);
    }

    [TestMethod]
    [DataRow(null, false, "Default")]
    [DataRow("", false, "Default")]
    [DataRow("Explicit", false, "Explicit")]
    [DataRow(null, true, "Local override")]
    [DataRow("", true, "Default")]
    [DataRow("Explicit", true, "Explicit")]
    public void Runner_UsesLocalDebugInputsAndHonorsExplicitParameterFallback(string? value, bool useLocalInputs, string expected)
    {
        var previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        var directory = Path.Combine(Environment.CurrentDirectory, "TestResults", "runner-default-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var project = new FlowBloxProject { ProjectName = "Input defaults" };
            FlowBloxProjectManager.Instance.ActiveProject = project;
            var registry = project.FlowBloxRegistry;
            var start = registry.CreateFlowBlockUnregistered<StartFlowBlock>();
            registry.PostProcessFlowBlockCreated(start);
            registry.Register(start);
            var output = registry.CreateFlowBlockUnregistered<ProjectOutputFlowBlock>();
            registry.PostProcessFlowBlockCreated(output);
            registry.Register(output);
            output.ReferencedFlowBlocks.Add(start);
            var field = registry.CreateUserField(UserFieldTypes.Input, FieldTypes.Text, "Input");
            field.DefaultValue = "Default";
            field.StringValue = "Local override";
            output.MappingEntries.Add(new ProjectOutputMappingEntry { Field = field, OutputPropertyName = "Text" });
            var path = Path.Combine(directory, "project.fbprj");
            project.Save(path);
            var parameters = value == null ? null : new JObject { ["Input"] = value };
            var request = new RunnerRequest
            {
                EnableAppNotifications = false,
                ProjectFile = path,
                UserFields = ProjectExecutionToolUtilities.ResolveInputParameters(parameters, project, useLocalInputs)
            };

            var response = FlowBloxProjectRunner.Run(request);

            Assert.IsTrue(response.Success, response.Exception ?? response.ErrorMessage);
            Assert.AreEqual(expected, response.Outputs.Values.Single().Single().Values["Text"]);
        }
        finally
        {
            FlowBloxProjectManager.Instance.ActiveProject = previousProject;
            Directory.Delete(directory, recursive: true);
        }
    }

    private static FieldElement CreateInput(string name, string? defaultValue, string? localValue, bool password = false) => new(FieldTypes.Text)
    {
        Name = name,
        UserField = true,
        UserFieldType = UserFieldTypes.Input,
        IsPassword = password,
        DefaultValue = defaultValue,
        StringValue = localValue
    };
}
