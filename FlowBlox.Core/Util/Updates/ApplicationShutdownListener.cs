using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using FlowBlox.Core.Logging;

namespace FlowBlox.Core.Util.Updates;

/// <summary>
/// Accepts cooperative shutdown requests from the same account or an elevated Windows administrator.
/// </summary>
public sealed class ApplicationShutdownListener : IDisposable
{
    private readonly NamedPipeServerStream _pipe;
    private readonly CancellationTokenSource _stop = new();
    private readonly Action _shutdown;

    public ApplicationShutdownListener(Action shutdown)
    {
        _shutdown = shutdown;
        if (OperatingSystem.IsWindows())
        {
            using var identity = WindowsIdentity.GetCurrent();
            var security = new PipeSecurity();
            security.SetAccessRuleProtection(true, false);
            security.SetOwner(identity.User!);
            security.AddAccessRule(new PipeAccessRule(identity.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new PipeAccessRule(
                new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                PipeAccessRights.FullControl,
                AccessControlType.Allow));
            _pipe = NamedPipeServerStreamAcl.Create(
                GetPipeName(Environment.ProcessId),
                PipeDirection.InOut,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous,
                0,
                0,
                security);
        }
        else
        {
            _pipe = new NamedPipeServerStream(
                GetPipeName(Environment.ProcessId),
                PipeDirection.InOut,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        }
        _ = ListenAsync();
    }

    public static async Task RequestAsync(int processId, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        using var pipe = new NamedPipeClientStream(".", GetPipeName(processId), PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(timeout.Token).ConfigureAwait(false);
        using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        using var reader = new StreamReader(pipe, leaveOpen: true);
        await writer.WriteLineAsync("shutdown".AsMemory(), timeout.Token).ConfigureAwait(false);
        var response = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
        if (response != "accepted")
            throw new InvalidOperationException("The process did not accept the shutdown request.");
    }

    public void Dispose()
    {
        _stop.Cancel();
        _pipe.Dispose();
    }

    private static string GetPipeName(int processId)
    {
        return "FlowBlox.Shutdown." + processId;
    }

    private async Task ListenAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                await _pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                requestTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                using var reader = new StreamReader(_pipe, leaveOpen: true);
                using var writer = new StreamWriter(_pipe, leaveOpen: true) { AutoFlush = true };
                try
                {
                    var command = await reader.ReadLineAsync(requestTimeout.Token).ConfigureAwait(false);
                    if (command == "shutdown")
                    {
                        await writer.WriteLineAsync("accepted".AsMemory(), requestTimeout.Token).ConfigureAwait(false);
                        _shutdown();
                    }
                }
                catch (Exception ex) when (ex is IOException or OperationCanceledException)
                {
                    if (_stop.IsCancellationRequested)
                        return;
                }
                finally
                {
                    if (!_stop.IsCancellationRequested && _pipe.IsConnected)
                        _pipe.Disconnect();
                }
            }
        }
        catch (Exception ex) when (_stop.IsCancellationRequested && ex is OperationCanceledException or ObjectDisposedException or IOException)
        {
        }
        catch (Exception ex)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Application shutdown listener failed.", ex);
        }
    }
}
