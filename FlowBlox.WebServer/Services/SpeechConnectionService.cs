using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.WebServer;
using FlowBlox.Core.Util;
using FlowBlox.Integrations;
using FlowBlox.Integrations.Models;
using FlowBlox.WebServer.Models;
using Microsoft.AspNetCore.DataProtection;

namespace FlowBlox.WebServer.Services;

/// <summary>
/// Owns protected local installation credentials; the Lambda service secret never reaches the desktop.
/// </summary>
public sealed class SpeechConnectionService : IDisposable
{
    private readonly IDataProtector _protector;
    private readonly WebServerConfiguration _configuration;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SemaphoreSlim _availabilityGate = new(1, 1);
    private readonly SemaphoreSlim _configurationChanged = new(0, 1);
    private readonly HttpClient _http;
    private readonly string _path;
    private string? _checkedEndpoint;
    private DateTimeOffset _availabilityExpires;
    private bool _available;
    private SpeechConnectionSettings _settings;
    public string Endpoint
    {
        get
        {
            var endpoint = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiSkillServiceBaseUrl)?.Value;
            if (string.IsNullOrWhiteSpace(endpoint))
                throw new InvalidOperationException($"Required option '{OptionsConstants.ApiSkillServiceBaseUrl}' is not configured.");

            return FlowBloxSkillApiClient.ValidateEndpoint(endpoint).AbsoluteUri;
        }
    }
    public bool Configured => !string.IsNullOrEmpty(_settings.InstallationToken);
    public bool Connected { get; internal set; }
    public string? LastErrorCode { get; internal set; }

    public SpeechConnectionService(IDataProtectionProvider protection, WebServerConfiguration configuration)
        : this(
            protection,
            configuration,
            new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(18) },
            Path.Combine(GlobalPaths.UserDataDirectory, "speech", "connection.protected"))
    {
    }

    public SpeechConnectionService(
        IDataProtectionProvider protection,
        WebServerConfiguration configuration,
        HttpClient http,
        string settingsPath)
    {
        _configuration = configuration;
        _http = http;
        _path = settingsPath;
        _protector = protection.CreateProtector("FlowBlox.Speech.Connection.v1");
        _settings = File.Exists(_path)
            ? JsonSerializer.Deserialize<SpeechConnectionSettings>(_protector.Unprotect(File.ReadAllText(_path)))
                ?? throw new InvalidDataException("Invalid speech connection settings.")
            : new SpeechConnectionSettings();
        if (string.IsNullOrEmpty(_settings.LocalApiToken))
        {
            _settings.LocalApiToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            Save();
        }
    }

    public async Task<bool> IsAvailableAsync(CancellationToken token, bool forceRefresh = false)
    {
        await _availabilityGate.WaitAsync(token);
        try
        {
            var endpoint = Endpoint;
            if (!forceRefresh && _checkedEndpoint == endpoint && DateTimeOffset.UtcNow < _availabilityExpires)
                return _available;

            _available = await new FlowBloxSkillApiClient(_http, endpoint).IsAvailableAsync(token);
            _checkedEndpoint = endpoint;
            _availabilityExpires = DateTimeOffset.UtcNow.AddSeconds(30);
            return _available;
        }
        finally
        {
            _availabilityGate.Release();
        }
    }

    public async Task WaitUntilConfiguredAsync(CancellationToken token)
    {
        while (!Configured)
            await _configurationChanged.WaitAsync(token);
    }

    public void RequireSafeConfiguration()
    {
        if (string.IsNullOrWhiteSpace(_configuration.AppPassword)
            && !IPAddress.IsLoopback(IPAddress.Parse(_configuration.BindAddress)))
            throw new InvalidOperationException("Speech configuration requires a loopback binding or dashboard password.");
    }

    public bool ValidateLocalToken(string? token)
    {
        if (string.IsNullOrEmpty(token))
            return false;
        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(_settings.LocalApiToken)),
            SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    public string GetLocalApiToken()
    {
        RequireSafeConfiguration();
        return _settings.LocalApiToken;
    }

    public FlowBloxSkillApiClient CreateClient()
    {
        var endpoint = Endpoint;
        if (Configured && new Uri(endpoint) != FlowBloxSkillApiClient.ValidateEndpoint(_settings.Endpoint))
            throw new InvalidOperationException("The configured Skill API endpoint differs from the registered installation. Restore the original endpoint and disconnect before switching endpoints.");

        return new FlowBloxSkillApiClient(_http, endpoint)
        {
            InstallationToken = _settings.InstallationToken
        };
    }

    public async Task<PairingStatus> StartPairingAsync(CancellationToken token)
    {
        RequireSafeConfiguration();
        await _gate.WaitAsync(token);
        try
        {
            var endpoint = Endpoint;
            if (!Configured)
            {
                var client = new FlowBloxSkillApiClient(_http, endpoint);
                var registration = await client.RegisterAsync(token);
                _settings.Endpoint = endpoint.TrimEnd('/');
                _settings.InstallationId = registration.InstallationId;
                _settings.InstallationToken = registration.Token;
                Save();
                if (_configurationChanged.CurrentCount == 0)
                    _configurationChanged.Release();
            }
            return await CreateClient().StartPairingAsync(token);
        }
        finally { _gate.Release(); }
    }

    public Task<PairingStatus> GetPairingAsync(CancellationToken token) =>
        Configured ? CreateClient().GetPairingAsync(token) : Task.FromResult(new PairingStatus());

    public Task<PairingStatus> ConfirmAsync(PairingStatus status, CancellationToken token)
    {
        RequireSafeConfiguration();
        return CreateClient().ConfirmAsync(
            status.PairingId ?? throw new InvalidOperationException("Pairing is missing."),
            status.ComparisonCode ?? throw new InvalidOperationException("Comparison code is missing."),
            token);
    }

    public async Task DisconnectAsync(CancellationToken token)
    {
        RequireSafeConfiguration();
        await _gate.WaitAsync(token);
        try
        {
            if (Configured)
            {
                try { await CreateClient().DeleteInstallationAsync(token); }
                catch (SkillApiException exception) when (exception.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.NotFound)
                {
                    // A server-side revocation has already removed this installation's access.
                }
            }
            _settings.InstallationToken = string.Empty;
            _settings.InstallationId = string.Empty;
            Connected = false;
            Save();
        }
        finally { _gate.Release(); }
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temporary, _protector.Protect(JsonSerializer.Serialize(_settings)));
        File.Move(temporary, _path, overwrite: true);
    }

    public void Dispose()
    {
        _http.Dispose();
        _gate.Dispose();
        _availabilityGate.Dispose();
        _configurationChanged.Dispose();
    }
}
