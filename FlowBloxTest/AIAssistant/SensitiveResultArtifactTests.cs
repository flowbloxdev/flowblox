using FlowBlox.AIAssistant.Tools;
using FlowBlox.AIAssistant.Tools.Handler;
using FlowBlox.AIAssistant.Tools.State;
using FlowBlox.AIAssistant.Tools.Util;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Interceptors;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime.Debugging;
using FlowBlox.Core.Models.Testing;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Test.Runtime;
using FlowBloxTest.FlowBlocks;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class SensitiveResultArtifactTests : FlowBloxTestsBase
{
    private const string Secret = "synthetic-result-secret";
    private const string PublicValue = "public-result";
    private const string Session = "sensitive-result-artifact-test";

    [TestMethod]
    public async Task DebugCapture_RedactsPasswordResultsBeforeSerializationAndInspectionWithoutChangingRuntimeData()
    {
        var previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        var previousSnapshot = AiAssistantDebugRunState.Get();
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        try
        {
            CreateFlowBlock<StartFlowBlock>();
            var secretBlock = CreateFlowBlock<FormatFlowBlock>();
            secretBlock.ResultField.IsPassword = true;
            var publicBlock = CreateFlowBlock<FormatFlowBlock>();
            var secretMapping = new FlowBlockOutDatasetFieldValueMapping { Field = secretBlock.ResultField, Value = Secret };
            var publicMapping = new FlowBlockOutDatasetFieldValueMapping { Field = publicBlock.ResultField, Value = PublicValue };
            var runtime = new FlowBloxUnitTestRuntime(FlowBloxProjectManager.Instance.ActiveProject)
            {
                ExternalDebuggingInformation = new RuntimeExternalDebuggingInformation()
            };
            var debugger = runtime.Interceptors.OfType<RuntimeDebuggingInterceptor>().Single();
            debugger.NotifyBeforeRuntimeStarted();
            debugger.NotifyFieldChange(secretBlock.ResultField, null, Secret);
            debugger.NotifyResultDatasetsGenerated(new RuntimeResultDatasetSummary(secretBlock,
                [new FlowBlockOutDataset { FieldValueMappings = [secretMapping] }]));
            debugger.NotifyResultDatasetsGenerated(new RuntimeResultDatasetSummary(publicBlock,
                [new FlowBlockOutDataset { FieldValueMappings = [publicMapping] }]));
            debugger.NotifyRuntimeFinished();

            var json = runtime.SerializeDebuggingResultToJson();
            Assert.IsFalse(json.Contains(Secret, StringComparison.Ordinal), "Debug JSON must never store a password result.");
            StringAssert.Contains(json, PublicValue);
            Assert.AreEqual(Secret, secretMapping.Value);
            Assert.AreEqual(PublicValue, publicMapping.Value);
            Assert.AreEqual(GlobalConstants.HiddenSensitiveValue,
                runtime.GetDebuggingResult().GeneratedResults[0].Datasets[0].FieldValueMappings[0].Value);

            AiAssistantDebugRunState.Set(new AiAssistantDebugRunSnapshot { DebuggingResult = JObject.Parse(json) });
            // Later changes to the project must not expose values already captured as protected.
            secretBlock.ResultField.IsPassword = false;
            var artifact = await new GetLastDebugArtefactHandler().HandleAsync(
                new JObject { ["generatedResultId"] = 1 }, CancellationToken.None);
            Assert.IsTrue(artifact.Ok, artifact.Error);
            Assert.AreEqual(GlobalConstants.HiddenSensitiveValue,
                artifact.Result["generatedResult"]!["Datasets"]![0]!["FieldValueMappings"]![0]!.Value<string>("Value"));
            var inspected = await new InspectFieldValueHandler().HandleAsync(new JObject
            {
                ["generatedResultId"] = 1,
                ["datasetIndex"] = 0,
                ["fullyQualifiedFieldName"] = secretBlock.ResultField.FullyQualifiedName
            }, CancellationToken.None);
            Assert.IsTrue(inspected.Ok, inspected.Error);
            Assert.AreEqual(GlobalConstants.HiddenSensitiveValue, inspected.Result.Value<string>("value"));
            Assert.IsFalse(artifact.Result.ToString().Contains(Secret, StringComparison.Ordinal));
            Assert.IsFalse(inspected.Result.ToString().Contains(Secret, StringComparison.Ordinal));
        }
        finally
        {
            if (previousSnapshot != null)
                AiAssistantDebugRunState.Set(previousSnapshot);
            FlowBloxProjectManager.Instance.ActiveProject = previousProject;
        }
    }

    [TestMethod]
    public async Task TestCapture_RedactsPasswordDatasetsAndAssignmentsBeforeRetentionWithoutChangingTestResults()
    {
        var previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        ToolHandlerUtilities.SetCurrentSessionGuid(Session);
        try
        {
            CreateFlowBlock<StartFlowBlock>();
            var secretBlock = CreateFlowBlock<FormatFlowBlock>();
            secretBlock.FormatExpression = Secret;
            secretBlock.ResultField.IsPassword = true;
            var upstreamSecretBlock = CreateFlowBlock<FormatFlowBlock>();
            upstreamSecretBlock.ResultField.IsPassword = true;
            var publicBlock = CreateFlowBlock<FormatFlowBlock>();
            var runtime = new FlowBloxUnitTestRuntime(FlowBloxProjectManager.Instance.ActiveProject);
            Assert.IsTrue(secretBlock.Execute(runtime, null!));
            var result = new FlowBloxTestResult(true, new Dictionary<string, string>
            {
                [secretBlock.ResultField.FullyQualifiedName] = Secret,
                [upstreamSecretBlock.ResultField.FullyQualifiedName] = Secret + "-upstream",
                [publicBlock.ResultField.FullyQualifiedName] = PublicValue
            });

            var captured = TestExecutionArtifactUtilities.Capture(1, "Protected results", secretBlock, result, "Test");
            Assert.IsFalse(captured.ToString().Contains(Secret, StringComparison.Ordinal), "Retained test artifacts must not store password values.");
            Assert.AreEqual(GlobalConstants.HiddenSensitiveValue,
                captured["testResults"]!["rows"]![0]!["values"]![0]!.Value<string>("value"));
            Assert.AreEqual(GlobalConstants.HiddenSensitiveValue,
                captured["fieldValueAssignments"]!.Value<string>(secretBlock.ResultField.FullyQualifiedName));
            Assert.AreEqual(GlobalConstants.HiddenSensitiveValue,
                captured["fieldValueAssignments"]!.Value<string>(upstreamSecretBlock.ResultField.FullyQualifiedName));
            Assert.AreEqual(PublicValue, captured["fieldValueAssignments"]!.Value<string>(publicBlock.ResultField.FullyQualifiedName));
            Assert.AreEqual(Secret, result.FieldValueAssignments[secretBlock.ResultField.FullyQualifiedName]);
            Assert.AreEqual(Secret + "-upstream", result.FieldValueAssignments[upstreamSecretBlock.ResultField.FullyQualifiedName]);
            Assert.AreEqual(Secret, secretBlock.GridElementResult.Results[0].FieldValueMappings[0].Value);

            var snapshot = new AiAssistantTestExecutionSnapshot { Project = FlowBloxProjectManager.Instance.ActiveProject };
            snapshot.Executions.Add(captured);
            AiAssistantTestExecutionState.Set(Session, snapshot);
            secretBlock.ResultField.IsPassword = false;
            var artifact = await new GetLatestTestExecutionArtifactHandler().HandleAsync(
                new JObject { ["executionId"] = 1 }, CancellationToken.None);
            Assert.IsTrue(artifact.Ok, artifact.Error);
            Assert.IsFalse(artifact.Result.ToString().Contains(Secret, StringComparison.Ordinal));
            foreach (var args in new[]
            {
                new JObject { ["fullyQualifiedFieldName"] = secretBlock.ResultField.FullyQualifiedName },
                new JObject { ["fullyQualifiedFieldName"] = secretBlock.ResultField.FullyQualifiedName, ["datasetIndex"] = 0 }
            })
            {
                args["executionId"] = 1;
                var inspected = await new InspectExecutedTestFieldValueHandler().HandleAsync(args, CancellationToken.None);
                Assert.IsTrue(inspected.Ok, inspected.Error);
                Assert.AreEqual(GlobalConstants.HiddenSensitiveValue, inspected.Result.Value<string>("value"));
                Assert.IsFalse(inspected.Result.ToString().Contains(Secret, StringComparison.Ordinal));
            }
        }
        finally
        {
            ToolHandlerUtilities.ClearSessionCache(Session);
            ToolHandlerUtilities.SetCurrentSessionGuid(null);
            FlowBloxProjectManager.Instance.ActiveProject = previousProject;
        }
    }
}
