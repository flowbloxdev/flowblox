using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.CollectionOperations;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider.Project;

namespace FlowBloxTest.FlowBlocks.CollectionOperations
{
    [TestClass]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public class CollectorFlowBlockTests : FlowBloxTestsBase
    {
        private sealed class DatasetSourceFlowBlock : BaseResultFlowBlock
        {
            public List<FieldElement> ResultFields { get; } = [];
            public List<string[]> Rows { get; } = [];

            public override List<FieldElement> Fields => ResultFields;
            public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.One;
            public override FlowBlockCategory GetCategory() => FlowBlockCategory.ControlFlow;

            public override bool Execute(BaseRuntime runtime, object data)
            {
                return Invoke(runtime, data, () =>
                {
                    var results = Rows.Select(row => ResultFields
                        .Select((field, index) => new { field, value = row[index] })
                        .ToDictionary(x => x.field, x => x.value));

                    GenerateResult(runtime, results);
                });
            }
        }

        [TestInitialize]
        public void Initialize()
        {
            FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        }

        [TestMethod]
        public void JoinCollector_CollectsValuesAndGeneratesSingleJoinedResult()
        {
            var project = FlowBloxProjectManager.Instance.ActiveProject;
            var start = CreateFlowBlock<StartFlowBlock>();
            var source = CreateSource(start, ["alpha"], ["beta"], ["gamma"]);
            var collector = CreateFlowBlock<JoinCollectorFlowBlock>(source);
            collector.Separator = "|";
            collector.JoinedParameters.Add(source.ResultFields.Single());

            CreateRuntimeAndExecute(project);

            Assert.AreSame(start, collector.IterationContext);
            Assert.AreEqual("alpha|beta|gamma", collector.ResultField.StringValue);
            Assert.AreEqual(1, collector.GridElementResult.Results.Count);
        }

        [TestMethod]
        public void CollectionQuery_First_ReturnsFirstCompleteMappedDataset()
        {
            var project = FlowBloxProjectManager.Instance.ActiveProject;
            var start = CreateFlowBlock<StartFlowBlock>();
            var source = CreateSource(
                start,
                ["job-1", "Pending"],
                ["job-2", "Success"]);
            var collector = CreateFlowBlock<CollectionQueryFlowBlock>(source);
            collector.Operation = CollectionQueryOperation.First;

            var outputId = AddMapping(collector, source.ResultFields[0]);
            var outputStatus = AddMapping(collector, source.ResultFields[1]);

            CreateRuntimeAndExecute(project);

            Assert.AreSame(start, collector.IterationContext);
            Assert.AreEqual("job-1", outputId.StringValue);
            Assert.AreEqual("Pending", outputStatus.StringValue);
            Assert.AreEqual(1, collector.GridElementResult.Results.Count);
        }

        [TestMethod]
        public void CollectionQuery_Any_ReturnsTrueWhenOneDatasetMatches()
        {
            var project = FlowBloxProjectManager.Instance.ActiveProject;
            var start = CreateFlowBlock<StartFlowBlock>();
            var source = CreateSource(
                start,
                ["job-1", "Pending"],
                ["job-2", "Success"],
                ["job-3", "Failure"]);
            var collector = CreateFlowBlock<CollectionQueryFlowBlock>(source);
            collector.Operation = CollectionQueryOperation.Any;
            collector.PredicateResultField = Registry.CreateField(collector, fieldType: FieldTypes.Boolean);
            collector.Predicates.Add(new FieldLogicalComparisonCondition
            {
                FieldElement = source.ResultFields[1],
                Operator = ComparisonOperator.Equals,
                Value = "Success"
            });

            CreateRuntimeAndExecute(project);

            Assert.AreSame(start, collector.IterationContext);
            Assert.AreEqual(bool.TrueString.ToLowerInvariant(), collector.PredicateResultField.StringValue);
            Assert.AreEqual(1, collector.GridElementResult.Results.Count);
        }

        [TestMethod]
        public void JoinCollector_CollectsFormattedResultsProducedAtTheSharedOuterIterationEnd()
        {
            var project = FlowBloxProjectManager.Instance.ActiveProject;
            var start = CreateFlowBlock<StartFlowBlock>();
            var configuration = CreateSource(start, ["config"]);
            var settings = CreateSource(configuration, ["ready"]);
            var messages = CreateSource(settings, ["alpha"], ["beta"], ["gamma"], ["delta"], ["epsilon"]);
            messages.AssociatedIterationContext = configuration;
            var format = CreateFlowBlock<FormatFlowBlock>(messages);
            format.FormatExpression = "Mail: {0}";
            format.FormatParameterDefinitions.Add(new FlowBlox.Core.Models.FlowBlocks.Format.FormatParameterDefinition
            {
                Field = messages.ResultFields.Single()
            });
            var collector = CreateFlowBlock<JoinCollectorFlowBlock>(format);
            collector.AssociatedIterationContext = configuration;
            collector.Separator = "|";
            collector.JoinedParameters.Add(format.ResultField);

            CreateRuntimeAndExecute(project);

            Assert.AreEqual("Mail: alpha|Mail: beta|Mail: gamma|Mail: delta|Mail: epsilon", collector.ResultField.StringValue);
            Assert.HasCount(5, collector.InputDatasets);
            Assert.HasCount(1, collector.GridElementResult.Results);
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(8)]
        public void ChainedJoinsAtTheSameIterationEndWaitForAllBranchesAndKeepGroupsSeparate(int intermediateCount)
        {
            var project = FlowBloxProjectManager.Instance.ActiveProject;
            var start = CreateFlowBlock<StartFlowBlock>();
            var configuration = CreateSource(start, ["one"], ["two"]);
            var firstSource = CreateSource(configuration, ["alpha"], ["beta"]);
            var first = CreateFlowBlock<JoinCollectorFlowBlock>(firstSource);
            first.AssociatedIterationContext = configuration;
            first.Separator = " ";
            first.JoinedParameters.Add(firstSource.ResultFields.Single());
            var secondSource = CreateSource(configuration, ["gamma"]);
            var second = CreateFlowBlock<JoinCollectorFlowBlock>(secondSource);
            second.AssociatedIterationContext = configuration;
            second.Separator = " ";
            second.JoinedParameters.Add(secondSource.ResultFields.Single());
            var firstJoin = CreateFlowBlock<JoinFlowBlock>(first);
            firstJoin.ReferencedFlowBlocks.Add(second);
            firstJoin.Separator = " / ";
            firstJoin.JoinedParameters.Add(first.ResultField);
            firstJoin.JoinedParameters.Add(second.ResultField);
            BaseSingleResultFlowBlock continuation = firstJoin;
            for (var index = 0; index < intermediateCount; index++)
            {
                var intermediate = CreateFlowBlock<FormatFlowBlock>(continuation);
                intermediate.FormatExpression = continuation.ResultField.FullyQualifiedName;
                Assert.IsNull(intermediate.IterationContext);
                continuation = intermediate;
            }
            var thirdSource = CreateSource(configuration, ["delta"], ["epsilon"]);
            var third = CreateFlowBlock<JoinCollectorFlowBlock>(thirdSource);
            third.AssociatedIterationContext = configuration;
            third.Separator = " ";
            third.JoinedParameters.Add(thirdSource.ResultFields.Single());
            var finalJoin = CreateFlowBlock<JoinFlowBlock>(continuation);
            finalJoin.ReferencedFlowBlocks.Add(third);
            finalJoin.Separator = " / ";
            finalJoin.JoinedParameters.Add(continuation.ResultField);
            finalJoin.JoinedParameters.Add(third.ResultField);
            var format = CreateFlowBlock<FormatFlowBlock>(finalJoin);
            format.FormatExpression = configuration.ResultFields.Single().FullyQualifiedName
                + ": " + finalJoin.ResultField.FullyQualifiedName;
            var collected = CreateFlowBlock<JoinCollectorFlowBlock>(format);
            collected.AssociatedIterationContext = start;
            collected.Separator = ";";
            collected.JoinedParameters.Add(format.ResultField);

            var execution = CreateRuntimeExecuteAndCaptureInvocationOrder(project);

            Assert.AreSame(configuration, firstJoin.IterationContext);
            Assert.AreSame(configuration, finalJoin.IterationContext);
            Assert.AreEqual(
                "one: alpha beta / gamma / delta epsilon;two: alpha beta / gamma / delta epsilon",
                collected.ResultField.StringValue);
            Assert.HasCount(2, execution.InvocationOrder.Where(name => name == finalJoin.Name).ToList());
            Assert.HasCount(2, execution.InvocationOrder.Where(name => name == format.Name).ToList());
        }

        [TestMethod]
        public void JoinCollector_SharedIterationEndKeepsConsecutiveOuterGroupsSeparate()
        {
            var project = FlowBloxProjectManager.Instance.ActiveProject;
            var start = CreateFlowBlock<StartFlowBlock>();
            var configuration = CreateSource(start, ["one"], ["two"]);
            var settings = CreateSource(configuration, ["ready"]);
            var messages = CreateSource(settings, ["alpha"], ["beta"]);
            messages.AssociatedIterationContext = configuration;
            var format = CreateFlowBlock<FormatFlowBlock>(messages);
            format.FormatExpression = "{0}: {1}";
            format.FormatParameterDefinitions.Add(new FlowBlox.Core.Models.FlowBlocks.Format.FormatParameterDefinition
            {
                Field = configuration.ResultFields.Single()
            });
            format.FormatParameterDefinitions.Add(new FlowBlox.Core.Models.FlowBlocks.Format.FormatParameterDefinition
            {
                Field = messages.ResultFields.Single()
            });
            var collector = CreateFlowBlock<JoinCollectorFlowBlock>(format);
            collector.AssociatedIterationContext = configuration;
            collector.Separator = "|";
            collector.JoinedParameters.Add(format.ResultField);
            var outerCollector = CreateFlowBlock<JoinCollectorFlowBlock>(collector);
            outerCollector.AssociatedIterationContext = start;
            outerCollector.Separator = ";";
            outerCollector.JoinedParameters.Add(collector.ResultField);

            CreateRuntimeAndExecute(project);

            Assert.AreEqual("one: alpha|one: beta;two: alpha|two: beta", outerCollector.ResultField.StringValue);
            Assert.HasCount(2, outerCollector.InputDatasets);
            Assert.HasCount(1, outerCollector.GridElementResult.Results);
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(2)]
        public void JoinCollector_MergesMailAndAttachmentInputsOnceAndReportsIncomingProgress(int attachmentCount)
        {
            var project = FlowBloxProjectManager.Instance.ActiveProject;
            var start = CreateFlowBlock<StartFlowBlock>();
            var settings = CreateSource(start, ["ready"]);
            var mails = Enumerable.Range(1, 67).Select(index => $"--- SOURCE ---\nEmail {index}").ToArray();
            var attachments = Enumerable.Range(1, attachmentCount)
                .Select(index => $"--- SOURCE ---\nAttachment {index}").ToArray();
            var mailSource = CreateSource(settings, mails.Select(mail => new[] { mail }).ToArray());
            var attachmentSource = CreateFlowBlock<DatasetSourceFlowBlock>(settings);
            attachmentSource.ResultFields.Add(Registry.CreateField(attachmentSource));
            attachmentSource.Rows.AddRange(attachments.Select(attachment => new[] { attachment }));
            if (attachmentCount == 0)
            {
                attachmentSource.ActivationConditions.Add(new FieldLogicalComparisonCondition
                {
                    FieldElement = settings.ResultFields.Single(),
                    Operator = ComparisonOperator.Equals,
                    Value = "attachments enabled"
                });
            }
            var collector = CreateFlowBlock<JoinCollectorFlowBlock>(mailSource);
            collector.ReferencedFlowBlocks.Add(attachmentSource);
            collector.AssociatedIterationContext = settings;
            collector.AutomaticInputBehaviorAssignment = false;
            foreach (var assignment in collector.InputBehaviorAssignments)
                assignment.Behavior = InputBehavior.Sequential;
            collector.Separator = "\n";
            collector.JoinedParameters.Add(mailSource.ResultFields.Single());
            collector.JoinedParameters.Add(attachmentSource.ResultFields.Single());

            var progress = new List<(int Current, int Total, bool Completed)>();
            collector.InputDatasetProcessingChanged += _ => progress.Add(
                (collector.InputDataset_CurrentlyProcessingIndex, collector.InputDatasets_Count, collector.InputDatasetProcessingCompleted));

            CreateRuntimeAndExecute(project);

            Assert.AreEqual(string.Join("\n", mails.Concat(attachments)), collector.ResultField.StringValue);
            Assert.HasCount(1, collector.GridElementResult.Results);
            // The runtime supplies one empty dataset for a branch with no result.
            var total = mails.Length + Math.Max(1, attachments.Length);
            CollectionAssert.AreEqual(
                Enumerable.Range(1, total).Select(index => (index, total, false)).Append((total, total, true)).ToArray(),
                progress.ToArray());
        }

        private DatasetSourceFlowBlock CreateSource(
            BaseFlowBlock predecessor,
            params string[][] rows)
        {
            var source = CreateFlowBlock<DatasetSourceFlowBlock>(predecessor);
            var fieldCount = rows.First().Length;

            for (var index = 0; index < fieldCount; index++)
                source.ResultFields.Add(Registry.CreateField(source));

            source.Rows.AddRange(rows);
            return source;
        }

        private FieldElement AddMapping(
            CollectionQueryFlowBlock collector,
            FieldElement inputField)
        {
            var outputField = Registry.CreateField(collector, fieldType: inputField.FieldType.FieldType);
            collector.OutputMappings.Add(new CollectionQueryFieldMapping
            {
                InputField = inputField,
                OutputField = outputField
            });
            return outputField;
        }

    }
}
