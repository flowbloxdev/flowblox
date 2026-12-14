using System.Net;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Util;
using FlowBlox.Integrations;
using FlowBlox.WebServer.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FlowBlox.WebServer.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SkillApiAvailabilityTests
{
    [TestMethod]
    [DataRow(HttpStatusCode.OK, true)]
    [DataRow(HttpStatusCode.NotFound, false)]
    [DataRow(HttpStatusCode.ServiceUnavailable, false)]
    [DataRow(HttpStatusCode.Redirect, false)]
    public async Task HealthCheck_UsesHttpSuccessWithoutAnUpDownContract(HttpStatusCode status, bool expected)
    {
        using var handler = new SpeechApiTestHandler { HealthStatus = status };
        using var http = new HttpClient(handler);
        var client = new FlowBloxSkillApiClient(http, "https://example.test/skill-api/") { InstallationToken = "demo-token" };

        Assert.AreEqual(expected, await client.IsAvailableAsync(CancellationToken.None));
        CollectionAssert.AreEqual(new[] { "health" }, handler.Routes.ToArray());
        Assert.IsFalse(handler.HealthUsedAuthorization);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task HealthCheck_ConnectionFailuresAndTimeoutsAreUnavailable(bool timeout)
    {
        using var handler = new SpeechApiTestHandler
        {
            HealthFailure = timeout ? new TaskCanceledException("Demo timeout.") : new HttpRequestException("Demo offline API.")
        };
        using var http = new HttpClient(handler);
        var client = new FlowBloxSkillApiClient(http, "https://example.test/skill-api/");

        Assert.IsFalse(await client.IsAvailableAsync(CancellationToken.None));
    }

    [TestMethod]
    public async Task HealthCheck_RespectsCallerCancellation()
    {
        using var handler = new SpeechApiTestHandler();
        using var http = new HttpClient(handler);
        var client = new FlowBloxSkillApiClient(http, "https://example.test/skill-api/");
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => client.IsAvailableAsync(stop.Token));
    }

    [TestMethod]
    public async Task AvailabilityCache_AvoidsRepeatedRequestsAndAllowsAFreshClickCheck()
    {
        using var fixture = new SpeechConnectionTestFixture();
        fixture.Handler.HealthStatus = HttpStatusCode.NotFound;

        Assert.IsFalse(await fixture.Connection.IsAvailableAsync(CancellationToken.None));
        fixture.Handler.HealthStatus = HttpStatusCode.OK;
        Assert.IsFalse(await fixture.Connection.IsAvailableAsync(CancellationToken.None));
        Assert.AreEqual(1, fixture.Handler.Routes.Count);
        Assert.IsTrue(await fixture.Connection.IsAvailableAsync(CancellationToken.None, forceRefresh: true));
        Assert.AreEqual(2, fixture.Handler.Routes.Count);
    }

    [TestMethod]
    public async Task UnconfiguredConnection_WaitsWithoutCallingTheApi()
    {
        using var fixture = new SpeechConnectionTestFixture();
        using var stop = new CancellationTokenSource();
        var waiting = fixture.Connection.WaitUntilConfiguredAsync(stop.Token);

        Assert.IsFalse(waiting.IsCompleted);
        Assert.IsEmpty(fixture.Handler.Routes);
        stop.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => waiting);
    }

    [TestMethod]
    public async Task Worker_ConfiguredButOfflineDoesNotPollJobsOrLogFailures()
    {
        using var fixture = new SpeechConnectionTestFixture(configured: true);
        fixture.Handler.HealthStatus = HttpStatusCode.NotFound;
        var logger = new SpeechWorkerTestLogger();
        var commands = new SpeechCommandService(new DashboardService(NullLogger<DashboardService>.Instance));
        using var worker = new SpeechQueueWorker(fixture.Connection, commands, logger);

        await worker.StartAsync(CancellationToken.None);
        await fixture.Handler.HealthRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "health" }, fixture.Handler.Routes.ToArray());
        Assert.IsEmpty(logger.Levels);
        Assert.IsFalse(fixture.Connection.Connected);
    }

    [TestMethod]
    public async Task Worker_StartsPollingWhenAConnectionIsConfiguredAfterHostStartup()
    {
        using var fixture = new SpeechConnectionTestFixture();
        var commands = new SpeechCommandService(new DashboardService(NullLogger<DashboardService>.Instance));
        using var worker = new SpeechQueueWorker(fixture.Connection, commands, NullLogger<SpeechQueueWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await fixture.Connection.StartPairingAsync(CancellationToken.None);
        await fixture.Handler.PollRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);

        Assert.IsTrue(fixture.Connection.Configured);
        Assert.IsTrue(fixture.Handler.Routes.Contains("jobs/poll"));
    }

    [TestMethod]
    public async Task ConfiguredEndpoint_DrivesHealthRegistrationAndPairing()
    {
        using var fixture = new SpeechConnectionTestFixture(endpoint: "https://demo.test/custom-relay/");

        Assert.IsTrue(await fixture.Connection.IsAvailableAsync(CancellationToken.None));
        await fixture.Connection.StartPairingAsync(CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "health", "installations", "pairing" }, fixture.Handler.Routes.ToArray());
        Assert.IsTrue(fixture.Handler.RequestUris.All(uri => uri.Host == "demo.test" && uri.AbsolutePath == "/custom-relay/index.php"));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow(null)]
    public async Task MissingEndpoint_IsAConfigurationErrorWithoutFallbackEvenForRegisteredInstallations(string? endpoint)
    {
        using var fixture = new SpeechConnectionTestFixture(configured: true);
        var options = FlowBloxOptions.GetOptionInstance();
        if (endpoint == null)
            options.OptionCollection.Remove(OptionsConstants.ApiSkillServiceBaseUrl);
        else
            options.GetOption(OptionsConstants.ApiSkillServiceBaseUrl).Value = endpoint;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Connection.IsAvailableAsync(CancellationToken.None));

        StringAssert.Contains(exception.Message, OptionsConstants.ApiSkillServiceBaseUrl);
        Assert.IsEmpty(fixture.Handler.Routes);
    }

    [TestMethod]
    [DataRow("https://different.test/skill-api/")]
    [DataRow("https://example.test/Skill-Api/")]
    public async Task ChangedEndpoint_DoesNotSendExistingInstallationCredentialsToAnotherService(string endpoint)
    {
        using var fixture = new SpeechConnectionTestFixture(configured: true, endpoint: endpoint);

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Connection.StartPairingAsync(CancellationToken.None));
        Assert.Throws<InvalidOperationException>(() => fixture.Connection.CreateClient());
        Assert.IsEmpty(fixture.Handler.Routes);
    }
}
