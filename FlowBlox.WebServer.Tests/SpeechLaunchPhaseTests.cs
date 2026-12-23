using System.Diagnostics;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.ControlFlow;
using FlowBlox.Core.Models.FlowBlocks.Logic;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Runner;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Runner.Serialization;
using FlowBlox.WebServer.Services;
using log4net;
using log4net.Appender;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;

namespace FlowBlox.WebServer.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SpeechLaunchPhaseTests
{
    [TestMethod]
    public async Task MissingRequiredInputDoesNotConfirmStart()
    {
        await CheckRunnerAsync("required");
    }

    [TestMethod]
    public async Task ValidationFailureDuringLaunchDoesNotConfirmStart()
    {
        await CheckRunnerAsync("validation");
    }

    [TestMethod]
    public async Task RunningFlowIsConfirmedAfterLaunchPhaseWithoutWaitingForCompletion()
    {
        await CheckRunnerAsync("long");
    }

    [TestMethod]
    public async Task QuicklyCompletedFlowIsConfirmed()
    {
        await CheckRunnerAsync("quick");
    }

    private static async Task CheckRunnerAsync(string scenario)
    {
        var directory = Path.Combine(Path.GetTempPath(), "flowblox-launch-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var originalProject = FlowBloxProjectManager.Instance.ActiveProject;
        Task<RunnerResponse>? running = null;
        try
        {
            var project = new FlowBloxProject { ProjectName = "Synthetic launch phase" };
            FlowBloxProjectManager.Instance.ActiveProject = project;
            var start = CreateBlock<StartFlowBlock>(project);
            if (scenario == "required" || scenario == "validation")
            {
                var input = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Input, FieldTypes.Text, "RequiredValue");
                input.IsRequiredAtRuntimeStartup = scenario == "required";
                if (scenario == "validation")
                {
                    var validation = CreateBlock<ValidationFlowBlock>(project, start);
                    validation.ValidationMessage = "Synthetic launch validation failure.";
                    validation.Conditions.Add(new FieldLogicalComparisonCondition
                    {
                        FieldElement = input,
                        Operator = ComparisonOperator.HasValue
                    });
                }
            }
            if (scenario == "long")
                CreateBlock<DelayFlowBlock>(project, start).DelayMilliseconds = 4000;

            var projectFile = Path.Combine(directory, "synthetic.fbprj");
            project.Save(projectFile);
            using var process = Process.GetCurrentProcess();
            var entry = new ProjectExecutionEntry
            {
                Id = Guid.NewGuid(),
                StartedUtc = DateTime.UtcNow,
                ProcessId = process.Id,
                ProcessStartedUtc = process.StartTime.ToUniversalTime(),
                ResponseFile = Path.Combine(directory, "response.json")
            };
            var history = Path.Combine(directory, "history.json");
            File.WriteAllText(history, JsonConvert.SerializeObject(new[] { entry }));
            var executions = new ProjectExecutions(history);
            running = Task.Run(() =>
            {
                var response = FlowBloxProjectRunner.Run(new RunnerRequest
                {
                    ProjectFile = projectFile,
                    EnableAppNotifications = false,
                    OptionOverrides = new()
                    {
                        [OptionsConstants.PathsInputDir] = directory,
                        [OptionsConstants.PathsOutputDir] = directory,
                        [OptionsConstants.PathsRuntimeLogDir] = directory
                    }
                });
                if (scenario == "quick" && response.Success)
                {
                    response.Outputs = new()
                    {
                        ["synthetic"] = [new ProjectOutputDatasetDto { Values = new() { ["Secret"] = "output-only-for-webapp" } }]
                    };
                }
                RunnerJson.WriteFile(entry.ResponseFile, response);
                return response;
            });

            var timer = Stopwatch.StartNew();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var result = await SpeechLaunchPhase.ObserveAsync(entry, executions, timeout.Token);
            if (scenario == "long")
            {
                Assert.AreEqual("started", result.Kind);
                Assert.IsTrue(timer.Elapsed >= TimeSpan.FromSeconds(2));
                Assert.IsFalse(running.IsCompleted, "Launch confirmation must precede long flow completion.");
            }
            else if (scenario == "quick")
            {
                Assert.AreEqual("started", result.Kind);
            }
            else
            {
                Assert.AreEqual("error", result.Kind);
            }

            if (result.Kind == "started")
                Assert.AreEqual("Started", result.MessageCode);
            Assert.IsFalse(JsonConvert.SerializeObject(result).Contains("output-only-for-webapp", StringComparison.Ordinal));

            var finished = await running;
            Assert.AreEqual(scenario == "quick" || scenario == "long", finished.Success, finished.ErrorMessage);
            if (scenario == "validation")
                Assert.IsTrue(finished.ErrorMessage.Contains("Synthetic launch validation failure.", StringComparison.Ordinal));
        }
        finally
        {
            if (running != null)
                await running;
            FlowBloxProjectManager.Instance.ActiveProject = originalProject;

            // The in-process runner leaves its file appender open for the life of the host.
            foreach (var appender in LogManager.GetAllRepositories()
                .SelectMany(repository => repository.GetAppenders()).OfType<FileAppender>())
            {
                if (string.Equals(Path.GetDirectoryName(appender.File), directory, StringComparison.OrdinalIgnoreCase))
                    appender.Close();
            }

            Directory.Delete(directory, recursive: true);
        }
    }

    private static T CreateBlock<T>(FlowBloxProject project, BaseFlowBlock? parent = null)
        where T : BaseFlowBlock
    {
        var registry = project.FlowBloxRegistry;
        var block = registry.CreateFlowBlockUnregistered<T>();
        registry.PostProcessFlowBlockCreated(block);
        registry.Register(block);
        if (parent != null)
            block.ReferencedFlowBlocks.Add(parent);
        return block;
    }
}
