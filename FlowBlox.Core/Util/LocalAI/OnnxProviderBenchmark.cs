using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Runner.Serialization;
using FlowBlox.Core.Util.DistributedData;
using FlowBlox.Core.Util.Updates;

namespace FlowBlox.Core.Util.LocalAI;

public sealed class OnnxProviderBenchmark(IOnnxHardwareProbe hardware)
{
    private static readonly TimeSpan ProviderTimeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ShutdownGracePeriod = TimeSpan.FromSeconds(5);

    public IReadOnlyList<AiExecutionProviders> GetCandidates()
    {
        var candidates = new List<AiExecutionProviders> { AiExecutionProviders.CPU };
        AddCandidate(candidates, AiExecutionProviders.CUDA, hardware.SupportsCuda);
        AddCandidate(candidates, AiExecutionProviders.OpenVINO, hardware.SupportsOpenVino);
        AddCandidate(candidates, AiExecutionProviders.DirectML, hardware.SupportsDirectMl);
        return candidates;
    }

    private static void AddCandidate(List<AiExecutionProviders> candidates, AiExecutionProviders provider, Func<bool> probe)
    {
        var providerFolder = FlowBloxOnnxNativeLoaderBase.GetProviderFolder(provider);
        var nativeLibrary = OperatingSystem.IsWindows() ? "onnxruntime.dll" : "libonnxruntime.so";
        if (!new[] { "onnxruntimes", "onnxruntimesgenai" }.All(package =>
                File.Exists(Path.Combine(AppContext.BaseDirectory, "data", package, providerFolder,
                    RuntimeInformation.RuntimeIdentifier, nativeLibrary))))
            return;

        try
        {
            if (probe())
                candidates.Add(provider);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn($"Could not check hardware support for {provider}.", exception);
        }
    }

    public async Task<OnnxProviderBenchmarkResult> RunAsync(AiExecutionProviders provider, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProviderTimeout);
        DirectoryInfo? directory = null;
        try
        {
            timeout.Token.ThrowIfCancellationRequested();
            OnnxAvailability.EnsureAvailable();
            directory = Directory.CreateTempSubdirectory("FlowBlox-OnnxBenchmark-");
            var project = DistributedDataCatalog.ResolvePath(DistributedDataCatalog.UtilityProjectType, "OnnxBenchmark.fbprj")
                ?? throw new FileNotFoundException("The bundled ONNX benchmark flow is missing.");
            var dataDirectory = Path.GetDirectoryName(Path.GetDirectoryName(project))!;
            var requestFile = Path.Combine(directory.FullName, "request.json");
            var responseFile = Path.Combine(directory.FullName, "response.json");
            RunnerJson.WriteFile(requestFile, new RunnerRequest
            {
                ProjectFile = project,
                UserFields = { ["BenchmarkModels"] = Path.Combine(dataDirectory, "onnx_benchmark") },
                AbortOnWarning = false,
                EnableAppNotifications = false,
                OptionOverrides =
                {
                    [OptionsConstants.AIOnnxProvider] = provider.ToString(),
                    [OptionsConstants.PathsInputDir] = directory.FullName,
                    [OptionsConstants.PathsOutputDir] = directory.FullName,
                    [OptionsConstants.PathsRuntimeLogDir] = directory.FullName,
                    [OptionsConstants.PathsOpenVinoCacheDir] = Path.Combine(directory.FullName, "cache")
                }
            });

            var command = RunnerHostResolver.Resolve();
            timeout.Token.ThrowIfCancellationRequested();
            using var process = Process.Start(new ProcessStartInfo(command.FileName, command.BuildArguments(requestFile, responseFile))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = AppContext.BaseDirectory
            }) ?? throw new InvalidOperationException("Runner Host could not be started.");
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await StopRunnerAsync(process).ConfigureAwait(false);
                throw;
            }

            timeout.Token.ThrowIfCancellationRequested();
            if (!File.Exists(responseFile))
                throw new InvalidOperationException($"Runner Host exited with code 0x{process.ExitCode:X8} without a response.");

            var response = RunnerJson.ReadFile<RunnerResponse>(responseFile);
            if (response == null)
                throw new InvalidDataException("Runner Host returned an empty response.");

            if (!response.Success || !string.IsNullOrWhiteSpace(response.AbortException) ||
                !string.IsNullOrWhiteSpace(response.Exception))
                return CreateFailedResult(provider, response);

            if (!response.Outputs.TryGetValue("Benchmark", out var datasets) ||
                datasets.Count != 1 || !HasText(datasets[0], "Classification") || !HasText(datasets[0], "Generation"))
                throw new InvalidOperationException("The benchmark did not return both classification and generation results.");

            return new OnnxProviderBenchmarkResult
            {
                Provider = provider,
                ClassificationElapsed = ReadElapsed(datasets[0], "ClassificationSeconds"),
                GenerationElapsed = ReadElapsed(datasets[0], "GenerationSeconds")
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new OnnxProviderBenchmarkResult { Provider = provider, TimedOut = true };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn($"ONNX benchmark for {provider} failed.", exception);
            return new OnnxProviderBenchmarkResult
            {
                Provider = provider,
                Error = exception.Message,
                ErrorDetails = exception.ToString()
            };
        }
        finally
        {
            try
            {
                directory?.Delete(recursive: true);
            }
            catch (IOException exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn("Could not remove ONNX benchmark files.", exception);
            }
            catch (UnauthorizedAccessException exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn("Could not remove ONNX benchmark files.", exception);
            }
        }
    }

    private static OnnxProviderBenchmarkResult CreateFailedResult(AiExecutionProviders provider, RunnerResponse response)
    {
        var error = new[] { response.AbortMessage, response.ErrorMessage }
            .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
            ?? "Runner Host did not complete the benchmark successfully.";
        var diagnostics = new (string Label, string? Value)[]
        {
            (nameof(response.AbortMessage), response.AbortMessage),
            (nameof(response.ErrorMessage), response.ErrorMessage),
            (nameof(response.AbortException), response.AbortException),
            (nameof(response.Exception), response.Exception)
        };
        var details = string.Join(Environment.NewLine + Environment.NewLine, diagnostics
            .Where(item => !string.IsNullOrWhiteSpace(item.Value))
            .Select(item => $"{item.Label}{Environment.NewLine}{item.Value}"));
        FlowBloxLogManager.Instance.GetLogger().Warn($"ONNX benchmark for {provider} failed. {error}");
        return new OnnxProviderBenchmarkResult
        {
            Provider = provider,
            Error = error,
            ErrorDetails = string.IsNullOrWhiteSpace(details) ? error : details
        };
    }

    private static async Task StopRunnerAsync(Process process)
    {
        if (process.HasExited)
            return;

        try
        {
            await ApplicationShutdownListener.RequestAsync(process.Id).ConfigureAwait(false);
            await process.WaitForExitAsync().WaitAsync(ShutdownGracePeriod).ConfigureAwait(false);
            return;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                                          OperationCanceledException or TimeoutException or InvalidOperationException)
        {
            if (process.HasExited)
                return;

            FlowBloxLogManager.Instance.GetLogger().Warn("The ONNX benchmark runner did not shut down cooperatively.", exception);
        }

        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) when (process.HasExited)
        {
        }

        await process.WaitForExitAsync().ConfigureAwait(false);
    }

    private static bool HasText(ProjectOutputDatasetDto dataset, string key) =>
        dataset.Values.TryGetValue(key, out var value) &&
        value is JsonElement element && element.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(element.GetString());

    private static TimeSpan ReadElapsed(ProjectOutputDatasetDto dataset, string key)
    {
        if (dataset.Values.TryGetValue(key, out var value) && value is JsonElement element &&
            element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var seconds) &&
            double.IsFinite(seconds) && seconds > 0)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        throw new InvalidDataException($"The benchmark returned no valid timing for '{key}'.");
    }
}
