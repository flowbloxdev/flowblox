# 017 - Source-tree handoff

The project graph on `linux-port` now builds the native library from
`FlowBlox.UICore/FlowBlox.UICore.csproj`. WPF and WinForms live at `legacy/FlowBlox.UICore`
and `legacy/FlowBlox`. The temporary Shared project is folded into native UICore.
Legacy WPF references that library for its common model. Its project file is
`FlowBlox.UICore.Wpf.csproj` so the solution can load both projects. The assembly names stay distinct
for the reference tests that load both projects. The active host now references native UICore alone.

## Source mapping

| Original source | Native continuation |
| --- | --- |
| `FlowBlox.UICore/Views/PropertyWindow.xaml` | `FlowBlox.UICore/Views/PropertyWindow.axaml` |
| `FlowBlox.UICore/Views/PropertyWindowFooter.xaml` | `FlowBlox.UICore/Views/PropertyCommitButton.cs` and the footer in `PropertyWindow.axaml` |
| `FlowBlox.UICore/Views/ProjectPanelWpfControl.xaml` | Native graph, toolbar and panel controls under `FlowBlox.UICore/Views` |
| `FlowBlox.UICore/Resolver/PropertyControlResolver.cs` | `FlowBlox.UICore/Resolver/PropertyControlResolver.cs` with native editor descriptors |
| `FlowBlox.UICore/PopUp/Views/ComponentPopupWindow.xaml` | `FlowBlox.UICore/PopUp/Views/ComponentPopupWindow.axaml` |

The linked model files keep their original paths where possible. Eight native adapters have a
`Native` filename prefix where they share the model's original filename. The resource aliases
preserve the existing manifest names and German satellites, even though the resources now compile
into the native assembly. XAML references that named the Shared assembly now use the native assembly.

Git recognized 524 renames in the first staged preview against the original port base. Rewritten
XAML can appear as an addition beside a WPF rename into `legacy`, even for equivalent views.
Use the source mapping when reviewing those pairs. The current `main` commits will be integrated
in a separate step.

## Windows verification

The desktop routes for Toolbox, notification settings, Web Server settings and hosted TestDefinition
now open native windows. PropertyWindow splits explanations at the continuation marker and opens the
complete text in the existing read-only content window. Enter uses the selected Save action.

The desktop solution's integration test project builds from the new layout. The first Windows run
passed property dialogs (38), guidance (10), component assistant (8), properties (90), test definition
(9), execution (8), tasks (9), Project Panel (41) and WPF property compatibility (20).
A follow-up PropertyWindow run passed 91 checks including the new continuation flow. The targeted
Vault, FieldResolver, prerequisite queue and input command suite passed 43 unit tests.

## Linux preparation

Options and user data resolve separate absolute XDG config and data roots on Linux. An explicit
data-directory override still directs both to the same location. When the Linux config file is
absent, the options loader reads the earlier data-root file and the next save writes the config root.
See the [XDG Base Directory Specification](https://specifications.freedesktop.org/basedir/latest/).

Browser, Python, FFmpeg and yt-dlp/Deno setup texts have `.linux.resx` and `.linux.de.resx`
overrides. Unchanged keys fall back to the existing localized resources. The build evaluates `.linux`
as part of the resource base name and `.de` as the culture.

Linux desktop acceptance and remaining Linux service and packaging integrations are pending.
The existing shell command format is retained. The planned versioned migration to per-platform
commands is deferred.
