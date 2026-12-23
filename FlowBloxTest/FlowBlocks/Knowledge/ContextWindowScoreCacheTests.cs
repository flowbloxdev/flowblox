using FlowBlox.Core.Util.Knowledge.ContextSelection;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ContextWindowScoreCacheTests
{
    [TestMethod]
    public void IdenticalInputsReuseTheScoreWithinAnInvocationButNotAcrossInvocations()
    {
        var cache = new ContextWindowScoreCache();
        var evaluations = 0;
        Func<double> evaluate = () => ++evaluations;

        Assert.AreEqual(1d, cache.GetOrAdd("model:cpu", "prompt", "header\nbody", 512, evaluate, default));
        Assert.AreEqual(1d, cache.GetOrAdd("model:cpu", "prompt", "header\nbody", 512, evaluate, default));
        Assert.AreEqual(1, evaluations);

        var nextInvocation = new ContextWindowScoreCache();

        Assert.AreEqual(2d, nextInvocation.GetOrAdd("model:cpu", "prompt", "header\nbody", 512, evaluate, default));
    }

    [TestMethod]
    [DataRow("other:cpu", "prompt", "header\nbody", 512)]
    [DataRow("model:gpu", "prompt", "header\nbody", 512)]
    [DataRow("model:cpu", "other prompt", "header\nbody", 512)]
    [DataRow("model:cpu", "prompt", "other header\nbody", 512)]
    [DataRow("model:cpu", "prompt", "header\nother body", 512)]
    [DataRow("model:cpu", "prompt", "header\nbody", 1024)]
    public void ChangedScoringInputsAreEvaluatedIndependently(string model, string prompt, string window, int limit)
    {
        var cache = new ContextWindowScoreCache();
        cache.GetOrAdd("model:cpu", "prompt", "header\nbody", 512, () => 0.1, default);

        var result = cache.GetOrAdd(model, prompt, window, limit, () => 0.9, default);

        Assert.AreEqual(0.9, result);
    }

    [TestMethod]
    public void KeyComponentsCannotBeConfusedWithConcatenatedText()
    {
        var cache = new ContextWindowScoreCache();
        cache.GetOrAdd("model", "ab", "c", 512, () => 0.1, default);

        Assert.AreEqual(0.9, cache.GetOrAdd("model", "a", "bc", 512, () => 0.9, default));
    }

    [TestMethod]
    public void FailedOrCancelledEvaluationsDoNotPopulateTheCache()
    {
        var cache = new ContextWindowScoreCache();
        Assert.ThrowsExactly<InvalidDataException>(() =>
            cache.GetOrAdd("model", "prompt", "window", 512, () => throw new InvalidDataException(), default));

        using var cancellation = new CancellationTokenSource();
        Assert.ThrowsExactly<OperationCanceledException>(() => cache.GetOrAdd(
            "model",
            "prompt",
            "window",
            512,
            () =>
            {
                cancellation.Cancel();
                return 0.1;
            },
            cancellation.Token));

        Assert.AreEqual(0.9, cache.GetOrAdd("model", "prompt", "window", 512, () => 0.9, default));
        Assert.ThrowsExactly<OperationCanceledException>(() =>
            cache.GetOrAdd("model", "prompt", "window", 512, () => 0.1, cancellation.Token));
    }

    [TestMethod]
    public void ConcurrentRequestsEvaluateIdenticalInputsOnce()
    {
        var cache = new ContextWindowScoreCache();
        var evaluations = 0;

        Parallel.For(0, 32, _ =>
        {
            var score = cache.GetOrAdd("model", "prompt", "window", 512, () => Interlocked.Increment(ref evaluations), default);
            Assert.AreEqual(1d, score);
        });

        Assert.AreEqual(1, evaluations);
    }
}
