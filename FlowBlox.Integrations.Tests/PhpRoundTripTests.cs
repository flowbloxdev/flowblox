using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using FlowBlox.Integrations.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FlowBlox.Integrations.Tests;

[TestClass]
[DoNotParallelize]
public sealed class PhpRoundTripTests
{
    private string _source = string.Empty;
    private string _php = string.Empty;
    private string _configuration = string.Empty;
    private string _secret = string.Empty;
    private readonly List<Process> _servers = [];
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _source = Environment.GetEnvironmentVariable("FLOWBLOX_SKILL_API_SOURCE") ?? string.Empty;
        _php = Environment.GetEnvironmentVariable("FLOWBLOX_TEST_PHP") ?? @"C:\xampp\php\php.exe";
        if (!Directory.Exists(_source) || !File.Exists(_php))
            Assert.Inconclusive("Set FLOWBLOX_SKILL_API_SOURCE and FLOWBLOX_TEST_PHP for isolated PHP/MySQL round-trip tests.");
        _configuration = Path.Combine(Path.GetTempPath(), "flowblox-skill-fixture-" + Guid.NewGuid().ToString("N") + ".php");
        var result = await FixtureAsync("create");
        using var json = JsonDocument.Parse(result);
        _secret = json.RootElement.GetProperty("Secret").GetString()!;
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        foreach (var server in _servers)
        {
            if (!server.HasExited)
            {
                server.Kill(entireProcessTree: true);
                await server.WaitForExitAsync();
            }
            server.Dispose();
        }
        if (File.Exists(_configuration))
            await FixtureAsync("delete");
        _http.Dispose();
    }

    [TestMethod]
    public async Task DotNetClientPairsPollsAndCorrelatesPhpQueueResult()
    {
        // Two single-threaded PHP development servers share one isolated database.
        // Apache production uses multiple workers for the same concurrency.
        var assistantUrl = await StartServerAsync();
        var listenerUrl = await StartServerAsync();
        var local = new FlowBloxSkillApiClient(_http, listenerUrl);
        var registration = await local.RegisterAsync(CancellationToken.None);
        local.InstallationToken = registration.Token;
        var pairing = await local.StartPairingAsync(CancellationToken.None);
        var assistant = new FlowBloxSkillApiClient(_http, assistantUrl, _secret);
        var claimed = await assistant.SendAssistantAsync(new SkillRequest
        {
            Operation = "pair", ExternalUserId = "synthetic-echo", RequestId = "pair", Code = pairing.Code!
        }, CancellationToken.None);
        var status = await local.GetPairingAsync(CancellationToken.None);
        Assert.IsTrue(status.Claimed);
        Assert.IsFalse(status.Confirmed);
        Assert.AreEqual(claimed.ComparisonCode, status.ComparisonCode);
        await local.ConfirmAsync(status.PairingId!, status.ComparisonCode!, CancellationToken.None);

        var request = new SkillRequest
        {
            ExternalUserId = "synthetic-echo", RequestId = "synthetic-request",
            Payload = new CommandInvocation { CommandName = "synthetic", Locale = "ja-JP", Inputs = new() { ["year"] = "2025" } }
        };
        var pending = assistant.SendAssistantAsync(request, CancellationToken.None);
        var polled = await local.PollAsync(CancellationToken.None);
        Assert.IsNotNull(polled.Job);
        Assert.AreEqual("2025", polled.Job.Payload.Inputs["year"]);
        Assert.AreEqual("ja-JP", polled.Job.Payload.Locale);
        await local.CompleteAsync(polled.Job.Id, new SkillResult { Kind = "started", MessageCode = "Started", ExecutionId = "0aa00000-0000-4000-8000-000000000001" }, CancellationToken.None);
        var response = await pending;
        Assert.AreEqual("Started", response.MessageCode);
        Assert.AreEqual("0aa00000-0000-4000-8000-000000000001", response.ExecutionId);
        var duplicate = await assistant.SendAssistantAsync(request, CancellationToken.None);
        Assert.AreEqual("0aa00000-0000-4000-8000-000000000001", duplicate.ExecutionId);
        request.Payload.CommandName = "different";
        var conflict = await Assert.ThrowsExactlyAsync<SkillApiException>(() => assistant.SendAssistantAsync(request, CancellationToken.None));
        Assert.AreEqual("request_conflict", conflict.ErrorCode);
        var unsupported = await Assert.ThrowsExactlyAsync<SkillApiException>(() => assistant.SendAssistantAsync(
            new SkillRequest
            {
                Operation = "result",
                ExternalUserId = "synthetic-echo",
                RequestId = "unsupported-result-request"
            }, CancellationToken.None));
        Assert.AreEqual("invalid_operation", unsupported.ErrorCode);

        await local.DeleteInstallationAsync(CancellationToken.None);
        var unauthorized = await Assert.ThrowsExactlyAsync<SkillApiException>(() => local.GetPairingAsync(CancellationToken.None));
        Assert.AreEqual(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }

    [TestMethod]
    public async Task IncorrectLambdaSigningKeyIsRejected()
    {
        var url = await StartServerAsync();
        var assistant = new FlowBloxSkillApiClient(_http, url, new string('x', 64));
        var error = await Assert.ThrowsExactlyAsync<SkillApiException>(() => assistant.SendAssistantAsync(new SkillRequest
        {
            Operation = "pairStatus", ExternalUserId = "synthetic-user", RequestId = "synthetic-request"
        }, CancellationToken.None));
        Assert.AreEqual("invalid_service_auth", error.ErrorCode);
    }

    [TestMethod]
    public async Task TimedOutUnacceptedRequestCannotExecuteAfterListenerReconnects()
    {
        var assistantUrl = await StartServerAsync();
        var listenerUrl = await StartServerAsync();
        var local = new FlowBloxSkillApiClient(_http, listenerUrl);
        var registration = await local.RegisterAsync(CancellationToken.None);
        local.InstallationToken = registration.Token;
        var pairing = await local.StartPairingAsync(CancellationToken.None);
        var assistant = new FlowBloxSkillApiClient(_http, assistantUrl, _secret);
        var claimed = await assistant.SendAssistantAsync(new SkillRequest
        {
            Operation = "pair", ExternalUserId = "synthetic-offline", RequestId = "pair", Code = pairing.Code!
        }, CancellationToken.None);
        await local.ConfirmAsync(pairing.PairingId!, claimed.ComparisonCode!, CancellationToken.None);

        var request = new SkillRequest
        {
            ExternalUserId = "synthetic-offline",
            RequestId = "unaccepted-request",
            Payload = new CommandInvocation { CommandName = "synthetic" }
        };
        // Do not poll until the assistant's response window has closed.
        var timeout = await Assert.ThrowsExactlyAsync<SkillApiException>(() =>
            assistant.SendAssistantAsync(request, CancellationToken.None));
        Assert.AreEqual("request_expired", timeout.ErrorCode);

        var reconnected = await local.PollAsync(CancellationToken.None);
        Assert.IsNull(reconnected.Job);
        var retry = await assistant.SendAssistantAsync(request, CancellationToken.None);
        Assert.AreEqual("expired", retry.Kind);
    }

    private async Task<string> StartServerAsync()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var start = new ProcessStartInfo(_php) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-S");
        start.ArgumentList.Add("127.0.0.1:" + port);
        start.ArgumentList.Add("-t");
        start.ArgumentList.Add(Path.Combine(_source, "api"));
        start.Environment["FLOWBLOX_SKILL_CONFIG"] = _configuration;
        var process = Process.Start(start) ?? throw new InvalidOperationException("PHP test server failed to start.");
        _servers.Add(process);
        var url = $"http://127.0.0.1:{port}/";
        for (var attempt = 0; attempt < 30; attempt++)
        {
            try
            {
                using var response = await _http.GetAsync(url + "index.php?route=health");
                if (response.IsSuccessStatusCode) return url;
            }
            catch (HttpRequestException) { }
            await Task.Delay(100);
        }
        throw new InvalidOperationException("PHP test server did not become ready.");
    }

    private async Task<string> FixtureAsync(string operation)
    {
        var start = new ProcessStartInfo(_php) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(Path.Combine(_source, "tests", "fixture.php"));
        start.ArgumentList.Add(operation);
        start.ArgumentList.Add(_configuration);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("PHP fixture failed to start.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
            throw new InvalidOperationException("PHP fixture setup/cleanup failed: " + error);
        return output;
    }
}