using System.Runtime.CompilerServices;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util;

namespace FlowBlox.Core.Models.FlowBlocks.AI;

internal static class FlowBloxRuntimeModelCoordinator
{
    private static readonly ConditionalWeakTable<BaseRuntime, FlowBloxRuntimeModelState> States = new();
    private static readonly StringComparer Paths = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    internal static IDisposable Enter(BaseRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        var state = GetState(runtime);
        return new FlowBloxRuntimeModelAccess(state.AllowMultipleModels ? null : state.Gate);
    }

    internal static IDisposable EnterCache(BaseRuntime runtime) => new FlowBloxRuntimeModelAccess(GetState(runtime).Gate);

    internal static void Prepare(BaseRuntime runtime, object owner, string folder)
    {
        var state = GetState(runtime);
        if (state.AllowMultipleModels)
            return;

        foreach (var model in state.Models.Where(model => !Matches(model, owner, folder)).ToArray())
        {
            // The caller holds the runtime access gate, including throughout every native inference.
            model.Evict();
            state.Models.Remove(model);
            runtime.Report($"Released previous ONNX model before switching model: {model.Folder}");
        }
    }

    internal static void Register(BaseRuntime runtime, object owner, string folder, Action evict)
    {
        var models = GetState(runtime).Models;
        if (!models.Any(model => Matches(model, owner, folder)))
            models.Add(new FlowBloxRuntimeModelRegistration { Owner = owner, Folder = folder, Evict = evict });
    }

    internal static void Unregister(BaseRuntime runtime, object owner, string folder)
    {
        GetState(runtime).Models.RemoveAll(model => Matches(model, owner, folder));
    }

    private static FlowBloxRuntimeModelState GetState(BaseRuntime runtime)
    {
        return States.GetValue(runtime, _ =>
        {
            var option = FlowBloxOptions.GetOptionInstance().GetOption("AI.Onnx.AllowMultipleLoadedModels")?.Value;
            return new FlowBloxRuntimeModelState(bool.TryParse(option, out var multiple) && multiple);
        });
    }

    private static bool Matches(FlowBloxRuntimeModelRegistration model, object owner, string folder) =>
        ReferenceEquals(model.Owner, owner) && Paths.Equals(model.Folder, folder);
}
