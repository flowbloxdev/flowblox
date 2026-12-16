# Execution environment prerequisites and Quick Starts

This mechanism covers dependencies of the execution environment: installed programs,
WebDrivers, native runtime libraries and model files. It does not cover missing API
keys, provider references, blank properties or invalid FlowBlox configuration.
Use standard annotation validation for configuration consistency. Defensive execution
checks retain their ordinary exception or notification; do not wrap them in
`ExecutionEnvironmentPrerequisiteException` or manually invoke annotation validators.
Resolve required configuration before entering an environment-initialization catch.

Missing installations are execution errors. Keep the existing lifecycle of each component:
ONNX initializes in `RuntimeStarted`; browser sessions and media processes are created when their blocks/providers execute.
Checks must use the resolved values at that point. Flow-generated paths are not evaluated by a separate startup scan.
Existing media output can still be reused without starting or requiring FFmpeg.

## Global ONNX execution provider

ONNX GenAI, extractive QA and local embeddings read `AI.Onnx.Provider` through
`OnnxExecutionProviderSettings`. Their provider property is displayed read-only and is not serialized.
Legacy block values and provider field selections cannot override the application setting. Invalid option values
resolve to `Default` (CPU), including when expanded in an input-file command.

The desktop initializes the provider once through its options registration and persists
`AI.Onnx.ProviderInitialized`. On Windows and Linux it selects CUDA when the CUDA driver and required
runtime libraries are usable, and otherwise CPU. DirectML is never selected automatically.
Existing saved selections remain unchanged; DirectML and OpenVINO remain explicit manual choices.
Native provider changes require an application restart.

Local AI setup creates no provider input. Model commands pass `--provider "$Options::AI.Onnx.Provider"`
directly; GenAI model bootstraps cache separate CPU/GPU packages under the configured global model root.
Each project uses a stable directory link to its selected central package; the link contains no copied weights.
Projects reuse the same download, and changing the global provider repoints the link to the matching cached variant.
Other cached variants remain available for reuse.
QA uses portable ONNX weights. Embedding provisioning passes the same global option through
`download_embedding_model.py --provider "$Options::AI.Onnx.Provider" --output-directory "<model folder>"`.
The stable embedding folder retains `onnx/model_quint8_avx2.onnx` for CPU and `onnx/model.onnx` (FP32)
for CUDA, DirectML and OpenVINO. GPU sessions never fall back to the bundled AVX2 export; a missing compatible
export is a setup failure. Custom portable `model.onnx` packages remain supported. The distributed bootstrap
verifies files from its pinned revision before reusing them and replaces a file only after a successful,
checksum-verified download. Switching variants retains the other file and changes the embedding profile,
so stored vectors from the previous variant are not used to answer new queries.
The optional legacy `download_large_cuda_genai_model.py` is CUDA-only and accepts no `--provider`;
use it only with an explicitly chosen global CUDA configuration. Assistant setup instructions must never
set `AiExecutionProvider` or introduce a project provider input.

## Extension API

Extensions can connect a prerequisite failure to their own
popup-provider target type:

```csharp
var executable = ExecutionEnvironmentPrerequisites.RequireExecutable<MyTool>(
    "my-tool",
    this.Resolve(owner => owner.ExecutablePath));
```

The helper returns the located executable or throws `ExecutionEnvironmentPrerequisiteException`. It checks an explicit path, the current
directory, the application directory and `PATH`; an optional additional search directory can be supplied. It never downloads
or executes programs while checking their presence. Errors starting an installed program still need to be handled at the call site.

For another installation or initialization failure, wrap the cause with the same open metadata:

```csharp
throw new ExecutionEnvironmentPrerequisiteException(
    "my-tool",
    typeof(MyTool),
    configuredPath,
    exception);
```

Declare `DisplayAttribute` on `MyTool` as usual. That type's display name identifies the matching Help menu entry and appears
in the detailed error message. There is no prerequisite registration in Core and no dependency on UI assemblies.

## Automatic FlowBlock validation

Override the documented hook on `FlowBloxComponent`; the shared execution boundary calls it automatically
for the FlowBlock and its associated ManagedObjects, including shared references and cycles, once per component.
Do not call it manually inside an `Invoke` delegate. Activation conditions and required fields are checked first;
the parent context is assigned before the hook runs. Read selected field values through `Resolve` in the hook;
the configuration object itself retains its literals. Deferred iteration-context blocks
are checked only when their accumulated invocation actually executes, not for each incoming row.

```csharp
public override void ValidateExecutionEnvironmentPrerequisites()
{
    base.ValidateExecutionEnvironmentPrerequisites();
    ExecutionEnvironmentPrerequisites.RequireExecutable<MyTool>(
        "my-tool",
        this.Resolve(owner => owner.ExecutablePath));
}
```

The default hook has no prerequisites. A thrown `ExecutionEnvironmentPrerequisiteException` skips the executor, emits the compact
English `SetupRequired` error and completes the normal result/continuation contract. Other exceptions retain the existing
unexpected-error handling. API keys and required provider associations remain ordinary configuration validation;
a simple Quick Start does not require any prerequisite exception or hook.

Override the failure hook only when the block needs its own scoped notification or failure-result payload:

```csharp
protected override void OnExecutionEnvironmentPrerequisiteFailure(
    BaseRuntime runtime,
    ExecutionEnvironmentPrerequisiteException exception)
{
    CreateNotification(runtime, MyNotifications.SetupRequired, exception);
    GenerateResult(runtime);
}

public enum MyNotifications
{
    [FlowBloxNotification(NotificationType = NotificationType.Error)]
    [Display(Name = "Setup required")]
    SetupRequired
}
```

Notification enums and their display names remain compact English text without localization. `CreateNotification` always
uses the enum's `GetDisplayName()` for the node message and `NotifyWarning`/`NotifyError`; there is no message-override overload.
The exception's `Message` contains the full localized installation/configuration guidance;
pass the exception through so logs, error details and aborted Runner results retain it. The Runner's existing abort settings
and per-notification severity overrides still apply.

Managed-object media providers inherit this same hook. FlowBlock execution evaluates the associated components before
its executor; direct `DownloadAsync` callers use the same evaluator at the provider boundary before `DownloadCoreAsync`.
There are no manual prerequisite calls inside the block's executor or the provider's download implementation.

The boundary checks for reusable FFmpeg output first, preserving reuse without installed binaries. Conditional components
can override `GetExecutionEnvironmentPrerequisiteComponents()` to omit dependencies that the current operation does not use.
The default uses `GetAssociatedManagedObjects()`; evaluation uses a fresh graph for each invocation, with reference
identity de-duplication. ONNX initialization remains in `RuntimeStarted`; browser creation remains lazy at execution time.

## Automatic setup guidance after execution failures

When a runtime reports an `ExecutionEnvironmentPrerequisiteException`, including wrapped and aggregate exceptions,
`BaseRuntime.ExecutionEnvironmentPrerequisiteFailed` carries the target type and assembly names as structured metadata.
The desktop host resolves these names against registered Quick Start providers and asks on the UI thread whether to open
the existing setup guide. The localized Yes/No question uses the shared message-box service and names the affected component.
Only Yes opens the guide; declining leaves execution status and diagnostics unchanged.
No component instance is created. Completed onboarding does not suppress this setup guidance.
Each provider is offered only once per execution, including when declined; questions and guides are queued rather than stacked.

Separate runners include `ExecutionEnvironmentPrerequisiteFailures` in `RunnerResponse`, independently of warning/error abort settings.
The desktop launcher offers the matching guide when it receives a completed response, including runs started from the project
execution dialog. `ExecuteProjectFlowBlock` forwards child-runner failures to the parent runtime, so nested executions also
reach the same UI handler. A standalone CLI/headless runner returns the metadata and full diagnostics without opening a window.
Old responses without this field remain readable. Unknown or unavailable providers do not trigger arbitrary assembly loading.

## Automatic Help menu

Register the existing popup provider as `IComponentPopupProvider`. Providers derived from `ComponentPopupProviderBase<TTarget>`
with `PopupEvent = QuickStartEvent.Open` appear automatically under Help → Quick Starts. No AppWindow changes or target instance creation are needed.
The title defaults to the target's display name, with the provider window title as a fallback for targets without `DisplayAttribute`.

Manual opening always works, even after onboarding has been completed, and does not change the automatic onboarding-completed option.
Providers with instance-specific instructions can override `CreateQuickStartItems()` to supply target-independent guidance,
or opt out of the menu with `IsQuickStart = false`. The default calls `CreateItems(default)`; generic instructions must not depend
on a configured target instance. A provider implementing the interface directly supplies `IsQuickStart`, `QuickStartTitle`,
`CreateQuickStart()` and `CreateDefinition(target)`; the service handles rendering and visibility.

## Built-in checks

- yt-dlp validates its executable, FFmpeg/FFprobe and an explicitly configured Deno path before starting discovery.
- With no explicit Deno path, yt-dlp remains responsible for runtime/source detection. Its JavaScript-runtime failure diagnostics
  are converted into a setup failure, including for redirects and extractors not recognizable from the original URL.
- FFmpeg validates its binaries before processing, after checking whether an existing output can be reused.
- Browser construction failures include guidance for browser, WebDriver and browser-settings installation/configuration.
- ONNX keeps its existing eager native-runtime/model initialization and cleanup; failures now include the matching Quick Start.

Requirements are checked when used, and do not become global requirements for unrelated blocks or providers.

## Shared Quick Start service and assistant debugging

`IQuickStartService` in Core is the single UI-independent entry point. `Get(Type)` returns the complete localized
`QuickStartDefinition`: target type, title/display name, ordered `QuickStartStep` entries with Markdown instructions
and optional PNG bytes, default `DisplayMode` (`OnFirstUse` or `OnDemand`), and current user `Metadata.Visible`.
`Get(typeName, assemblyName)` matches runner metadata against registered providers without loading assemblies.
`GetTargetTypes()` lists available guides. `UpdateMetadata(type, new QuickStartMetadata { Visible = false })` disables
future automatic opening; `Visible = true` enables it again. Content retrieval never updates visibility.

`QuickStartService` implements only `IQuickStartService`; it has no window, dispatcher or dialog dependencies.
Instance guidance uses `Get(target, QuickStartEvent.Open)` or `QuickStartEvent.ValidationFailed`.
`GetForAutomaticDisplay(target, event)` evaluates default policy and saved visibility before generating content.
`UpdateMetadata(target, event, metadata)` updates the matching instance/event provider; type-based updates target generic guides.

The desktop has a separate `QuickStartViewService : IQuickStartViewService`, which receives `IQuickStartService` through DI.
The two interfaces are independent. The view service only creates/displays windows, reports completion through
`UpdateMetadata`, and forwards prerequisite guidance to the specialized `ExecutionEnvironmentPrerequisiteQuickStartService`.
It neither resolves providers nor reads/writes options. ViewModels and UI actions use the view service for presentation;
Help uses the content service for its entries and the view service to create windows. Assistant tools use only the content service.
Both services are registered as separate singletons. Providers only supply content and default policy.
`CreateDefinition(target)` handles instance guidance; `CreateQuickStart()` supplies target-independent content without
constructing a component or window.

Extension libraries register `IComponentPopupProvider` through DI as before. Derive from
`ComponentPopupProviderBase<TTarget>` and return Core `QuickStartStep` objects from `CreateItems`; images are PNG bytes
rather than WPF image sources. Override `DisplayMode` for on-demand guidance. `OptionKey` is internal provider metadata:
only the service maps `Metadata.Visible` to the existing per-user completion options. Existing completion flags remain
compatible. A hidden guide is still available explicitly from Help/UI actions and after prerequisite failures.
Completing an onboarding/forced popup hides future automatic opening; Help and prerequisite windows leave visibility unchanged.

`RunProjectDebugTest` returns `executionEnvironmentPrerequisiteFailures` even when the runner reports success alongside
setup notifications. Each entry retains the component, type, assembly, location and diagnostic message, and adds matching
Quick Start title/steps obtained from the same service. Image bytes stay out of tool responses. The assistant uses these
instructions and links to explain setup directly in chat and waits for setup before repeating a debug run. Unknown or broken
extension guides retain the underlying failure diagnostics. Transcript HTTP/HTTPS links are clickable using the shared renderer.

## ONNX model residency

`AI.Onnx.AllowMultipleLoadedModels` defaults to `false`. Within each runtime, the shared model cache
reuses the current model and disposes it before loading a different model. GenAI, question answering,
text embeddings and local evidence compression participate in this policy. Active inference holds an
access scope, so another model waits until that inference finishes before replacing it. Blocks refresh
their cached reference when invoked again after eviction. Separate runtimes retain independent caches.

`ExecuteProjectFlowBlock` creates a private named pipe for each child RunnerHost invocation. Before a
child loads a new model with the single-model policy enabled, it sends its process ID and model folder
to its parent. The parent releases models in the calling runtime under the same inference gate and
forwards the request to its own parent. Loading waits for acknowledgement from the entire ancestor
chain. Each receiver respects its runtime's multiple-model option and logs any released model in the
runtime log. Cached model reuse does not send another request.

The channel checks the immediate child's process ID and restricts access to the same user. Channels
are disposed when the child exits; unrelated runtimes, sibling processes and independent execution
trees receive no requests. No broadcast, polling directory or persistent coordination files are used.
Coordination has a 30-second timeout and honors cancellation. A failed acknowledgement prevents that
model load instead of silently exceeding the residency policy.

Enable the option on machines with enough memory to retain multiple models and allow their inference
to overlap. The option is captured when the runtime first accesses its model cache; changes apply to
new runtimes. Native providers can retain allocator memory temporarily after model disposal, so this
policy limits loaded model instances rather than enforcing a fixed process-memory limit.

GenAI traces report prompt tokens, prefill duration, generation progress and output-limit completion.
No artificial token delay is applied. These measurements distinguish prompt-processing cost from
generation cost without imposing a provider-specific utilization target.
