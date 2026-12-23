using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.LocalAI.Master;
using FlowBlox.Test.Runtime;

namespace FlowBloxTest.FlowBlocks.AI.Master;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class OnnxMasterTests
{
    private string _directory = string.Empty;
    private string? _previousMaximum;
    private string? _previousProvider;
    private FlowBloxProject? _previousProject;
    private readonly List<FlowBloxUnitTestRuntime> _runtimes = [];

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(AppContext.BaseDirectory, "FlowBlox-OnnxMaster-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        var options = FlowBloxOptions.GetOptionInstance();
        options.InitDefaults(false);
        _previousMaximum = options.GetOption(OptionsConstants.AIOnnxMaxResidentModels).Value;
        options.GetOption(OptionsConstants.AIOnnxMaxResidentModels).Value = "2";
        var provider = options.GetOption(OptionsConstants.AIOnnxProvider);
        _previousProvider = provider.PersistentValue;
        provider.PersistentValue = nameof(AiExecutionProviders.CPU);
    }

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var runtime in _runtimes.AsEnumerable().Reverse())
            runtime.Dispose();
        var options = FlowBloxOptions.GetOptionInstance();
        options.GetOption(OptionsConstants.AIOnnxMaxResidentModels).Value = _previousMaximum;
        options.GetOption(OptionsConstants.AIOnnxProvider).PersistentValue = _previousProvider;
        FlowBloxProjectManager.Instance.ActiveProject = _previousProject;
        Directory.Delete(_directory, recursive: true);
    }

    [TestMethod]
    public void ContextSelection_RunsTheLinkedReducerInTheChildRuntimeAndReusesTheMasterModel()
    {
        var root = Runtime();
        var backend = new SyntheticOnnxBackend();
        var connection = OnnxInferenceClient.GetConnection(root, backend);
        var child = Runtime();
        OnnxInferenceClient.Attach(child, connection.Endpoint, connection.AccessToken);
        var reducer = new SyntheticPassageReducer();
        var request = Request("context-model", "question");
        request.ModelKind = OnnxModelKind.ContextSelection;
        request.Operation = OnnxOperation.SelectContext;
        request.Text = "Evidence repeated text";

        var result = OnnxInferenceClient.Invoke(child, request, reducer).Selection!;

        Assert.AreSame(child, reducer.ObservedRuntime);
        CollectionAssert.AreEqual(new double?[] { 0.75, null }, reducer.ObservedScores);
        CollectionAssert.AreEqual(new[] { "excerpt", "unscorable" }, backend.ScoredPassages);
        Assert.AreEqual("Evidence", result.Text);
        Assert.AreEqual(1, result.RepeatedPassageEvaluationCount);
        Assert.HasCount(1, backend.Models);
        Assert.AreEqual(1, backend.ExecuteCount);
    }

    [TestMethod]
    public void RootChildAndGrandchildReuseOneModelAndOnlyRootFinishDisposesIt()
    {
        var root = Runtime();
        var backend = new SyntheticOnnxBackend();
        var connection = OnnxInferenceClient.GetConnection(root, backend);
        var child = Runtime();
        OnnxInferenceClient.Attach(child, connection.Endpoint, connection.AccessToken);
        var grandchild = Runtime();
        var childConnection = OnnxInferenceClient.GetConnection(child);
        OnnxInferenceClient.Attach(grandchild, childConnection.Endpoint, childConnection.AccessToken);

        var first = OnnxInferenceClient.Invoke(child, Request("shared", "child"));
        var nested = OnnxInferenceClient.Invoke(grandchild, Request("shared", "grandchild"));
        OnnxInferenceClient.Finish(grandchild);
        OnnxInferenceClient.Finish(child);
        var last = OnnxInferenceClient.Invoke(root, Request("shared", "root"));

        Assert.AreEqual(first.ModelInstanceId, nested.ModelInstanceId);
        Assert.AreEqual(first.ModelInstanceId, last.ModelInstanceId);
        Assert.AreEqual(Environment.ProcessId, first.MasterProcessId);
        Assert.HasCount(1, backend.Models);
        Assert.AreEqual(0, backend.Models[0].DisposeCount);
        OnnxInferenceClient.Finish(root);
        Assert.AreEqual(1, backend.Models[0].DisposeCount);
    }

    [TestMethod]
    public async Task SeparateProcessInitializesModelThatRootReusesAndReleases()
    {
        var root = Runtime();
        var logs = new ConcurrentQueue<string>();
        root.LogMessageCreated += (_, message, _) => logs.Enqueue(message);
        var backend = new SyntheticOnnxBackend();
        var connection = OnnxInferenceClient.GetConnection(root, backend);
        var request = Request("shared", "child result");
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.Environment["FLOWBLOX_TEST_ENDPOINT"] = connection.Endpoint;
        startInfo.Environment["FLOWBLOX_TEST_REGISTRATION"] = connection.AccessToken;
        startInfo.Environment["FLOWBLOX_TEST_REQUEST"] = JsonSerializer.Serialize(request);
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add("""
            $ErrorActionPreference = 'Stop'
            $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', $env:FLOWBLOX_TEST_ENDPOINT, [IO.Pipes.PipeDirection]::InOut)
            try {
                $pipe.Connect(10000)
                $message = @{
                    Version = 1
                    AccessToken = $env:FLOWBLOX_TEST_REGISTRATION
                    ClientProcessId = $PID
                    Request = ($env:FLOWBLOX_TEST_REQUEST | ConvertFrom-Json)
                } | ConvertTo-Json -Compress -Depth 10
                $payload = [Text.Encoding]::UTF8.GetBytes($message)
                $writer = [IO.BinaryWriter]::new($pipe)
                $writer.Write([int]$payload.Length)
                $writer.Write($payload)
                $writer.Flush()
                $reader = [IO.BinaryReader]::new($pipe)
                do {
                    $length = $reader.ReadInt32()
                    $response = [Text.Encoding]::UTF8.GetString($reader.ReadBytes($length)) | ConvertFrom-Json
                } while ($response.Kind -eq 'Log')
                if ($response.Kind -ne 'Result') { throw $response.Message }
                $response.Result | ConvertTo-Json -Compress -Depth 10
            } finally { $pipe.Dispose() }
            """);

        using var child = Process.Start(startInfo)!;
        var output = child.StandardOutput.ReadToEndAsync();
        var error = child.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            await child.WaitForExitAsync(timeout.Token);
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill();
                await child.WaitForExitAsync();
            }
        }

        Assert.AreEqual(0, child.ExitCode, await error);
        var remoteResult = JsonSerializer.Deserialize<OnnxInferenceResult>(await output)!;
        Assert.AreEqual("child result", remoteResult.Text);
        Assert.AreEqual(Environment.ProcessId, remoteResult.MasterProcessId);
        Assert.HasCount(1, backend.Models);
        Assert.AreEqual(Environment.ProcessId, backend.Models[0].CreationProcessId);
        Assert.AreEqual(0, backend.Models[0].DisposeCount);
        Assert.IsTrue(logs.Any(message => message.Contains($"client={child.Id}") && message.Contains("Loaded model")));

        var localResult = OnnxInferenceClient.Invoke(root, Request("shared", "root result"));
        Assert.AreEqual(remoteResult.ModelInstanceId, localResult.ModelInstanceId);
        OnnxInferenceClient.Finish(root);
        Assert.AreEqual(1, backend.Models[0].DisposeCount);
        Assert.IsTrue(logs.Any(message => message.Contains($"Closed model instance={remoteResult.ModelInstanceId}")));
    }

    [TestMethod]
    public void MasterEvictsLeastRecentlyUsedAcrossModelKindsAtCapacity()
    {
        var root = Runtime();
        var backend = new SyntheticOnnxBackend();
        OnnxInferenceClient.GetConnection(root, backend);
        var generation = OnnxInferenceClient.Invoke(root, Request("generation", "first"));
        var selection = Request("selection", "context");
        selection.ModelKind = OnnxModelKind.ContextSelection;
        selection.Operation = OnnxOperation.SelectContext;
        OnnxInferenceClient.Invoke(root, selection);
        var reused = OnnxInferenceClient.Invoke(root, Request("generation", "reuse"));
        var classification = Request("classification", "category");
        classification.ModelKind = OnnxModelKind.TextClassification;
        classification.Operation = OnnxOperation.Classify;
        OnnxInferenceClient.Invoke(root, classification);

        Assert.AreEqual(generation.ModelInstanceId, reused.ModelInstanceId);
        Assert.AreEqual(0, backend.Models[0].DisposeCount);
        Assert.AreEqual(1, backend.Models[1].DisposeCount);
        Assert.AreEqual(0, backend.Models[2].DisposeCount);
    }

    [TestMethod]
    public void RootClientReceivesProgressAndCompleteTypedResults()
    {
        var runtime = Runtime();
        var messages = new ConcurrentQueue<string>();
        runtime.LogMessageCreated += (_, message, _) => messages.Enqueue(message);
        OnnxInferenceClient.GetConnection(runtime, new SyntheticOnnxBackend());
        var request = Request("model", "fresh result");
        request.Text = "retained context";
        request.Texts = ["first", "second"];
        var result = OnnxInferenceClient.Invoke(runtime, request);

        Assert.AreEqual("fresh result", result.Text);
        CollectionAssert.AreEqual(request.Texts, result.Texts);
        CollectionAssert.AreEqual(new[] { 1f, 2f, 3f }, result.Vectors[0]);
        Assert.AreEqual("retained context", result.Selection!.Text);
        Assert.AreEqual(7, result.Selection.CandidateCount);
        Assert.AreEqual(5, result.Selection.EvaluatedWindowCount);
        Assert.AreEqual(3, result.Selection.PassingCandidateCount);
        Assert.IsTrue(messages.Any(message => message.Contains("Synthetic prefill completed.")));
        Assert.IsTrue(messages.All(message => !message.Contains(OnnxInferenceClient.GetConnection(runtime).AccessToken)));
    }

    [TestMethod]
    public void RemoteFailurePreservesExceptionDetailsAndDoesNotPoisonNextRequest()
    {
        var runtime = Runtime();
        var backend = new SyntheticOnnxBackend();
        OnnxInferenceClient.GetConnection(runtime, backend);
        var failure = Assert.ThrowsExactly<OnnxRemoteException>(() => OnnxInferenceClient.Invoke(runtime, Request("model", "fail")));

        StringAssert.Contains(failure.ToString(), "Synthetic inner diagnostic.");
        Assert.AreEqual(typeof(InvalidOperationException).FullName, failure.OriginalType);
        Assert.AreEqual("recovered", OnnxInferenceClient.Invoke(runtime, Request("model", "recovered")).Text);
        Assert.HasCount(1, backend.Models);
    }

    [TestMethod]
    public void FailedLoadRemainsSetupFailureAndCanBeRetried()
    {
        var runtime = Runtime();
        var backend = new SyntheticOnnxBackend { FailLoading = true };
        OnnxInferenceClient.GetConnection(runtime, backend);
        var failure = Assert.ThrowsExactly<ExecutionEnvironmentPrerequisiteException>(() =>
            OnnxInferenceClient.Invoke(runtime, Request("model", "first")));
        StringAssert.Contains(failure.ToString(), "Synthetic package is incomplete.");
        backend.FailLoading = false;
        Assert.AreEqual("retry", OnnxInferenceClient.Invoke(runtime, Request("model", "retry")).Text);
        Assert.HasCount(1, backend.Models);
    }

    [TestMethod]
    public async Task CancelledRequestReleasesGateAndRetainedModelCanBeReused()
    {
        var runtime = Runtime();
        var backend = new SyntheticOnnxBackend();
        using var started = new ManualResetEventSlim();
        backend.BeforeExecute = context =>
        {
            started.Set();
            context.CancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(10));
            context.CancellationToken.ThrowIfCancellationRequested();
        };
        var connection = OnnxInferenceClient.GetConnection(runtime, backend);
        using var cancellation = new CancellationTokenSource();
        var pending = OnnxInferenceClient.InvokeAsync(connection, runtime, Request("model", "cancel"), cancellation.Token);
        Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(5)));
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => pending.WaitAsync(TimeSpan.FromSeconds(5)));
        backend.BeforeExecute = null;

        Assert.AreEqual("after cancel", OnnxInferenceClient.Invoke(runtime, Request("model", "after cancel")).Text);
        Assert.HasCount(1, backend.Models);
    }

    [TestMethod]
    public void UnregisteredClientCannotLoadModels()
    {
        var runtime = Runtime();
        var backend = new SyntheticOnnxBackend();
        var registered = OnnxInferenceClient.GetConnection(runtime, backend);
        var invalid = new OnnxMasterConnection { Endpoint = registered.Endpoint, AccessToken = "invalid registration" };

        Assert.ThrowsExactly<OnnxRemoteException>(() => OnnxInferenceClient.InvokeAsync(
            invalid, runtime, Request("model", "forbidden"), CancellationToken.None).GetAwaiter().GetResult());
        Assert.IsEmpty(backend.Models);
    }

    [TestMethod]
    public void IndependentRootsNeverShareOrDisposeEachOthersModels()
    {
        var first = Runtime();
        var second = Runtime();
        var firstBackend = new SyntheticOnnxBackend();
        var secondBackend = new SyntheticOnnxBackend();
        OnnxInferenceClient.GetConnection(first, firstBackend);
        OnnxInferenceClient.GetConnection(second, secondBackend);
        var firstResult = OnnxInferenceClient.Invoke(first, Request("same", "first"));
        var secondResult = OnnxInferenceClient.Invoke(second, Request("same", "second"));
        OnnxInferenceClient.Finish(first);

        Assert.AreNotEqual(firstResult.ModelInstanceId, secondResult.ModelInstanceId);
        Assert.AreEqual(1, firstBackend.Models[0].DisposeCount);
        Assert.AreEqual(0, secondBackend.Models[0].DisposeCount);
    }

    private FlowBloxUnitTestRuntime Runtime()
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var registry = project.FlowBloxRegistry;
        var start = registry.CreateFlowBlockUnregistered<StartFlowBlock>();
        registry.PostProcessFlowBlockCreated(start);
        registry.Register(start);
        var runtime = new FlowBloxUnitTestRuntime(project);
        _runtimes.Add(runtime);
        return runtime;
    }

    private OnnxInferenceRequest Request(string model, string prompt)
    {
        var folder = Path.Combine(_directory, model);
        Directory.CreateDirectory(folder);
        return new OnnxInferenceRequest
        {
            ModelFolder = folder,
            ModelKind = OnnxModelKind.GenAI,
            Operation = OnnxOperation.Generate,
            Prompt = prompt,
            Source = "Synthetic caller"
        };
    }
}
