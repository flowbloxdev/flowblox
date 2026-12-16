using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.AvaloniaDesktop.Services.Updates;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Components.Knowledge;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Services;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    public async Task<bool> RunPortableChecksAsync(string directory, PortableReleaseScenarioHandler handler)
    {
        var checks = new List<string>();
        string error = null;
        try
        {
            VerifyPortable(ApplicationStateService.Current.IsPortable, "Build switch reaches the running application", checks);
            var notifications = FlowBloxServiceLocator.Instance.GetService<IAppNotificationService>();
            FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.UpdatesAutoDownload).Value = "true";
            FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.UpdatesInstallOnExit).Value = "true";
            await _window.CheckForUpdatesAsync(false);
            var notification = notifications.GetCurrentNotification();
            VerifyPortable(notification?.UiActions.Single().Id == "update.release" && notification.UiOptions.Count == 0
                && notification.Message.Contains("30.1.0"), "Portable updates offer only the GitHub release despite enabled automatic updates", checks);
            VerifyPortable(notification.ExpiresUtc > DateTimeOffset.UtcNow.AddSeconds(13)
                && notification.ExpiresUtc <= DateTimeOffset.UtcNow.AddSeconds(15), "Release hint expires after 15 seconds", checks);
            VerifyPortable(!_window.IsUpdateInstallationPending, "No installer is armed", checks);
            await Task.Delay(TimeSpan.FromSeconds(15.2));
            VerifyPortable(notifications.GetCurrentNotification() == null, "Release notification actually disappears", checks);
            await _window.CheckForUpdatesAsync(true);
            VerifyPortable(notifications.GetCurrentNotification()?.UiActions.Single().Id == "update.release",
                "Manual update check restores an expired release link", checks);
            handler.HasPortableAsset = false;
            await _window.CheckForUpdatesAsync(false);
            VerifyPortable(notifications.GetCurrentNotification() == null, "An MSI-only release does not announce a portable update", checks);
            handler.HasPortableAsset = true;
            handler.Prerelease = true;
            await _window.CheckForUpdatesAsync(false);
            VerifyPortable(notifications.GetCurrentNotification() == null, "Prereleases do not announce a stable portable update", checks);
            handler.Prerelease = false;
            handler.Version = "0.0.0";
            await _window.CheckForUpdatesAsync(false);
            VerifyPortable(notifications.GetCurrentNotification() == null, "Older portable versions are not offered", checks);
            handler.StatusCode = HttpStatusCode.Forbidden;
            await _window.CheckForUpdatesAsync(false);
            VerifyPortable(notifications.GetCurrentNotification() == null, "Background rate-limit failures stay silent", checks);
            await _window.CheckForUpdatesAsync(true);
            VerifyPortable(notifications.GetCurrentNotification()?.Id == "app.update.status", "Manual check reports transport failure", checks);

            CheckPortablePaths(checks);
            CheckPortableOnnxFailures(checks, directory);
        }
        catch (Exception exception)
        {
            error = exception.ToString();
        }
        finally
        {
            File.WriteAllText(Path.Combine(directory, "smoke-result.json"), JsonSerializer.Serialize(
                new { Passed = error == null, Checks = checks, Error = error }, new JsonSerializerOptions { WriteIndented = true }));
            _window.Close();
        }
        return error == null;
    }

    private static void CheckPortablePaths(List<string> checks)
    {
        var previousDirectory = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = Path.GetTempPath();
            var options = FlowBloxOptions.GetOptionInstance();
            var path = options.GetOption(OptionsConstants.PathsLocalAppDataDir);
            VerifyPortable(!Path.IsPathRooted(path.PersistentValue)
                && path.Value == Path.Combine(AppContext.BaseDirectory, "userdata"), "Portable data ignores shell working directory and keeps movable defaults", checks);
            var relocated = new ApplicationStateService(Path.Combine(Path.GetTempPath(), "relocated-portable"), true);
            VerifyPortable(relocated.ResolveDataPath(path.PersistentValue) == relocated.UserDataDirectory,
                "The same saved relative preference follows a relocated package", checks);

            var previousValue = path.PersistentValue;
            try
            {
                path.PersistentValue = @"%TEMP%\FlowBloxPortableExternalData";
                var expectedRoot = Environment.ExpandEnvironmentVariables(path.PersistentValue);
                VerifyPortable(path.Value == expectedRoot,
                    "Explicit environment-variable paths remain outside the portable folder", checks);
                VerifyPortable(options.GetOption(OptionsConstants.PathsRuntimeLogDir).Value
                    == Path.Combine(expectedRoot, "logs", "runtime"),
                    "Nested path options expand environment variables before resolving the portable base", checks);
            }
            finally
            {
                path.PersistentValue = previousValue;
            }
        }
        finally
        {
            Environment.CurrentDirectory = previousDirectory;
        }
    }

    private static void CheckPortableOnnxFailures(List<string> checks, string directory)
    {
        var project = new FlowBloxProject { ProjectName = "Portable checks" };
        using var registryScope = FlowBlox.Core.Provider.FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        project.FlowBloxRegistry.RegisterFlowBlock(new FlowBlox.Core.Models.FlowBlocks.SequenceFlow.StartFlowBlock { Name = "Start" });
        project.Save(Path.Combine(directory, "synthetic-start.fbprj"));
        using var runtime = new FlowBloxRuntime(project);
        foreach (var culture in new[] { "de-DE", "en-US" })
        {
            var previousCulture = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                var expected = FlowBloxResourceUtil.GetLocalizedString("Portable_OnnxUnavailable", typeof(FlowBlox.Core.FlowBloxTexts));
                BaseFlowBlock[] blocks =
                [
                    new OnnxQAFlowBlock { ModelFolder = "" },
                    new OnnxGenAIFlowBlock { ModelFolder = "" },
                    new OnnxContextCompressionFlowBlock { ModelFolder = "" }
                ];
                foreach (var block in blocks)
                {
                    try
                    {
                        block.RuntimeStarted(runtime);
                        throw new InvalidOperationException("Portable ONNX initialization unexpectedly succeeded.");
                    }
                    catch (PlatformNotSupportedException exception)
                    {
                        VerifyPortable(exception.Message == expected, $"{block.GetType().Name} reports portable restriction before missing model ({culture})", checks);
                    }
                }
                var embedding = new OnnxTextEmbeddingProvider { ModelFolder = "" };
                embedding.RuntimeStarted(runtime);
                try
                {
                    embedding.GetProfile();
                    throw new InvalidOperationException("Portable ONNX embeddings unexpectedly succeeded.");
                }
                catch (PlatformNotSupportedException exception)
                {
                    VerifyPortable(exception.Message == expected, $"ONNX embeddings report the portable restriction ({culture})", checks);
                }
                finally
                {
                    embedding.RuntimeFinished(runtime);
                }
            }
            finally
            {
                CultureInfo.CurrentUICulture = previousCulture;
            }
        }
    }

    private static void VerifyPortable(bool condition, string name, List<string> checks)
    {
        if (!condition)
            throw new InvalidOperationException(name);
        checks.Add(name);
    }
}
