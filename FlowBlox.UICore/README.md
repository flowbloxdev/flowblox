# Native UICore

`net10.0` Avalonia UI library, with no reference to WPF UICore or WindowsDesktop.
The Windows desktop opens native Options, About, execution-index, dashboard visibility, grid settings,
generic selection, example prompts, unused required fields, notification settings and transaction-monitor windows.
All nine built-in workspaces are native: Problems, Fields, SubFlows, Runtime, ComponentLibrary, ManagedObjects,
TestView, AI Assistant and ProjectPanel. ProjectPanel/Runtime use the shared DarkStyle; other content uses LightBlue.
Generic PropertyWindow, FieldSelection, Toolbox, content/value editors, project forms/notices and deletion confirmation
also have native routes. The active desktop loads this library and uses Avalonia for its entire UI.
Use `IComponentWindowService` to open custom Avalonia extension windows with the active owner.
The sample extension demonstrates working copies, Apply and Back with this service.
Inspection/generation, input-file management, Local AI setup, assistant diagnostics,
account/reset/profile and Project Space metadata/version dialogs are native as well.
Project Space browsing/publication and extension catalogs/administration/forms are native.
Task management is native with its original scheduler/runner logic; Linux scheduling remains open.
See [the source-tree handoff](../docs/migration-learnings/017-source-tree-handoff.md) for the Windows
checks, remaining host dependencies and Linux acceptance.

The host supplies the existing Avalonia Fluent theme. Views use compiled bindings when
their data type is known, native controls and asynchronous owned dialogs. LightBlue content
uses the semantic resources in `Styles/FlowBloxTheme.axaml`. Questions and errors call the existing
application `IFlowBloxMessageBoxService.ShowMessageBoxAsync`; no parallel message-window implementation is added.
The SVG geometry helper was moved here from the host; both consumers use the same implementation.

Use DialogHeader for ordinary dialog titles/descriptions and dialog-footer for action layout.
The shared FlowBloxDialogStyles also supports custom headers through named surface/title classes.
Preserve source icons, button order and Save/Apply/Back behavior; stretch content to available width.

Keep palette and metrics central, then extend the theme's density, surface, editor, button-state or
semantic-action section. `flowblox-panel` supplies pale frames without layout padding; `flowblox-card`
supplies padded white content. Owner-specific layout and domain status colors stay with their views.
This applies equally to dialog bodies and docked LightBlue content; graph/runtime remain DarkStyle.

The framework-free view models, message contracts and property transactions compile in this project
from their original paths where possible. Legacy WPF references this library for those types.
Window completion, UI dispatch, command invalidation and resource access use small neutral adapters.

Shared icons live in `Resources/FlowBloxIcons.axaml` as DrawingImages backed by original MDI SVGs and semantic brushes.
Window-specific images belong in their owner's resource dictionary only when needed. Standard action buttons use
`dialog-action apply` or `dialog-action back`: the shared style supplies the left icon and label layout.
See [native UI foundations](../docs/migration-learnings/002-native-ui-foundations.md) for the appearance and message-service decisions.

Use the [migration learnings](../docs/migration-learnings/README.md) and
[feature coverage](../docs/migration-learnings/ui-feature-coverage.md) before the next view.
The bounded grid pilot uses MIT-licensed ProDataGrid 12.1.0.6 with Avalonia 12.1.4.
The native generic property pipeline also uses AvaloniaEdit 12.0.0 (MIT). Shared metadata/schema, original
transaction workflows and object lifecycle algorithms compile once from their existing source paths.
Native descriptors become controls through IDataTemplate; persistent row models retain drafts across grid recycling.
Use the native PropertyViewModel with PropertyView, then call owner-free SaveAsync()/ApplyAsync() or Cancel().
Apply commits and opens a fresh working copy; Save commits for the parent to close. The native PropertyWindow
uses this workflow and the host retains a compatibility path for custom WPF property-window factories.
See [property-rendering findings](../docs/migration-learnings/006-property-rendering.md) and
[remaining dialogs](../docs/migration-learnings/007-remaining-views.md) for the combined 90 native checks,
20 retained WPF checks, confirmed fixes and explicit remaining dependencies.

Native TestDefinitionView and the PropertyWindow component-assistant rail retain the original
transaction and execution models. See [test-definition parity](../docs/migration-learnings/014-test-definition.md)
and [component-assistant scope](../docs/migration-learnings/015-component-assistant.md) for Windows evidence
and unfinished busy-state acceptance. Empty messages use the shared muted icon/text EmptyState.
Quick Starts and setup guidance now use native ComponentPopupWindow/ZoomableImageView with shared
original content and portable PNG resources. See [popup guidance](../docs/migration-learnings/016-popup-guidance.md)
for Windows tests, source compatibility and the remaining OS-specific text/explanation work.
