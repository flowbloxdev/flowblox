# 018 - Avalonia-only desktop

The active desktop references native UICore. Its project and runtime configuration do not
reference WPF, WinForms or WindowsDesktop. The legacy WPF project remains available to
historical Windows comparison tests, including the guidance and test-definition screenshots.

The removed host code includes the WPF application and dispatcher, HWND panel hosting,
hosted-keyboard translation, WPF modality and the WPF property factory fallback. The graph
handles its routed Avalonia input. Native owned windows and the existing message service
provide dialog ownership. Registry state, guidance registration, field-selection arguments
and localization now resolve from native UICore.

Built-in component actions use the host's native dialog and file-picker services. The action
provider awaits Task-returning actions so async failures pass through the existing error handler.
Custom extensions can use `IComponentWindowService` to show an Avalonia window centered on the
workspace owner. The sample extension demonstrates this contract with the existing working-copy
transaction handler. WPF extensions must port their UI before using custom windows in this host.
Annotation-driven properties are available through the normal native editor.

## Verification

The Windows production runtime configuration lists `Microsoft.NETCore.App`, and the dependency
manifest includes native UICore without the WPF assembly. The desktop and sample extension build.
The Windows suites cover the graph, dock focus, surfaces, property editing, guidance, test definitions,
component and project assistants, tasks and the sample extension's owned window, Apply and Back.
Focus checks route pointer events to the measured Avalonia canvas and verify the resulting dock focus.

The current shell command format is retained. The planned versioned migration is deferred.
The active executable still targets Windows. Linux integrations and desktop acceptance remain open.
