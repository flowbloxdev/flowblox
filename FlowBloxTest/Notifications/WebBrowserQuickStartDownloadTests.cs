using System.Net;
using FlowBlox.Core.Constants;
using FlowBlox.UICore.PopUp.Implementations;
using FlowBlox.UICore.PopUp.Utilities;

namespace FlowBloxTest.Notifications;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class WebBrowserQuickStartDownloadTests
{
    [TestMethod]
    public void LatestDownload_UsesTheStableDriverForTheWindowsPlatform()
    {
        const string metadata = """
            {"channels":{"Stable":{"version":"123.0.4567.89","downloads":{"chromedriver":[
                {"platform":"win32","url":"https://example.com/driver-win32.zip"},
                {"platform":"win64","url":"https://example.com/driver-win64.zip"}
            ]}}}}
            """;
        using var handler = new QuickStartDownloadHttpHandler
        {
            Respond = (request, _) =>
            {
                Assert.AreEqual(GlobalUrls.ChromeForTestingStableMetadata, request.RequestUri!.AbsoluteUri);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(metadata) };
            }
        };
        using var httpClient = new HttpClient(handler);
        var provider = new WebBrowserPopUpProvider(new ChromeDriverDownloadCache(httpClient));

        var description = provider.CreateQuickStart().Steps[1].Description;

        StringAssert.Contains(description, "123.0.4567.89");
        StringAssert.Contains(description, Environment.Is64BitOperatingSystem ? "driver-win64.zip" : "driver-win32.zip");
        Assert.IsFalse(description.Contains(Environment.Is64BitOperatingSystem ? "driver-win32.zip" : "driver-win64.zip"));
    }

    [TestMethod]
    [DataRow("not-json")]
    [DataRow("""{}""")]
    [DataRow("""{"channels":{"Stable":{"version":"123.0.4567.89","downloads":{"chromedriver":[]}}}}""")]
    [DataRow("""{"channels":{"Stable":{"version":"123.0.4567.89","downloads":{"chromedriver":[{"platform":"linux64","url":"https://example.com/driver-linux.zip"}]}}}}""")]
    public void UnusableMetadata_OmitsTheWholeOptionalParagraphAndKeepsTheFallback(string metadata)
    {
        using var handler = new QuickStartDownloadHttpHandler
        {
            Respond = (_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(metadata) }
        };
        using var httpClient = new HttpClient(handler);
        var provider = new WebBrowserPopUpProvider(new ChromeDriverDownloadCache(httpClient));

        var description = provider.CreateQuickStart().Steps[1].Description;

        StringAssert.Contains(description, GlobalUrls.ChromeDriverDownloads);
        Assert.IsFalse(description.Contains("123.0.4567.89"));
        Assert.IsFalse(description.Contains("{2}"));
        Assert.IsFalse(description.Contains("example.com"));
    }

    [TestMethod]
    public void HttpFailure_IsRetainedAcrossRepeatedCallsAndProviderInstances()
    {
        var attempts = 0;
        using var handler = new QuickStartDownloadHttpHandler
        {
            Respond = (_, _) =>
            {
                attempts++;
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }
        };
        using var httpClient = new HttpClient(handler);
        var downloadCache = new ChromeDriverDownloadCache(httpClient);
        var firstProvider = new WebBrowserPopUpProvider(downloadCache);
        var secondProvider = new WebBrowserPopUpProvider(downloadCache);

        foreach (var provider in new[] { firstProvider, firstProvider, secondProvider })
        {
            var description = provider.CreateQuickStart().Steps[1].Description;
            Assert.IsTrue(description.EndsWith($"({GlobalUrls.ChromeDriverDownloads})"));
        }
        Assert.AreEqual(1, attempts);
    }

    [TestMethod]
    public void Timeout_OmitsTheDownloadParagraphWithoutRetrying()
    {
        var attempts = 0;
        var cancellationObserved = false;
        using var handler = new QuickStartDownloadHttpHandler
        {
            Respond = (_, cancellationToken) =>
            {
                attempts++;
                cancellationToken.WaitHandle.WaitOne();
                cancellationObserved = cancellationToken.IsCancellationRequested;
                throw new OperationCanceledException(cancellationToken);
            }
        };
        using var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(20) };
        var downloadCache = new ChromeDriverDownloadCache(httpClient);
        var provider = new WebBrowserPopUpProvider(downloadCache);

        var description = provider.CreateQuickStart().Steps[1].Description;

        var repeatedDescription = new WebBrowserPopUpProvider(downloadCache).CreateQuickStart().Steps[1].Description;

        Assert.IsTrue(cancellationObserved);
        Assert.AreEqual(description, repeatedDescription);
        Assert.AreEqual(1, attempts);
        Assert.IsTrue(description.EndsWith($"({GlobalUrls.ChromeDriverDownloads})"));
    }
    [TestMethod]
    public async Task ConcurrentReaders_ShareASingleSuccessfulRequest()
    {
        const string metadata = """
            {"channels":{"Stable":{"version":"123.0.4567.89","downloads":{"chromedriver":[
                {"platform":"win32","url":"https://example.com/driver-win32.zip"},
                {"platform":"win64","url":"https://example.com/driver-win64.zip"}
            ]}}}}
            """;
        var attempts = 0;
        using var handler = new QuickStartDownloadHttpHandler
        {
            Respond = (_, _) =>
            {
                Interlocked.Increment(ref attempts);
                Thread.Sleep(30);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(metadata) };
            }
        };
        using var httpClient = new HttpClient(handler);
        var downloadCache = new ChromeDriverDownloadCache(httpClient);

        var downloads = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(downloadCache.Get)));

        Assert.AreEqual(1, attempts);
        Assert.IsNotNull(downloads[0]);
        foreach (var download in downloads)
            Assert.AreSame(downloads[0], download);
        var provider = new WebBrowserPopUpProvider(downloadCache);
        StringAssert.Contains(provider.CreateQuickStart().Steps[1].Description, "123.0.4567.89");
        Assert.AreEqual(1, attempts);
    }

}
