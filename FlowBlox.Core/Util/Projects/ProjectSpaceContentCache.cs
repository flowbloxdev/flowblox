using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using Newtonsoft.Json;
using static FlowBlox.Core.ExternalServices.FlowBloxWebApi.FlowBloxWebApiService;

namespace FlowBlox.Core.Util.Projects;

/// <summary>
/// Shares downloaded Project Space definitions across processes; runtime instances are never cached.
/// </summary>
internal sealed class ProjectSpaceContentCache
{
    private readonly string _rootDirectory;

    internal ProjectSpaceContentCache(string rootDirectory = null)
    {
        _rootDirectory = rootDirectory ?? Path.Combine(
            FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsLocalAppDataDir).Value,
            "project-space-cache");
    }

    internal async Task<byte[]> LoadAsync(
        string projectSpaceGuid,
        int? version,
        string userToken,
        FlowBloxWebApiService api,
        bool cacheOnly = false)
    {
        var entry = await LoadEntryAsync(projectSpaceGuid, version, userToken, api, cacheOnly);
        return Convert.FromBase64String(entry.Content);
    }

    internal async Task<ProjectSpaceCacheEntry> LoadEntryAsync(
        string projectSpaceGuid,
        int? version,
        string userToken,
        FlowBloxWebApiService api,
        bool cacheOnly = false,
        FbProjectResult metadata = null)
    {
        var guid = Guid.Parse(projectSpaceGuid);
        var endpoint = FlowBloxApiUrlNomalizer.Normalize(api.BaseUrl);
        var versionName = version?.ToString(CultureInfo.InvariantCulture) ?? "working";
        var projectDirectory = Path.Combine(_rootDirectory, Hash(Encoding.UTF8.GetBytes(endpoint)), guid.ToString("N"));
        var directory = Path.Combine(projectDirectory, versionName);
        var file = Path.Combine(directory, "project.json");
        // Earlier clients stored working content under "latest". Reuse those entries without downloading again.
        var legacyFile = version.HasValue ? null : Path.Combine(projectDirectory, "latest", "project.json");
        var context = $"Project Space GUID={guid:N}, Version={versionName}";
        var logger = FlowBloxLogManager.Instance.GetLogger();

        if (cacheOnly)
        {
            var cached = await ReadCompatibleAsync(file, legacyFile);
            if (cached == null)
                throw new InvalidOperationException($"No valid cached project is available ({context}). Preload the project before cache-only execution.");

            logger.Info($"Using cached project without a server request. {context}");
            return cached;
        }

        Directory.CreateDirectory(directory);
        using var cacheLock = await AcquireLockAsync(Path.Combine(directory, "download.lock"));
        if (metadata == null)
        {
            var metadataResponse = await api.GetProjectAsync(new FbProjectRequest { Guid = guid.ToString("N") }, userToken);
            RequireSuccess(metadataResponse, userToken, context);
            metadata = metadataResponse.ResultObject;
            if (metadata == null)
            {
                RequireLogin(metadataResponse, userToken);
                throw new InvalidOperationException($"Project not found in Project Space ({context}).");
            }
        }

        var fingerprint = GetFingerprint(metadata, version);
        var existing = await ReadAsync(file);
        var usesLegacyEntry = existing == null && legacyFile != null;
        if (usesLegacyEntry)
            existing = await ReadAsync(legacyFile);
        if (fingerprint != null && existing?.Fingerprint == fingerprint
            && (version.HasValue || !metadata.Revision.HasValue || existing.Revision == metadata.Revision))
        {
            if (usesLegacyEntry)
                await WriteAsync(file, existing);
            logger.Info($"Project Space content is unchanged; using cached project. {context}");
            return existing;
        }

        logger.Info($"Downloading missing, changed or unverifiable Project Space content. {context}");
        var response = version.HasValue
            ? await api.GetProjectVersionContentAsync(userToken, guid, version.Value)
            : await api.GetProjectContentAsync(userToken, guid);
        RequireSuccess(response, userToken, context);
        if (string.IsNullOrWhiteSpace(response.ResultObject))
            throw new InvalidOperationException($"Project Space returned empty project content ({context}).");

        var bytes = Convert.FromBase64String(response.ResultObject);
        var entry = new ProjectSpaceCacheEntry
        {
            Revision = version.HasValue ? null : response.Revision,
            UpdatedAt = response.UpdatedAt,
            Fingerprint = !version.HasValue && response.Revision > 0 ? "revision:" + response.Revision.Value.ToString(CultureInfo.InvariantCulture) : fingerprint,
            ContentHash = Hash(bytes),
            Content = response.ResultObject
        };
        await WriteAsync(file, entry);
        logger.Info($"Project Space content downloaded and cached. {context}");
        return entry;
    }

    private static async Task<ProjectSpaceCacheEntry> ReadCompatibleAsync(string file, string legacyFile)
    {
        var entry = await ReadAsync(file);
        if (entry == null && legacyFile != null)
            entry = await ReadAsync(legacyFile);
        return entry;
    }

    private static string GetFingerprint(FbProjectResult metadata, int? version)
    {
        if (!version.HasValue && metadata.Revision > 0)
            return "revision:" + metadata.Revision.Value.ToString(CultureInfo.InvariantCulture);

        var created = metadata.CreatedAt;
        var changed = metadata.UpdatedAt;
        if (version.HasValue)
        {
            // Stable content is immutable; editing its comment does not invalidate the cached content.
            created = metadata.Versions?.FirstOrDefault(item => item.VersionNumber == version.Value)?.CreatedAt;
            changed = null;
            if (!created.HasValue)
                return null;
        }
        else if (!created.HasValue)
        {
            // Missing timestamps cannot prove that the current content is unchanged.
            return null;
        }

        return Hash(Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $"{metadata.Guid}|{version}|{created:O}|{changed:O}")));
    }

    private static async Task<ProjectSpaceCacheEntry> ReadAsync(string file)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var entry = JsonConvert.DeserializeObject<ProjectSpaceCacheEntry>(await reader.ReadToEndAsync());
            if (string.IsNullOrWhiteSpace(entry?.Content) || string.IsNullOrWhiteSpace(entry.ContentHash))
                return null;

            return Hash(Convert.FromBase64String(entry.Content)) == entry.ContentHash ? entry : null;
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Ignoring invalid Project Space cache entry.", exception);
            return null;
        }
    }

    private static async Task WriteAsync(string file, ProjectSpaceCacheEntry entry)
    {
        var temporaryFile = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporaryFile, JsonConvert.SerializeObject(entry));
            File.Move(temporaryFile, file, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryFile))
                File.Delete(temporaryFile);
        }
    }

    private static async Task<FileStream> AcquireLockAsync(string file)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (started.Elapsed < TimeSpan.FromSeconds(30))
            {
                await Task.Delay(50);
            }
        }
    }

    internal static void RequireSuccess(ApiResponse response, string token, string context)
    {
        if (response?.Success == true)
            return;

        RequireLogin(response, token);
        throw new InvalidOperationException($"Failed to retrieve Project Space project ({context}). {response?.ErrorMessage}");
    }

    private static void RequireLogin(ApiResponse response, string token)
    {
        if (response != null && string.IsNullOrWhiteSpace(token) &&
            (response.Success || response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound))
            throw new ProjectSpaceLoginRequiredException();
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
