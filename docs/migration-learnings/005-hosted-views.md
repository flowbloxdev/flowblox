# 005 - Native hosted views

Date: 2026-12-02
Status: all nine built-in hosted views use native Avalonia controls. The hosted-view group stops here at the user-requested pause.
Windows workflow evidence is recorded below; physical pointer/clipboard, broader DPI and Linux acceptance remain open.

## Scope and order

Port smaller hosted views first, then ProjectPanel. Pause after this hosted-view group is complete and verified.
Do not continue into the final generic property-rendering group in this run.
ProjectPanel and RuntimeView retain DarkStyle/petrol, including their toolbars and execution controls.
Other hosted content uses the shared LightBlue style, inside the existing dark Dock chrome.

| Hosted view | Native status | Remaining dependency scope |
| --- | --- | --- |
| ProblemsView | Native default, Windows workflows pass | Physical keyboard/double-click and wider DPI matrix |
| FieldView | Native default, Windows workflows pass | Physical keyboard/extended selection, generic component icon vector API |
| ComponentLibraryView | Native default; filter/read-only/payload checks pass | Platform clipboard/physical drag acceptance remains open; extension dialog retains existing host adapter |
| ManagedObjectsView | Native default, seven Windows assertions pass | Property/dependency dialogs remain existing WPF host adapters; creation/edit validation belongs to their final migration |
| TestView | Native default, seven Windows assertions pass | TestDefinitionView remains the existing host editor; physical keyboard matrix |
| SubFlowsPanel | Native default, Windows workflows pass | Physical panning/open-project gestures; notice/content dialogs retain existing WPF host adapters until their own migration |
| RuntimeView | Native default, Windows workflows pass | Physical slider/keyboard/clipboard paths, wider DPI/OS matrix |
| AIAssistantView | Native default; nine Windows assertions pass | Paid/live provider streaming is unverified; configuration, diagnostic and Quick Start windows retain existing WPF host adapters |
| ProjectPanel | Native default; 35 workflow assertions plus five styling assertions pass | Physical gesture/DPI matrix, extension UI and Linux; property/name/insight editors retain existing host boundaries |

## Confirmed findings

- Dock now consumes IWorkspacePanel, a host-only interface exposing caption, Control and disposal. Existing WPF panels
  keep their NativeControlHost; native panels use ContentControl with no HWND. Preserve panel type names as persisted Dock IDs.
- Panel content lives for the workspace lifetime. Hiding/reparenting a tab must not dispose its ViewModel. Dispose only
  during workspace teardown, and guard queued background work after disposal.
- Share the existing ProblemsViewModel and entry source in Shared. Inject its details action and invalidate commands
  explicitly. The retained WPF control provides its own WPF details action; native Problems uses an async host service.
- Problems details retain the original ProblemTrace/FieldValue objects, descending ExecutionIndex ordering, exception
  details and the configured external editor action. The existing external-editor host helper remains the integration boundary.
- Avalonia 12 UserControl has no RequestedThemeVariant property. Scope light content with ThemeVariantScope instead;
  Window can still set RequestedThemeVariant directly. Ensure LightBlue grid headers explicitly use semantic brushes:
  screenshots caught dark header fallback inside the dark host, despite a white content background.
- FieldView shares its original filtering, field updates, masking, shortening and option persistence. Clipboard and editor
  actions are callbacks; dispatch checks disposal before queued updates. The existing component-provider/changelist contracts
  are framework-free and now compiled once in Shared, without changing undo implementation or serialized domain identities.
- Keep WPF ImageSource and MahApps icon enums out of shared field rows. The pre-existing Core Icon16 images have a local
  framework converter; new action icons remain original SVG DrawingImages. This is compatibility with existing domain-rendered
  images, not a new icon-generation path. A generic component SVG descriptor remains outside this small-view port.
- Field filtering exposed stale command selection after an item vanished. Prune selected rows against the filtered snapshot
  and ignore selection notifications for rows no longer in Fields; otherwise Copy/Open can act on an invisible field.
- Field runtime updates use SetValueWithoutEvaluation with a real synthetic runtime and a registered StartFlowBlock.
  Assigning StringValue alone does not raise OnValueChanged; null runtime and a start-less project are invalid test fixtures.
- Avalonia 12 clipboard text methods are extensions in Avalonia.Input.Platform. Import that namespace instead of replacing
  the native clipboard API with Windows Clipboard. The focused test copies through the actual native clipboard.
- SubFlows reuses the original graph builder/cache/resolver and ViewModel in Shared. Native Canvas/ScrollViewer replace
  WPF rendering/capture; project-open and existing description/notice windows remain host-owned callbacks.
- Reload of an active SubFlow project must inspect the live registry. Its FlowBlocks serialization snapshot can omit unsaved
  ExecuteProject blocks. File-loaded projects are intentionally not initialized by FromFile, so their serialization list
  remains the correct read-only source; select by active-project identity. This confirmed fix benefits both UIs.
- SetProject resets the displayed target, but does not invalidate the shared graph cache. After changing dependencies,
  tests must invoke Reload like a user. Inspect the retrieved timestamp instead of treating a cached snapshot as fresh.
- RuntimeView retains its original shared settings/control ViewModel and runtime-state contract. Use an owned native
  log renderer with 100 ms batches, colored selectable runs and a 30,000-character tail; stop its timer and clear queued
  entries on disposal. Clear removes pending and rendered text. Generated-property/code editors remain outside this renderer.
- Native command availability is reflected by IsEffectivelyEnabled; IsEnabled can remain true when ICommand.CanExecute
  makes a Button unavailable. The first Runtime test checked the wrong property; the effective states and actual runtime
  Pause/Continue/Abort transitions now pass. Avoid duplicating this general command-state proof in each later view.
- Preserve the DarkStyle palette independently of LightBlue scope. FlowBloxDarkTheme.axaml centralizes petrol surfaces,
  toolbar gradients, border and hover colors for RuntimeView and later ProjectPanel. ClearOutput/Continue/Pause/Stop use
  shared original SVGs; Broom was moved from monitor-owned assets into common Icons when another view needed it.
- Open the runtime output directory through ProcessStartInfo.UseShellExecute rather than hard-coding explorer.exe.
  Real Linux launch behavior remains unverified.
- ComponentLibrary shares its original recursive category/filter logic, extension events and runtime editing gate.
  New native actions use common vector icons. Existing Core-rendered component images use the local compatibility converter.
  Keep the extension-management window in the host boundary until that dialog migrates.
- Native drag data uses DataFormat.CreateStringPlatformFormat with the existing FlowBlox.FlowBlockType identifier.
  Avalonia 12.1.4 writes custom strings as null-terminated UTF-16 on Windows; the retained WPF graph must also accept the
  resulting MemoryStream, while retaining support for original WPF string payloads. Validate against BaseFlowBlock types.
  Source: [Avalonia 12.1.4 OleDataObjectHelper](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Windows/Avalonia.Win32/OleDataObjectHelper.cs).
- First activation of a restored Dock panel can still have zero bounds before deferred content is arranged. Wait for actual
  nonzero view bounds before rendering a reference image; a fixed short delay was insufficient for the library-first test.
- Focus individual panels with --native-hosted-only=<name>. The default now covers all nine native workspaces, with a fresh
  project per view. System clipboard checks are explicit fields-clipboard/library-wire filters; they remain failed/open rather
  than being counted as passed. The native graph no longer needs a WPF OLE bridge. Reuse earlier control evidence.
- ManagedObjects shares its original type discovery, summaries/usage, component subscriptions and registry mutations.
  Framework-free component-action metadata/provider and icon cache are compiled once in Shared; only presentation payloads
  and dialog callbacks changed. The new WorkspaceAction contains ICommand and existing Core icon data, with no WPF image type.
- Keep generated-property and dependency-confirmation windows at the host composition boundary via IManagedObjectDialogs.
  Do not migrate generic property architecture while porting its containing workspace. Capture registry/target before await,
  and reject delayed create/delete results after disposal, registry switch or a new runtime read-only state.
- Delete still uses FlowBloxDeletionHelper and the original action-history service. A real native selection/delete/Undo
  workflow proves that the original managed object returns to the registry; no second undo implementation was introduced.
- A native action dropdown/context menu needs its own explicit model scope. The native item ControlTheme builds separate
  icon controls from existing Core images; commands and runtime gate are verified with synthetic actions. Existing WPF
  reference bindings use a local icon converter after the shared models stop exposing ImageSource.
- TestView shares the original Core executor, definitions, selection/status and protocol pipeline. An in-flight batch disables
  reentry and ignores results for removed/disposed rows. The specialized TestDefinitionView remains behind ITestDefinitionDialogs;
  do not replace it with a generic editor that changes its context semantics.
- Test grid row IsSelected binding passed the multi-selection workflow. Applying the same simplification to FieldView was
  unsuccessful: its selected item remained visible, but IsAutoSelected and command selection fell out of sync. Restore the
  explicit FieldView row/selection bridge; do not assume one selection pattern covers both models. The source-column show/hide
  directions passed. A later clipboard read is still externally blocked, so the latest full field rerun is incomplete.
- The existing focused native-dialog tests do not initialize hosted workspaces. Hosted checks must explicitly initialize
  a synthetic project before looking up panels; the first attempt failed with an empty panel collection.

## Evidence

The combined check run passed 45 assertions (31 existing dialogs, six Problems, eight FieldView).
Hosted tests now have their own `--native-hosted-only` mode to avoid rerunning unrelated dialogs while implementing later panels.
Final Windows evidence on 2026-12-02:

- All nine hosted views: **92 passing assertions**, `TestResults/native-final-all-hosted/smoke-result.json`.
- Individual scope: Problems 6, Fields 8, SubFlows 4, Runtime 9, Library 7, ManagedObjects 7, TestView 7, Assistant 9, ProjectPanel 35.
- Existing small-dialog group: **31 pass**; native surface group: **6 pass**.
- Native docking/persistence/floating group: **11 pass**; native project layout/save report: **pass**.
- Existing node-state group: **5 pass**, final image `TestResults/native-final-node-styling/node-styling-states.png`.
- Shared graph geometry, assistant context/usage and async approval: **40 unit tests pass**.
- Options: **23 logical assertions pass**, then the real hardware-hover assertion fails because the OS target is
  `LockScreenBackstopFrame`, not the test window. The report stays failed; no synthetic pass replaces the real check.
- Fields clipboard rerun: `CLIPBRD_E_CANT_OPEN (0x800401D0)` before clipboard preservation/read. An earlier full copy
  workflow passed; the final platform rerun remains open. Do not equate an in-memory drag payload with physical drag.

The pre-port image remains `TestResults/project-panel-baseline/node-styling-states.png`. Both it and the final native
state image were inspected: two compact toolbar rows, black grid, petrol cards, fixed card width, separate selected,
reference, runtime, disabled, warning and error outlines. Native font rasterization and standard scrollbars can differ.

## Assistant and graph findings

- Share the original assistant chat/history/project-snapshot logic. Desktop clipboard/editor actions and existing
  project-execution confirmations belong to IAssistantDesktopServices. The retained diagnostic window is created
  by a WPF extension outside Shared. No WPF dispatcher or Clipboard call remains in the shared chat model.
- DefaultToolApi awaits the new async approval callback, retains the synchronous fallback, and preserves remembered
  approval behavior. Tests prove that the handler cannot proceed before the async decision and that rejection
  still cancels it. Do not carry UI Send/GetResult modal workarounds into portable models.
- Native prompt handling uses the tunnel route, matching PreviewKeyDown: Enter submits, exact Ctrl/Alt+Enter inserts
  a line break, and Escape stops a busy run. A normal TextBox KeyDown handler can lose Enter to the editor first.
- Persisted history restores the transcript and session cost. New chat/back retain the original lifecycle. Existing
  first-use guidance and configuration/debug callbacks remain host-owned; synthetic tests explicitly isolate onboarding.
- Markdown.Avalonia **12.0.2**, MIT, is compatible with Avalonia 12; no major framework upgrade was required.
  Reviewed restored nuspecs: Tight/Html/Svg/SyntaxHigh/ColorDocument/ColorTextBlock 12.0.2, Svg.Controls.Avalonia
  12.0.0.1 and Avalonia.AvaloniaEdit 12.0.0, all MIT. Markdown code highlighting is not the final standalone editor port.
  Sources: [upstream](https://github.com/whistyun/Markdown.Avalonia), [exact package](https://www.nuget.org/packages/Markdown.Avalonia/12.0.2).
- The original graph controller, card row builder, center preservation, subscriptions and domain actions compile
  once in Shared. GraphPoint/GraphRect carry double precision coordinates; WPF adapts only at its reference boundary.
  GraphGeometry owns the math once; ArrowGeometryHelper is the retained WPF facade. Do not create a second undo stack.
- Avalonia 12 seals Panel.Render. Use a small drawing Control underneath native card controls, with Canvas arranging
  the cards. This keeps grid/arrows cheap without recreating input, text selection or row controls in a bitmap.
- Preserve the original DarkStyle card dimensions, state priority, note surface, iteration badge, execution index,
  notification colors and blocked-target feedback. Clip actual and preview connections using the shared geometry.
- Release capture and clear the connection preview before invoking a connection action. A rejected self-connection
  is silent in the existing controller; the old test expectation of a new message was incorrect and was removed.
- Undo/Redo keyboard events route to the original host actions, including when the canvas is in a floating window.
  Cancel temporary connection mode on lost focus, cancel uncommitted dragging, and abandon gestures when their nodes
  disappear during a project switch. A hidden/reparented tab still keeps its models; disposal belongs to teardown.
- Use the native DropDownButton and MenuFlyout for managed-object actions. Bind its ItemsSource explicitly to the
  shared model, and let its item ControlTheme create a separate icon control per item. The original missing-chevron
  plain-button/ContextMenu interim implementation was replaced.
- Shared SVG files live once in Icons; owner dictionaries retain semantic colors. Identical SVGs were hash-checked
  before consolidation. Run, protocol, help, button and FieldSelection imagery are central. ActionImage creates visual
  instances backed by shared DrawingImages instead of attempting to parent one Image control in several places.

## Test harness corrections to reuse

- Use ActivateNativePanelAsync for actual visible, loaded, nonzero Dock content. Fixed 100-200 ms sleeps produced
  blank/zero-sized screenshots and an unattached flyout in combined runs. A passing model check is not a layout check.
- Avalonia 12 pointer-event constructors expect TopLevel coordinates, even when passed a nested visual. Translate
  canvas points to the TopLevel in one helper. The wrong test coordinates started a valid gesture but released above
  its target. The production connection logic was correct.
  Source: [PointerEventArgs 12.1.4](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Avalonia.Base/Input/PointerEventArgs.cs).
- Inspect ISolidColorBrush, not only SolidColorBrush: Avalonia can supply ImmutableSolidColorBrush.
- Initialize runtime fixtures and wait for actual card layout before taking a dimension baseline. Keep styling
  changes distinct from fixture initialization; record both sizes before diagnosing a resize regression.
- Physical input can be blocked even while an Avalonia window reports active/enabled, cursor movement succeeds and
  OpenInputDesktop reports Default. WindowFromPoint identified explorer LockScreenBackstopFrame over the target.
  The native test HWND itself was enabled. A suspected WpfModalScope fix did not address this and was reverted.
  Keep hardware hover last so it does not hide successful business workflows; do not change production modality
  or close unrelated processes to work around a locked desktop.

## Pause boundary and next work

Pause here as requested. Generic PropertyControlResolver/PropertyView/PropertyWindow, their factories and standalone
code editor architecture have not been ported in this hosted-view group. Existing name/property/insight/test-definition/
configuration/debug/notice/extension windows remain explicit WPF host adapters, not new dialog implementations.
The active host still targets Windows. Linux startup, native assets, scheduler/input-file commands/global paths,
credentials, OS providers, prebuilt extension compatibility and the wider DPI/accessibility matrix remain separate
acceptance work. Do not infer Linux readiness from a portable UI-library build.
