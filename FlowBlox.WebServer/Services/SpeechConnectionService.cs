using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.WebServer;
using FlowBlox.Integrations;
using FlowBlox.Integrations.Models;
using FlowBlox.WebServer.Models;
using Microsoft.AspNetCore.DataProtection;

namespace FlowBlox.WebServer.Services;

/// <summary>
/// Owns protected local installation credentials; the Lambda service secret never reaches the desktop.
/// </summary>
public sealed class SpeechConnectionService
{
    private readonly IDataProtector _protector;
    private readonly WebServerConfiguration _configuration;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(18)
    };
    private readonly string _path = Path.Combine(GlobalPaths.UserDataDirectory, "speech", "connection.protected");
    private SpeechConnectionSettings _settings;
    public string Endpoint => _settings.Endpoint;
    public bool Configured => !string.IsNullOrEmpty(_settings.InstallationToken);
    public bool Connected { get; internal set; }
    public string? LastErrorCode { get; internal set; }

    public SpeechConnectionService(IDataProtectionProvider protection, WebServerConfiguration configuration)
    {
        _configuration = configuration;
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

    public FlowBloxSkillApiClient CreateClient() => new(_http, _settings.Endpoint)
    {
        InstallationToken = _settings.InstallationToken
    };

    public async Task<PairingStatus> StartPairingAsync(string endpoint, CancellationToken token)
    {
        RequireSafeConfiguration();
        await _gate.WaitAsync(token);
        try
        {
            FlowBloxSkillApiClient.ValidateEndpoint(endpoint);
            if (Configured && !string.Equals(endpoint.TrimEnd('/'), Endpoint.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Disconnect before changing the relay endpoint.");
            if (!Configured)
            {
                var client = new FlowBloxSkillApiClient(_http, endpoint);
                var registration = await client.RegisterAsync(token);
                _settings.Endpoint = endpoint.TrimEnd('/');
                _settings.InstallationId = registration.InstallationId;
                _settings.InstallationToken = registration.Token;
                Save();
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
}