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
