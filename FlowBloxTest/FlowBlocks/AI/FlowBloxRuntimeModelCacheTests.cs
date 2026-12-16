using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Test.Runtime;
using ICSharpCode.SharpZipLib.Zip.Compression;
using FlowBlox.Core.Util;

namespace FlowBloxTest.FlowBlocks.AI
{
    [TestClass]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    [DoNotParallelize]
    public class FlowBloxRuntimeModelCacheTests
    {
        private int _createdResources = 0;
        private string? _previousMultipleModels;

        [TestInitialize]
        public void InitializeOptions()
        {
            var options = FlowBloxOptions.GetOptionInstance();
            options.InitDefaults(false);
            var option = options.GetOption("AI.Onnx.AllowMultipleLoadedModels");
            _previousMultipleModels = option.Value;
            option.Value = "false";
        }

        [TestCleanup]
        public void RestoreOptions()
        {
            FlowBloxOptions.GetOptionInstance().GetOption("AI.Onnx.AllowMultipleLoadedModels").Value = _previousMultipleModels;
        }

        TestModelResource CreateResource()
        {
            _createdResources++;
            return new TestModelResource();
        }

        [TestMethod]
        public void CacheReusesModelPerRuntimeAndFirstCloseDisposesIt()
        {
            var runtime = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();

            var first = cache.Open(runtime, @"C:\models\qa", CreateResource, out var firstAlreadyOpen);
            var second = cache.Open(runtime, @"C:\models\qa\", CreateResource, out var secondAlreadyOpen);

            Assert.AreEqual(1, _createdResources);
            Assert.IsFalse(firstAlreadyOpen);
            Assert.IsTrue(secondAlreadyOpen);
            Assert.AreSame(first, second);

            Assert.IsTrue(cache.Close(runtime, @"C:\models\qa"));
            Assert.IsTrue(first.IsDisposed);
            Assert.IsFalse(cache.Close(runtime, @"C:\models\qa"));
        }

        [TestMethod]
        public void CacheDoesNotShareModelsBetweenRuntimes()
        {
            var firstRuntime = CreateRuntime();
            var secondRuntime = CreateRuntime();

            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var first = cache.Open(firstRuntime, @"C:\models\qa", () => new TestModelResource(), out var firstAlreadyOpen);
            var second = cache.Open(secondRuntime, @"C:\models\qa", () => new TestModelResource(), out var secondAlreadyOpen);

            Assert.IsFalse(firstAlreadyOpen);
            Assert.IsFalse(secondAlreadyOpen);
            Assert.AreNotSame(first, second);

            cache.Close(firstRuntime, @"C:\models\qa");
            cache.Close(secondRuntime, @"C:\models\qa");
        }

        [TestMethod]
        public void SwitchingAcrossCachesDisposesPreviousModelAndReloadsItOnNextUse()
        {
            var runtime = CreateRuntime();
            var firstCache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var secondCache = new FlowBloxRuntimeModelCache<IDisposable>();
            var first = firstCache.Open(runtime, @"C:\models\first", CreateResource, out _);
            var second = (TestModelResource)secondCache.Open(runtime, @"C:\models\second", CreateResource, out _);

            Assert.IsTrue(first.IsDisposed);
            var reloaded = firstCache.Open(runtime, @"C:\models\first", CreateResource, out var reused);
            Assert.IsFalse(reused);
            Assert.AreNotSame(first, reloaded);
            Assert.IsTrue(second.IsDisposed);
            firstCache.Close(runtime, @"C:\models\first");
        }

        [TestMethod]
        public void MultipleModelOptionRetainsIndependentModelsUntilRuntimeCleanup()
        {
            FlowBloxOptions.GetOptionInstance().GetOption("AI.Onnx.AllowMultipleLoadedModels").Value = "true";
            var runtime = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var first = cache.Open(runtime, @"C:\models\first", CreateResource, out _);
            var second = cache.Open(runtime, @"C:\models\second", CreateResource, out _);
            Assert.IsFalse(first.IsDisposed);
            Assert.IsFalse(second.IsDisposed);
            Assert.AreSame(first, cache.Open(runtime, @"C:\models\first", CreateResource, out var reused));
            Assert.IsTrue(reused);
            cache.Close(runtime, @"C:\models\first");
            cache.Close(runtime, @"C:\models\second");
        }

        [TestMethod]
        public async Task ModelSwitchWaitsForActiveInferenceBeforeDisposal()
        {
            var runtime = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var first = cache.Open(runtime, @"C:\models\first", CreateResource, out _);
            using var active = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            using var switching = new ManualResetEventSlim();
            var inference = Task.Run(() =>
            {
                using var access = cache.Enter(runtime);
                active.Set();
                Assert.IsTrue(release.Wait(TimeSpan.FromSeconds(5)));
                Assert.IsFalse(first.IsDisposed);
            });
            Assert.IsTrue(active.Wait(TimeSpan.FromSeconds(5)));
            var next = Task.Run(() =>
            {
                switching.Set();
                return cache.Open(runtime, @"C:\models\second", CreateResource, out _);
            });
            Assert.IsTrue(switching.Wait(TimeSpan.FromSeconds(5)));
            try
            {
                await Task.Delay(50);
                Assert.IsFalse(first.IsDisposed);
                Assert.IsFalse(next.IsCompleted);
            }
            finally
            {
                release.Set();
            }
            await inference;
            await next;
            Assert.IsTrue(first.IsDisposed);
            cache.Close(runtime, @"C:\models\second");
        }

        [TestMethod]
        public async Task DescendantLoadReleasesOnlyItsAncestorRuntimesBeforeAcknowledgement()
        {
            var root = CreateRuntime();
            var middle = CreateRuntime();
            var unrelated = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var rootModel = cache.Open(root, @"C:\models\root", CreateResource, out _);
            var middleModel = cache.Open(middle, @"C:\models\middle", CreateResource, out _);
            var unrelatedModel = cache.Open(unrelated, @"C:\models\unrelated", CreateResource, out _);
            using var rootChannel = new OnnxModelLoadChannel(root);
            rootChannel.BindChildProcess(Environment.ProcessId);
            FlowBloxRuntimeModelCoordinator.SetParentPipe(middle, rootChannel.PipeName);
            using var middleChannel = new OnnxModelLoadChannel(middle);
            middleChannel.BindChildProcess(Environment.ProcessId);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            await OnnxModelLoadChannel.RequestAsync(middleChannel.PipeName, int.MaxValue, @"C:\models\leaf", timeout.Token);

            Assert.IsTrue(rootModel.IsDisposed);
            Assert.IsTrue(middleModel.IsDisposed);
            Assert.IsFalse(unrelatedModel.IsDisposed);
            FlowBloxRuntimeModelCoordinator.SetParentPipe(middle, null);
            var reloaded = cache.Open(middle, @"C:\models\middle", CreateResource, out var reused);
            Assert.IsFalse(reused);
            Assert.AreNotSame(middleModel, reloaded);
            cache.Close(middle, @"C:\models\middle");
            cache.Close(unrelated, @"C:\models\unrelated");
        }

        [TestMethod]
        public async Task DescendantLoadRespectsMultipleModelsOptionAndStillNotifiesAncestors()
        {
            var root = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var rootModel = cache.Open(root, @"C:\models\root", CreateResource, out _);
            FlowBloxOptions.GetOptionInstance().GetOption("AI.Onnx.AllowMultipleLoadedModels").Value = "true";
            var middle = CreateRuntime();
            var middleModel = cache.Open(middle, @"C:\models\middle", CreateResource, out _);
            using var rootChannel = new OnnxModelLoadChannel(root);
            rootChannel.BindChildProcess(Environment.ProcessId);
            FlowBloxRuntimeModelCoordinator.SetParentPipe(middle, rootChannel.PipeName);
            using var middleChannel = new OnnxModelLoadChannel(middle);
            middleChannel.BindChildProcess(Environment.ProcessId);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            await OnnxModelLoadChannel.RequestAsync(middleChannel.PipeName, int.MaxValue, @"C:\models\leaf", timeout.Token);

            Assert.IsTrue(rootModel.IsDisposed);
            Assert.IsFalse(middleModel.IsDisposed);
            cache.Close(middle, @"C:\models\middle");
        }

        [TestMethod]
        public void CachedModelReuseDoesNotRequestAnotherAncestorRelease()
        {
            var runtime = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var model = cache.Open(runtime, @"C:\models\cached", CreateResource, out _);
            FlowBloxRuntimeModelCoordinator.SetParentPipe(runtime, "no-parent-listener-" + Guid.NewGuid().ToString("N"));

            Assert.AreSame(model, cache.Open(runtime, @"C:\models\cached", CreateResource, out var reused));
            Assert.IsTrue(reused);
            cache.Close(runtime, @"C:\models\cached");
        }

        [TestMethod]
        public void MultipleModelOptionDoesNotRequestAncestorReleaseOnLoad()
        {
            FlowBloxOptions.GetOptionInstance().GetOption("AI.Onnx.AllowMultipleLoadedModels").Value = "true";
            var runtime = CreateRuntime();
            FlowBloxRuntimeModelCoordinator.SetParentPipe(runtime, "no-parent-listener-" + Guid.NewGuid().ToString("N"));
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();

            var model = cache.Open(runtime, @"C:\models\new", CreateResource, out _);

            Assert.IsFalse(model.IsDisposed);
            cache.Close(runtime, @"C:\models\new");
        }

        [TestMethod]
        public async Task UnexpectedChildCannotReleaseRuntimeModels()
        {
            var runtime = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var model = cache.Open(runtime, @"C:\models\parent", CreateResource, out _);
            using var channel = new OnnxModelLoadChannel(runtime);
            channel.BindChildProcess(int.MaxValue);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            await Assert.ThrowsAsync<IOException>(() => OnnxModelLoadChannel.RequestAsync(
                channel.PipeName, int.MaxValue, @"C:\models\child", timeout.Token));

            Assert.IsFalse(model.IsDisposed);
            cache.Close(runtime, @"C:\models\parent");
        }

        [TestMethod]
        public void AncestorReleaseWaitsForActiveInferenceAndCanBeCancelled()
        {
            var runtime = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var model = cache.Open(runtime, @"C:\models\parent", CreateResource, out _);
            using var timeout = new CancellationTokenSource();
            using var attempting = new ManualResetEventSlim();
            Task release;
            using (cache.Enter(runtime))
            {
                release = Task.Run(() =>
                {
                    attempting.Set();
                    FlowBloxRuntimeModelCoordinator.ReleaseForDescendant(runtime, int.MaxValue, @"C:\models\child", timeout.Token);
                });
                Assert.IsTrue(attempting.Wait(TimeSpan.FromSeconds(5)));
                timeout.Cancel();
                Assert.Throws<OperationCanceledException>(() => release.GetAwaiter().GetResult());
                Assert.IsFalse(model.IsDisposed);
            }
            FlowBloxRuntimeModelCoordinator.ReleaseForDescendant(runtime, int.MaxValue, @"C:\models\child", CancellationToken.None);
            Assert.IsTrue(model.IsDisposed);
        }

        [TestMethod]
        [TestCategory(FlowBloxTestCategories.IntegrationTests)]
        public async Task ExternalChildReceivesAcknowledgementAfterAncestorCachesAreReleased()
        {
            var root = CreateRuntime();
            var middle = CreateRuntime();
            var unrelated = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var rootModel = cache.Open(root, @"C:\models\root", CreateResource, out _);
            var middleModel = cache.Open(middle, @"C:\models\middle", CreateResource, out _);
            var unrelatedModel = cache.Open(unrelated, @"C:\models\unrelated", CreateResource, out _);
            using var rootChannel = new OnnxModelLoadChannel(root);
            rootChannel.BindChildProcess(Environment.ProcessId);
            FlowBloxRuntimeModelCoordinator.SetParentPipe(middle, rootChannel.PipeName);
            using var middleChannel = new OnnxModelLoadChannel(middle);
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe"),
                UseShellExecute = false,
                CreateNoWindow = true
            };
            startInfo.Environment["FLOWBLOX_TEST_MODEL_PIPE"] = middleChannel.PipeName;
            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-NonInteractive");
            startInfo.ArgumentList.Add("-Command");
            startInfo.ArgumentList.Add("""
                $ErrorActionPreference = 'Stop'
                $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', $env:FLOWBLOX_TEST_MODEL_PIPE, [IO.Pipes.PipeDirection]::InOut)
                try {
                    $pipe.Connect(10000)
                    $writer = [IO.StreamWriter]::new($pipe)
                    $writer.AutoFlush = $true
                    $reader = [IO.StreamReader]::new($pipe)
                    $writer.WriteLine((@{ SenderProcessId = $PID; LoadingProcessId = $PID; ModelFolder = 'synthetic-child-model' } | ConvertTo-Json -Compress))
                    if ($reader.ReadLine() -ne 'released') { exit 2 }
                } finally { $pipe.Dispose() }
                """);
            using var child = System.Diagnostics.Process.Start(startInfo)!;
            middleChannel.BindChildProcess(child.Id);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try
            {
                await child.WaitForExitAsync(timeout.Token);
                Assert.AreEqual(0, child.ExitCode);
                Assert.IsTrue(rootModel.IsDisposed);
                Assert.IsTrue(middleModel.IsDisposed);
                Assert.IsFalse(unrelatedModel.IsDisposed);
            }
            finally
            {
                if (!child.HasExited)
                {
                    child.Kill();
                    await child.WaitForExitAsync();
                }
                cache.Close(root, @"C:\models\root");
                cache.Close(middle, @"C:\models\middle");
                cache.Close(unrelated, @"C:\models\unrelated");
            }
        }

        [TestMethod]
        [DataRow("released", true)]
        [DataRow("rejected", false)]
        public async Task NewModelFactoryWaitsForSuccessfulAncestorAcknowledgement(string acknowledgement, bool accepted)
        {
            var runtime = CreateRuntime();
            var cache = new FlowBloxRuntimeModelCache<TestModelResource>();
            var pipeName = "FlowBlox.Onnx.Test." + Guid.NewGuid().ToString("N");
            using var pipe = new System.IO.Pipes.NamedPipeServerStream(
                pipeName,
                System.IO.Pipes.PipeDirection.InOut,
                1,
                System.IO.Pipes.PipeTransmissionMode.Byte,
                System.IO.Pipes.PipeOptions.Asynchronous | System.IO.Pipes.PipeOptions.CurrentUserOnly);
            FlowBloxRuntimeModelCoordinator.SetParentPipe(runtime, pipeName);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var loading = Task.Run(() => cache.Open(runtime, @"C:\models\child", CreateResource, out _));
            await pipe.WaitForConnectionAsync(timeout.Token);
            using var reader = new StreamReader(pipe, leaveOpen: true);
            using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
            var message = await reader.ReadLineAsync(timeout.Token);
            var request = System.Text.Json.JsonSerializer.Deserialize<OnnxModelLoadRequest>(message!)!;
            Assert.AreEqual(Environment.ProcessId, request.LoadingProcessId);
            Assert.AreEqual(@"C:\models\child", request.ModelFolder);
            Assert.AreEqual(0, _createdResources);
            Assert.IsFalse(loading.IsCompleted);

            await writer.WriteLineAsync(acknowledgement.AsMemory(), timeout.Token);

            if (accepted)
            {
                await loading.WaitAsync(timeout.Token);
                Assert.AreEqual(1, _createdResources);
                cache.Close(runtime, @"C:\models\child");
            }
            else
            {
                await Assert.ThrowsAsync<IOException>(() => loading);
                Assert.AreEqual(0, _createdResources);
            }
        }

        private static FlowBloxUnitTestRuntime CreateRuntime()
        {
            var project = new FlowBloxProject();
            FlowBloxProjectManager.Instance.ActiveProject = project;
            var startFlowBlock = project.FlowBloxRegistry.CreateFlowBlockUnregistered<StartFlowBlock>();
            project.FlowBloxRegistry.PostProcessFlowBlockCreated(startFlowBlock);
            project.FlowBloxRegistry.Register(startFlowBlock);
            return new FlowBloxUnitTestRuntime(project);
        }

        private sealed class TestModelResource : IDisposable
        {
            public bool IsDisposed { get; private set; }

            public void Dispose() => IsDisposed = true;
        }
    }
}
