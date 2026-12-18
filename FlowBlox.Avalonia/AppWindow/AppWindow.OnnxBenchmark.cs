using System;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Commands;
using FlowBlox.AvaloniaDesktop.Interop.Wpf;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.AvaloniaDesktop.ViewModels;
using FlowBlox.AvaloniaDesktop.Views;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Services;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private const string OnnxBenchmarkNotificationId = "onnx.benchmark";
    private const string BenchmarkCompleted = "Completed";
    private const string BenchmarkSkipped = "Skipped";
    private readonly MenuEntry itmOnnxBenchmark = new();

    private void InitializeOnnxBenchmarkMenu()
    {
        if (!ApplicationStateService.Current.SupportsLocalOnnx)
            return;

        itmOnnxBenchmark.Text = OnnxBenchmarkWindow.Text("Title");
        var command = new AsyncActionCommand(ShowOnnxBenchmarkAsync);
        itmOnnxBenchmark.Click += (_, _) => command.Execute(null);
        mnItmMisc.DropDownItems.Insert(mnItmMisc.DropDownItems.IndexOf(itmOptions), itmOnnxBenchmark);
    }

    private void PublishOnnxBenchmarkNotification()
    {
        if (!ApplicationStateService.Current.SupportsLocalOnnx)
            return;

        var options = FlowBloxOptions.GetOptionInstance();
        var status = options.GetOption(OptionsConstants.AIOnnxProviderBenchmarkStatus)?.Value?.Trim();
        if (string.Equals(status, BenchmarkCompleted, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, BenchmarkSkipped, StringComparison.OrdinalIgnoreCase))
            return;

        _appNotificationService.Publish(new AppNotification
        {
            Id = OnnxBenchmarkNotificationId,
            Priority = AppNotificationPriority.Important,
            Message = OnnxBenchmarkWindow.Text("Notification"),
            UiActions =
            [
                new NotificationUiAction
                {
                    Id = "onnx.benchmark.open",
                    Text = OnnxBenchmarkWindow.Text("Open"),
                    Command = itmOnnxBenchmark
                },
                new NotificationUiAction
                {
                    Id = "onnx.benchmark.skip",
                    Text = OnnxBenchmarkWindow.Text("Skip"),
                    Command = new AsyncActionCommand(() =>
                    {
                        SaveOnnxBenchmarkState(BenchmarkSkipped);
                        return Task.CompletedTask;
                    })
                }
            ]
        });
    }

    private async Task ShowOnnxBenchmarkAsync()
    {
        if (IsProjectEditingReadOnly || _isReloadingFromProjectSpace)
            return;

        var benchmark = FlowBloxServiceLocator.Instance.GetService<OnnxProviderBenchmark>();
        var window = new OnnxBenchmarkWindow(benchmark);
        var apply = WpfDialogHost.ShowDialog(window, this);
        if (!window.BenchmarkCompleted)
            return;

        var provider = apply == true ? window.SelectedProvider : null;
        if (!SaveOnnxBenchmarkState(BenchmarkCompleted, provider) || !provider.HasValue)
            return;

        if (window.RestartRequested)
            await CloseApplicationControlledAsync(restart: true);
        else
            FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()?.ShowMessageBox(
                OnnxBenchmarkWindow.Text("Restart"),
                OnnxBenchmarkWindow.Text("Title"),
                FlowBloxMessageBoxTypes.Information);
    }

    private bool SaveOnnxBenchmarkState(string status, AiExecutionProviders? provider = null)
    {
        var options = FlowBloxOptions.GetOptionInstance();
        var providerOption = options.GetOption(OptionsConstants.AIOnnxProvider);
        var statusOption = options.GetOption(OptionsConstants.AIOnnxProviderBenchmarkStatus);
        var previousProvider = providerOption.PersistentValue;
        var previousStatus = statusOption.PersistentValue;

        if (provider.HasValue)
            providerOption.PersistentValue = provider.Value.ToString();
        statusOption.PersistentValue = status;

        try
        {
            options.Save(throwOnError: true);
        }
        catch (Exception exception)
        {
            providerOption.PersistentValue = previousProvider;
            statusOption.PersistentValue = previousStatus;
            FlowBloxLogManager.Instance.GetLogger().Warn("Could not save ONNX benchmark options.", exception);
            FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()?.ShowMessageBox(
                OnnxBenchmarkWindow.Text("SaveFailed"),
                OnnxBenchmarkWindow.Text("Title"),
                FlowBloxMessageBoxTypes.Error);
            return false;
        }

        _appNotificationService.Dismiss(OnnxBenchmarkNotificationId);
        return true;
    }
}
