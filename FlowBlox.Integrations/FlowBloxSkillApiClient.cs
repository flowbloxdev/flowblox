using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FlowBlox.Integrations.Models;

namespace FlowBlox.Integrations;

/// <summary>
/// Typed client for the independent PHP Skill API; desktop tokens and Lambda signing secrets remain separate.
/// </summary>
public sealed class FlowBloxSkillApiClient : ISkillAssistantClient
{
    private readonly HttpClient _http;
    private readonly Uri _endpoint;
    private readonly string? _serviceSecret;
    public string InstallationToken { get; set; } = string.Empty;

    public FlowBloxSkillApiClient(HttpClient http, string baseUrl, string? serviceSecret = null)
    {
        _endpoint = ValidateEndpoint(baseUrl);
        _http = http;
        _serviceSecret = serviceSecret;
    }

    public static Uri ValidateEndpoint(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)
            || !Uri.TryCreate(baseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var uri)
            || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0
            || (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
        {
            throw new ArgumentException("Skill API requires HTTPS; HTTP is allowed only on loopback.", nameof(baseUrl));
        }
        return uri;
    }

    public async Task<bool> IsAvailableAsync(CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_endpoint, "index.php?route=health"));
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return false;
        }
    }

    public Task<InstallationRegistration> RegisterAsync(CancellationToken token) =>
        SendAsync<InstallationRegistration>(HttpMethod.Post, "installations", new { }, token);

    public Task<PairingStatus> StartPairingAsync(CancellationToken token) =>
        SendAsync<PairingStatus>(HttpMethod.Post, "pairing", new { }, token);

    public Task<PairingStatus> GetPairingAsync(CancellationToken token) =>
        SendAsync<PairingStatus>(HttpMethod.Get, "pairing", null, token);

    public Task<PairingStatus> ConfirmAsync(string id, string comparison, CancellationToken token) =>
        SendAsync<PairingStatus>(HttpMethod.Post, "pairing/confirm", new { PairingId = id, ComparisonCode = comparison }, token);

    public Task<PairingStatus> RevokeAsync(CancellationToken token) =>
        SendAsync<PairingStatus>(HttpMethod.Delete, "pairing", null, token);

    public Task<System.Text.Json.JsonElement> DeleteInstallationAsync(CancellationToken token) =>
        SendAsync<System.Text.Json.JsonElement>(HttpMethod.Delete, "installations", null, token);

    public Task<SkillPollResponse> PollAsync(CancellationToken token) =>
        SendAsync<SkillPollResponse>(HttpMethod.Post, "jobs/poll", new { }, token);

    public Task<JsonElement> CompleteAsync(string id, SkillResult result, CancellationToken token) =>
        SendAsync<JsonElement>(HttpMethod.Post, "jobs/result", new { Id = id, Result = result }, token);

    public Task<SkillResult> SendAssistantAsync(SkillRequest request, CancellationToken cancellationToken) =>
        SendAsync<SkillResult>(HttpMethod.Post, "assistant", request, cancellationToken, sign: true);

    private async Task<T> SendAsync<T>(
        HttpMethod method,
        string route,
        object? body,
        CancellationToken token,
        bool sign = false)
    {
        var json = body == null ? string.Empty : JsonSerializer.Serialize(body);
        using var request = new HttpRequestMessage(method, new Uri(_endpoint, "index.php?route=" + Uri.EscapeDataString(route)));
        if (body != null)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        if (sign)
        {
            if (string.IsNullOrEmpty(_serviceSecret) || _serviceSecret.Length < 32)
                throw new InvalidOperationException("The Lambda signing secret is missing.");
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            var signature = HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(_serviceSecret),
                Encoding.UTF8.GetBytes(timestamp + "\n" + nonce + "\n" + json));
            request.Headers.Add("X-FB-Timestamp", timestamp);
            request.Headers.Add("X-FB-Nonce", nonce);
            request.Headers.Add("X-FB-Signature", Convert.ToHexString(signature).ToLowerInvariant());
        }
        else if (!string.IsNullOrEmpty(InstallationToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", InstallationToken);
        using var response = await _http.SendAsync(request, token);
        var text = await response.Content.ReadAsStringAsync(token);
        if (!response.IsSuccessStatusCode)
        {
            var code = "http_error";
            try
            {
                using var error = JsonDocument.Parse(text);
                if (error.RootElement.TryGetProperty("errorCode", out var value))
                    code = value.GetString() ?? code;
            }
            catch (JsonException) { }
            throw new SkillApiException(response.StatusCode, code);
        }
        return JsonSerializer.Deserialize<T>(text, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Skill API returned an empty response.");
    }
}
