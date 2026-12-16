using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.Json;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;

namespace FlowBloxTest.FlowBlocks.Execution
{
    [TestClass]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public class ExecutionOrderTests : FlowBloxTestsBase
    {
        private FlowBloxProject _project;

        [TestInitialize]
        public void TestInitialize()
        {
            _project = new FlowBloxProject();
            FlowBloxProjectManager.Instance.ActiveProject = _project;
        }

        [TestMethod]
        public void ExecutionOrder_Start_Then_Siblings_UsesExecutionIndex()
        {
            var start = CreateFlowBlock<StartFlowBlock>();
            var node1 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            var node2 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            var node3 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);

            node1.Name = "Node1";
            node2.Name = "Node2";
            node3.Name = "Node3";

            node1.ExecutionIndex = 0;
            node2.ExecutionIndex = 1;
            node3.ExecutionIndex = -1;

            var executionResult = CreateRuntimeExecuteAndCaptureInvocationOrder(_project);

            CollectionAssert.AreEqual(
                new List<string> { "Start", "Node1", "Node2", "Node3" },
                executionResult.InvocationOrder);
        }

        [TestMethod]
        public void ResultIterationProgress_CompletesAfterLastDatasetWasProcessed()
        {
            var start = CreateFlowBlock<StartFlowBlock>();
            var resultBlock = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            _ = CreateFlowBlock<ExecutionOrderTestFlowBlock>(resultBlock);
            var states = new List<(int Current, int Total, bool Completed)>();
            resultBlock.OutputDatasetProcessingChanged += _ => states.Add((
                resultBlock.OutputDataset_CurrentlyProcessingIndex,
                resultBlock.OutputDatasets_Count,
                resultBlock.OutputDatasetProcessingCompleted));

            CreateRuntimeAndExecute(_project);

            Assert.IsTrue(states.Any(x => x.Current == 1 && x.Total == 1 && !x.Completed));
            Assert.AreEqual((1, 1, true), states.Last());
        }

        [TestMethod]
        public void ResultIterationProgress_CompletesAfterPassingToDeferredIterationContext()
        {
            var start = CreateFlowBlock<StartFlowBlock>();
            var resultBlock = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            var deferredBlock = CreateFlowBlock<ExecutionOrderTestFlowBlock>(resultBlock);
            deferredBlock.AssociatedIterationContext = start;

            CreateRuntimeAndExecute(_project);

            Assert.AreEqual(0, resultBlock.OutputDataset_CurrentlyProcessingIndex);
            Assert.AreEqual(1, resultBlock.OutputDatasets_Count);
            Assert.IsTrue(resultBlock.OutputDatasetProcessingCompleted);
        }

        [TestMethod]
        [DataRow("[\"one\"]", "one", 1)]
        [DataRow("[\"one\",\"two\",\"three\"]", "one|two|three", 3)]
        public void DeferredSuccessorReceivesThePendingResultBatchOnce(string json, string expected, int datasetCount)
        {
            var start = CreateFlowBlock<StartFlowBlock>();
            var source = CreateFlowBlock<JPathSelectorFlowBlock>(start);
            source.Name = "Source";
            source.JsonContent = json;
            source.Path = "$";
            var deferred = CreateFlowBlock<InvocationCountingJoinCollectorFlowBlock>(source);
            deferred.Name = "Deferred";
            deferred.AssociatedIterationContext = start;
            deferred.Separator = "|";
            deferred.JoinedParameters.Add(source.ResultField);
            var pendingBeforeInputProcessing = false;
            string valueBeforeInputProcessing = null;
            deferred.OnBeforeInputProcessing += () =>
            {
                pendingBeforeInputProcessing = source.ResultField.Pending;
                valueBeforeInputProcessing = source.ResultField.StringValue;
            };

            var execution = CreateRuntimeExecuteAndCaptureInvocationOrder(_project);

            Assert.AreEqual(1, deferred.InputInvocationCount);
            Assert.IsTrue(pendingBeforeInputProcessing);
            Assert.IsTrue(string.IsNullOrEmpty(valueBeforeInputProcessing));
            Assert.HasCount(datasetCount, deferred.InputDatasets);
            Assert.HasCount(datasetCount, execution.InvocationOrder.Where(name => name == "Deferred").ToList());
            Assert.AreEqual(expected, deferred.ResultField.StringValue);
        }

        [TestMethod]
        public void ExecutionOrder_Start_Siblings_Then_InputReferenceNode_WithStartIterationContext()
        {
            var start = CreateFlowBlock<StartFlowBlock>();
            var node1 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            var node2 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            var node3 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            var nodeX1 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(node3);

            node1.Name = "Node1";
            node2.Name = "Node2";
            node3.Name = "Node3";
            nodeX1.Name = "NodeX1";

            node1.ExecutionIndex = 0;
            node2.ExecutionIndex = 1;
            node3.ExecutionIndex = -1;
            nodeX1.AssociatedIterationContext = start;

            var executionResult = CreateRuntimeExecuteAndCaptureInvocationOrder(_project);

            Assert.AreSame(start, nodeX1.IterationContext, "NodeX1 must resolve IterationContext to Start.");

            CollectionAssert.AreEqual(
                new List<string> { "Start", "Node1", "Node2", "Node3", "NodeX1" },
                executionResult.InvocationOrder);
        }

        [TestMethod]
        public void ExecutionOrder_Start_Siblings_Then_ChainedNodes()
        {
            var start = CreateFlowBlock<StartFlowBlock>();
            var node1 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            var node2 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            var node3 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(start);
            var nodeX1 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(node3);
            var nodeY1 = CreateFlowBlock<ExecutionOrderTestFlowBlock>(nodeX1);

            node1.Name = "Node1";
            node2.Name = "Node2";
            node3.Name = "Node3";
            nodeX1.Name = "NodeX1";
            nodeY1.Name = "NodeY1";

            node1.ExecutionIndex = 0;
            node2.ExecutionIndex = 1;
            node3.ExecutionIndex = -1;
            nodeX1.AssociatedIterationContext = start;
            nodeY1.AssociatedIterationContext = start;

            var executionResult = CreateRuntimeExecuteAndCaptureInvocationOrder(_project);

            CollectionAssert.AreEqual(
                new List<string> { "Start", "Node1", "Node2", "Node3", "NodeX1", "NodeY1" },
                executionResult.InvocationOrder);
        }
    }
}
