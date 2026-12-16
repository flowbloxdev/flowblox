using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using System.Net.Http;
using System.Text.Json;
using Avalonia.Threading;
using FlowBlox.AvaloniaDesktop.Interop.Wpf;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.AvaloniaDesktop.ViewModels;
using FlowBlox.Core;
using FlowBlox.Core.Logging;
using SkiaSharp;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Views;
using Texts = FlowBlox.AvaloniaDesktop.Resources.FlowBloxMainUITexts;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private readonly MenuEntry _webStart = new(), _webStop = new(), _webRestart = new(), _webOpen = new(), _webAutostart = new();
    private readonly MenuEntry _speechConnect = new();
    private readonly DispatcherTimer _webStatusTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly HttpClient _speechAvailabilityClient = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(5)
    };
    private readonly SemaphoreSlim _speechAvailabilityGate = new(1, 1);
    private readonly CancellationTokenSource _webStatusStop = new();
    private bool _webOperation;
    private bool _webExitPending;
    private bool _webExitApproved;
    private string WebServerExecutable => File.Exists(Path.Combine(AppContext.BaseDirectory, "FlowBlox.WebServer.exe"))
        ? Path.Combine(AppContext.BaseDirectory, "FlowBlox.WebServer.exe")
        : Path.Combine(AppContext.BaseDirectory, "WebServer", "FlowBlox.WebServer.exe");
    private static string WebText(string key) => FlowBloxResourceUtil.GetLocalizedString("WebServer_" + key, typeof(Texts));

    private async Task<bool> ConfirmWebServerExitAsync()
    {
        if (!Core.Services.ApplicationStateService.Current.SupportsWebServer)
            return true;

        try
        {
            if (_webOperation)
                return false;

            if (!(FlowBloxOptions.GetOptionInstance()
                .GetOption(OptionsConstants.WebServerConfirmOnApplicationExit)?.GetValueBoolean() ?? true))
                return true;

            using var process = WebServerProcess.GetActiveProcess();
            if (process == null)
                return true;

            var messages = FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>();
            var menuPath = mnItmMisc.Text.Replace("&", "") + " > " + WebText("Menu") + " > " + WebText("Stop");
            var result = messages.ShowMessageBox(
                string.Format(WebText("ExitMessage"), menuPath),
                WebText("ExitTitle"),
                WebText("ExitKeepRunning"),
                WebText("ExitStop"),
                FlowBloxMessageBoxDialogResult.Yes);

            if (result == FlowBloxMessageBoxDialogResult.No)
            {
                _webOperation = true;
                RefreshWebServerStatus();
                try
                {
                    await Task.Run(WebServerProcess.Stop);
                }
                finally
                {
                    _webOperation = false;
                    RefreshWebServerStatus();
                }
            }

            return true;
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to confirm web server state on application exit.", exception);
            FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()?.ShowMessageBox(
                WebText("Error") + Environment.NewLine + exception.Message,
                WebText("Menu"),
                FlowBloxMessageBoxTypes.Error);
            return false;
        }
    }

    private void InitializeWebServerMenu()
    {
        if (!Core.Services.ApplicationStateService.Current.SupportsWebServer)
            return;

        var menu = new MenuEntry
        {
            Text = WebText("Menu"),
            Icon = CreateMenuSvgIcon(FlowBloxIcons.server_network, new SKColor(0x71, 0xC9, 0xEE))
        };
        var configuration = new MenuEntry { Text = WebText("Configuration") };
        _webStart.Text = WebText("Start"); _webStop.Text = WebText("Stop"); _webRestart.Text = WebText("Restart");
        _webOpen.Text = WebText("Open"); _webAutostart.Text = WebText("Autostart");
        _webOpen.Icon = CreateMenuSvgIcon(FlowBloxIcons.view_dashboard_outline, new SKColor(0x71, 0xC9, 0xEE));
        _webStart.Icon = CreateMenuSvgIcon(FlowBloxIcons.play, new SKColor(0x81, 0xC7, 0x84));
        _webStop.Icon = CreateMenuSvgIcon(FlowBloxIcons.stop, new SKColor(0xE9, 0x90, 0x89));
        _webRestart.Icon = CreateMenuSvgIcon(FlowBloxIcons.restart, new SKColor(0xE8, 0xBD, 0x6B));
        configuration.Icon = CreateMenuSvgIcon(FlowBloxIcons.cog_outline, new SKColor(0x69, 0xCB, 0xC4));
        _webAutostart.Icon = CreateMenuSvgIcon(FlowBloxIcons.power_settings, new SKColor(0xA8, 0xB6, 0xC5));

        _webStart.Click += async (_, _) => await ControlWebServerAsync("start");
        _webStop.Click += async (_, _) => await ControlWebServerAsync("stop");
        _webRestart.Click += async (_, _) => await ControlWebServerAsync("restart");
        _webOpen.Click += (_, _) => OpenWebServer();
        _webAutostart.Click += (_, _) =>
        {
            try { WebServerAutostart.SetEnabled(WebServerExecutable, !WebServerAutostart.Enabled); RefreshWebServerStatus(); }
            catch (Exception exception) { ShowWebServerError(exception); }
        };
        configuration.Click += (_, _) => ConfigureWebServer();
        foreach (var entry in new[] { _webOpen, _webStart, _webStop, _webRestart, configuration, _webAutostart }) menu.DropDownItems.Add(entry);
        mnItmMisc.DropDownItems.Insert(mnItmMisc.DropDownItems.Count - 1, menu);
        _speechConnect.Text = WebText("SpeechConnect");
        _speechConnect.Icon = CreateMenuSvgIcon(FlowBloxIcons.account_cog, new SKColor(0x71, 0xC9, 0xEE));
        _speechConnect.Enabled = false;
        _speechConnect.Click += async (_, _) =>
        {
            if (!await RefreshSpeechAvailabilityAsync(forceRefresh: true))
                return;

            try { WebServerNavigation.Open("/integrations"); }
            catch (Exception exception) { ShowWebServerError(exception); }
        };
        _webStatusTimer.Tick += (_, _) => RefreshWebServerStatus();
        Closed += (_, _) =>
        {
            _webStatusTimer.Stop();
            _webStatusStop.Cancel();
            _speechAvailabilityClient.Dispose();
        };
        _webStatusTimer.Start();
        RefreshWebServerStatus();
    }

    private void RefreshWebServerStatus()
    {
        using var process = WebServerProcess.GetActiveProcess();
        var running = process != null;
        if (!running || _webOperation)
            SetSpeechConnectAvailability(false);
        else
            _ = RefreshSpeechAvailabilityAsync();
        _webStart.Enabled = !_webOperation && !running;
        _webStop.Enabled = _webRestart.Enabled = _webOpen.Enabled = !_webOperation && running;
        _webAutostart.IsChecked = WebServerAutostart.Enabled;
    }

    private void SetSpeechConnectAvailability(bool available)
    {
        _speechConnect.Enabled = available;
        if (available)
        {
            if (!mnItmMisc.DropDownItems.Contains(_speechConnect))
                mnItmMisc.DropDownItems.Insert(mnItmMisc.DropDownItems.Count - 1, _speechConnect);
        }
        else
        {
            mnItmMisc.DropDownItems.Remove(_speechConnect);
        }
    }

    private async Task<bool> RefreshSpeechAvailabilityAsync(bool forceRefresh = false)
    {
        var acquired = false;
        try
        {
            var token = _webStatusStop.Token;
            if (forceRefresh)
            {
                await _speechAvailabilityGate.WaitAsync(token);
                acquired = true;
            }
            else
            {
                acquired = await _speechAvailabilityGate.WaitAsync(0, token);
                if (!acquired)
                    return _speechConnect.Enabled;
            }

            using var process = WebServerProcess.GetActiveProcess();
            if (process == null || _webOperation)
            {
                SetSpeechConnectAvailability(false);
                return false;
            }

            var configuration = WebServerConfigurationStore.Load();
            var address = configuration.BindAddress is "0.0.0.0" or "::" ? "localhost" : configuration.BindAddress;
            var uri = new UriBuilder(
                string.IsNullOrEmpty(configuration.CertificateFile) ? "http" : "https",
                address,
                configuration.Port,
                "/api/speech/available")
            {
                Query = forceRefresh ? "refresh=true" : string.Empty
            };
            using var response = await _speechAvailabilityClient.GetAsync(uri.Uri, token);
            var available = response.IsSuccessStatusCode && JsonSerializer.Deserialize<bool>(await response.Content.ReadAsStringAsync(token));
            using var current = WebServerProcess.GetActiveProcess();
            available = available && !_webOperation && !_webStatusStop.IsCancellationRequested && current?.Id == process.Id;
            SetSpeechConnectAvailability(available);
            return available;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException or IOException or ObjectDisposedException)
        {
            SetSpeechConnectAvailability(false);
            return false;
        }
        finally
        {
            if (acquired)
                _speechAvailabilityGate.Release();
        }
    }

    private async Task ControlWebServerAsync(string action)
    {
        _webOperation = true; RefreshWebServerStatus();
        try
        {
            await Task.Run(async () =>
            {
                if (action is "stop" or "restart") WebServerProcess.Stop();
                if (action is "start" or "restart")
                {
                    WebServerProcess.Start(WebServerExecutable);
                    for (var attempt = 0; attempt < 30; attempt++)
                    {
                        await Task.Delay(200);
                        using var process = WebServerProcess.GetActiveProcess();
                        if (process != null) return;
                    }
                    throw new InvalidOperationException(WebText("StartFailed"));
                }
            });
        }
        catch (Exception exception) { ShowWebServerError(exception); }
        finally { _webOperation = false; RefreshWebServerStatus(); }
    }

    private void ConfigureWebServer()
    {
        try
        {
            var configuration = WebServerConfigurationStore.Load();
            var window = new PropertyWindow(new PropertyWindowArgs(configuration, readOnly: false, canSave: true, detached: true))
            { Title = WebText("Configuration"), Width = 880, Height = 720 };
            WpfDialogHost.ShowDialog(window, this);
            if (window.DialogResult != true) return;
            WebServerConfigurationStore.Save(configuration);
            DesktopDialogs.Messages.Show(WebText("Saved"), WebText("Menu"), MessageBoxButtons.Ok, MessageBoxIcon.Information);
        }
        catch (Exception exception) { ShowWebServerError(exception); }
    }

    private void OpenWebServer()
    {
        try
        {
            var configuration = WebServerConfigurationStore.Load();
            var address = configuration.BindAddress is "0.0.0.0" or "::" ? "localhost" : configuration.BindAddress;
            if (address.Contains(':')) address = "[" + address + "]";
            var scheme = string.IsNullOrWhiteSpace(configuration.CertificateFile) ? "http" : "https";
            Process.Start(new ProcessStartInfo($"{scheme}://{address}:{configuration.Port}/") { UseShellExecute = true });
        }
        catch (Exception exception) { ShowWebServerError(exception); }
    }

    private static void ShowWebServerError(Exception exception)
    {
        FlowBloxLogManager.Instance.GetLogger().Error("Web server desktop operation failed.", exception);
        DesktopDialogs.Messages.Show(WebText("Error") + Environment.NewLine + exception.Message, WebText("Menu"), MessageBoxButtons.Ok, MessageBoxIcon.Error);
    }
}
