# Platform-neutral FlowBlox and native Avalonia migration

Status: migration in progress on `linux-port`. The native UICore, built-in dialogs, property editor and all nine hosted views are implemented.
The source-tree handoff places the native project at `FlowBlox.UICore` and the WPF and WinForms projects under `legacy`.
The Windows compatibility paths and Linux integration remain tracked separately. See [the handoff](migration-learnings/017-source-tree-handoff.md).
See [hosted-view learnings](migration-learnings/005-hosted-views.md) and [feature coverage](migration-learnings/ui-feature-coverage.md)
for verified Windows workflows and open physical-input, clipboard, extension and Linux acceptance.
Repository and external-source review: 2026-12-02.

## Decisions and scope

The target is one native Avalonia desktop application on Windows and Linux, with reusable
Core, AI Assistant and headless hosts. Preserve existing behavior, project compatibility,
look and feel, and as much application logic as possible. Implement OS differences through
small interfaces and Windows/Linux implementations, selected once during host startup.

Create a separate **`FlowBlox.UICore.Avalonia`** project. Keep the existing WPF
`FlowBlox.UICore` available as the working reference during migration. The Windows desktop
host can reference both and select implementations at view/dialog factory boundaries.
The new project targets `net10.0`, references Core and AIAssistant, and must not reference
the WPF UICore project. Migration is incremental; maintaining two UI implementations is
temporary. Remove WPF from the active dependency graph after parity is demonstrated.

Port views **from small to large**, one reviewable iteration at a time. The final UI group
is **PropertyControlResolver, PropertyView, PropertyWindow, their factories and the
AvalonEdit/AvaloniaEdit integration**. A view is complete only after behavioral parity has
been demonstrated with appropriate UI tests. Record verified lessons in
[`migration-learnings`](migration-learnings/README.md) before the next iteration.

New runtime UI dependencies and migration tools should be open source and introduce no
mandatory license fees. Existing Aspose.Words and EPPlus remain intentional exceptions
under the agreed usage policy; replacing them or adding document-conversion FlowBlocks
is outside this migration. Free private use is not evidence that a package is open source.
Check the license of the exact selected package and its redistributed assets.

## Repository baseline

| Area | Current state | Consequence |
| --- | --- | --- |
| Desktop | `FlowBlox.Avalonia`: Avalonia 12.1.4, Dock 12.1.0.12, Windows TFM and `UseWPF` | Reuse the shell, menus, notifications, file pickers and docking. |
| Shared UI | `FlowBlox.UICore`: `net10.0-windows`, WPF, MahApps.Metro, AvalonEdit, MdXaml | Native replacement is the principal UI work package. |
| Core | Already targets `net10.0` and `net10.0-windows` | Portable compilation exists, but Windows runtime calls still need separation. |
| AI Assistant | Already targets `net10.0` and references Core | Preserve provider, history, tools and processing logic; migrate its UI in UICore. |
| CLI, RunnerHost, WebServer | Windows TFMs with WindowsDesktop framework references | Remove desktop dependencies and verify real Linux execution. |
| WorkerService | Portable and Windows targets; Windows service/event-log dependencies | Condition Windows integration and provide Linux service hosting. |
| Tests/build | WPF-dependent tests and Windows CI; shared targets invoke `postbuild.bat` | Introduce portable test/build paths without replacing the existing test framework. |
| Extensions | Sample extension UI uses WPF and `ShowWPFDialog` | UI extensions require a native Avalonia path and rebuild. |

The retired WinForms application and its old UI project are outside the active migration.
Do not rebuild them as a second desktop host.

Concrete baseline references:

- [Current desktop architecture](../FlowBlox.Avalonia/README.md).
- [UICore dependencies](../FlowBlox.UICore/FlowBlox.UICore.csproj).
- [Current WPF embedding](../FlowBlox.Avalonia/Interop/WpfPanel.cs).
- [Property resolver](../FlowBlox.UICore/Resolver/PropertyControlResolver.cs) and
  [schema resolver](../FlowBlox.UICore/Resolver/PropertyViewSchemaResolver.cs).
- [AI Assistant processing contracts](../FlowBlox.AIAssistant/Services/README.md).

The existing host already mixes WPF and Avalonia **on Windows** using `NativeControlHost`
and `HwndSource`. This supports migration at host content boundaries. It does not make
WPF controls portable or allow arbitrary Avalonia controls to become WPF children.
An embedded child and its dependent parent sometimes need to migrate together.

## Target dependencies and switching

```mermaid
flowchart TD
    Desktop[FlowBlox.Avalonia desktop] --> NativeUI[FlowBlox.UICore.Avalonia]
    NativeUI --> Assistant[FlowBlox.AIAssistant]
    NativeUI --> Core[FlowBlox.Core]
    Assistant --> Core
    Desktop --> Platform[Windows or Linux service implementations]
    Platform --> Contracts[Small platform contracts in Core]
    Contracts --> Core
    Hosts[CLI / RunnerHost / WebServer / WorkerService] --> Core
```

During migration only, the Windows desktop also references WPF UICore and its interop
adapters. Use explicit factories/registrations per migrated feature. A developer switch
may select old/new implementations for comparison; migrated views become the default
after acceptance. Do not scatter OS checks or migration switches across view code.

Keep the new UI namespace distinct while both assemblies are loaded. Preserve serialized
domain type identities. Review UI extension/resource references separately instead of
renaming Core types to match the new assembly.

Reuse existing `INotifyPropertyChanged`, `INotifyDataErrorInfo`, commands, domain models,
attributes and validation. A new MVVM framework is not required. Move genuinely shared,
framework-free UI helpers into a small neutral location only when both projects need
them; do not copy all UICore logic or create a universal abstraction over both UI stacks.

Contracts required by native UICore must not live exclusively in the desktop host,
which would introduce a reference cycle. Place the minimum dialog/editor contracts in
the neutral UI layer, with concrete owner-window and platform integration in the host.
Adapt existing WPF signatures at the composition boundary during transition.

Prefer asynchronous native dialogs. Do not propagate WPF's synchronous modal dispatcher
workarounds into new Avalonia code or block dialog tasks with `.Result`/`.Wait()`.

## Normal WPF view migration

Ordinary forms and read-only views usually have substantially less migration risk than
the graph and generated property UI. Their layout and binding intent are reusable;
their exact styles, event signatures and window behavior still require verification.

| WPF concern | Native approach |
| --- | --- |
| Grid, StackPanel, text, buttons, common lists | Preserve structure, spacing, commands and binding paths. |
| `.xaml`, pack URIs, build actions | Convert to `.axaml`, Avalonia resources and `avares` URIs. |
| Dependency properties | Select `StyledProperty` or `DirectProperty` according to behavior. |
| WPF styles, triggers, templates | Use Avalonia selectors, pseudoclasses and `ControlTheme`; preserve visual states. |
| Static view binding | Add `x:DataType` and compiled bindings where the context is known. |
| Reflection-generated property binding | Keep explicit runtime bindings; do not invent static types for dynamic editors. |
| Dispatcher, routed input, focus | Use Avalonia UI dispatch and pointer/keyboard APIs; test lifetime and ordering. |
| Window ownership and results | Native owner registration and asynchronous dialog results. |
| WPF-only types in ViewModels | Replace presentation types locally or move their creation into the view. |

Use the [official WPF migration mappings](https://docs.avaloniaui.net/docs/migration/wpf/cheat-sheet)
and [data-template guidance](https://docs.avaloniaui.net/docs/migration/wpf/data-templates)
as references. Renaming files alone does not migrate behavior.

## Controls, appearance and dependencies

Prefer existing Avalonia controls plus a small FlowBlox theme. Do not introduce a full
replacement UI toolkit merely to obtain a few MahApps controls. Preserve semantic theme
keys from [FlowBloxTheme](../legacy/FlowBlox.UICore/Views/Styles/Themes/FlowBloxTheme.xaml),
existing shared styles and [UI feedback conventions](ui-feedback.md).

| Existing dependency or control | Preferred direction | Required proof |
| --- | --- | --- |
| MahApps MetroWindow | Styled Avalonia Window and shared dialog chrome | Owner, modality, resize, close, default/cancel buttons, focus. |
| ToggleSwitch, SplitButton, common controls | Avalonia equivalents | Commands, disabled states, keyboard behavior and density. |
| TextBoxHelper and control helpers | Watermark, templates and focused attached behaviors | Clear/reveal affordances, validation, focus, padding. |
| DateTimePicker | Compose DatePicker/TimePicker behind one editor adapter | Nulls, culture and DateTime/DateTimeOffset semantics; no unintended timezone conversion. |
| ProgressRing | Existing FlowBlox loading visuals or a native equivalent | Animation and notification lifetime semantics. |
| MahApps icons | [IconPacks.Avalonia](https://github.com/MahApps/IconPacks.Avalonia), MIT | Match actual Material icon names/colors; reuse existing SVG assets where appropriate. |
| AvalonEdit | [AvaloniaEdit](https://github.com/AvaloniaUI/AvaloniaEdit), MIT direct port | Actual editor feature parity; see final UI group below. |
| MdXaml | [Markdown.Avalonia](https://github.com/whistyun/Markdown.Avalonia), MIT candidate | Avalonia 12 package compatibility, streaming, code blocks, tables and links. |
| WPF editable DataGrid | Compare OSS ProDataGrid with Avalonia DataGrid in a bounded pilot | Dynamic columns, editable templates, validation and transactions. |
| Dock | Keep the existing Avalonia Dock integration | Persistent layouts and native panel content. |

IconPacks.Avalonia provides icons, not the complete MahApps.Metro control suite.
[FluentAvalonia](https://github.com/amwx/FluentAvalonia) and
[SukiUI](https://github.com/kikipoulet/SukiUI) are open-source alternatives worth checking
only for a demonstrated gap. Their default appearance is not FlowBlox's current design;
adding either as the base theme would create additional visual migration work.

The official [Avalonia DataGrid](https://github.com/AvaloniaUI/Avalonia.Controls.DataGrid)
is deprecated and receives bug fixes only. It is an available compatibility fallback,
not an unqualified long-term recommendation. Evaluate the MIT-licensed
[ProDataGrid](https://github.com/wieslawsoltes/ProDataGrid) against three representative
FlowBlox editing scenarios before choosing. Premium TreeDataGrid is not a mandatory
dependency under this plan. Keep grid-specific implementation inside the existing factory
boundary so a future control change does not change domain annotations.

At implementation time, pin a tested package set compatible with the repository's
Avalonia version. A repository supporting Avalonia 12 does not prove that every published
package supports 12.1.4. Markdown and editor packages may have prerelease release lines;
check published versions, transitive dependencies, licenses and maintenance before use.
Do not combine the migration with an unrelated framework upgrade.

Visual acceptance covers colors, typography, spacing, input height, selected/hover/focus
states, validation, menus, icons and keyboard navigation. Capture equivalent screenshots
at representative DPI scales. Segoe UI cannot be assumed installed or redistributable on
Linux: choose a licensed fallback and test metrics, clipping and layout. Reuse distributable
bundled editor fonts after checking their license. Cross-platform font rasterization need
not be pixel-identical; visible behavior and layout must remain equivalent.

## Migration tools

| Tool | Assessment | Planned use |
| --- | --- | --- |
| [WpfToAvalonia](https://github.com/wieslawsoltes/WpfToAvalonia) | Archived prototype; transformation coverage does not demonstrate FlowBlox compatibility | Optional disposable-copy pilot only; inspect the exact snapshot/license before running. |
| [Development Plugin for Avalonia](https://github.com/wieslawsoltes/development-plugin-for-avalonia) | MIT guidance and automation; guidance versions need checking | Optional assistance after reviewing instructions against the selected Avalonia version. |
| [Avalonia Build MCP](https://docs.avaloniaui.net/tools/ai-tools/build-mcp/) | Hosted analysis/migration assistance; free access is not proof of an open-source service implementation | Optional reference only; not required for reproducible migration. |
| Small local XML/Roslyn transformations | Useful for repeated, verified mechanical changes | Keep narrowly scoped and review diffs; do not attempt a generic framework converter. |
| Avalonia XPF | Commercial WPF compatibility route | Excluded from the implementation strategy. |

Test any converter against a simple dialog, a templated view and a custom control on a
disposable copy. Continue only if reviewing and fixing its output is cheaper than a direct
port. No tool is assumed to translate graph interaction, property transactions or editor
renderers correctly. Do not install external agent plugins as part of merely reading this plan.

## Iterative delivery contract

Every implementation run must read this concept, repository conventions and the
[migration learning index](migration-learnings/README.md). Select one not-yet-migrated
view, ordered by dependency closure and increasing complexity. Do not assume that the
shortest XAML file has the fewest behavioral dependencies.

1. Inspect the view, code-behind, ViewModel, callers, resources, converters and child controls.
   Define its user actions, state changes, persisted effects and acceptance scenarios.
2. Verify the WPF baseline using synthetic fixtures. Record relevant screenshots and behavior.
3. Implement the native view and only the infrastructure it needs. Keep existing application
   logic and localization. Wire it into the real desktop host at a controlled boundary.
4. Run meaningful UI tests covering the old behavior and error/cancel paths. Compare output,
   model state, keyboard behavior and appearance. Verify the real desktop path as well.
5. Fix differences. Compilation, a screenshot or a headless instantiation alone is insufficient.
6. Document verified learnings, remaining limitations and the evidence of parity. Mark the
   iteration complete only after its acceptance checks pass; otherwise leave it open.

Use the existing test infrastructure where practical. The
[Avalonia headless platform](https://docs.avaloniaui.net/docs/testing/setting-up-the-headless-platform)
can support deterministic control tests; preserve existing test-framework investment.
Headless tests cannot replace real desktop checks for native ownership, clipboard, IME,
drag/drop, focus, DPI or OS dialogs. Do not add tests that merely mirror markup declarations.

The Windows app must remain usable after each merged iteration. Switching back means
reselecting the old implementation at its factory, not reverting unrelated developer work.
Record which implementation is the accepted default. Keep the switching mechanism temporary.

## Phases and completion gates

### Phase 0 — Baseline and migration scaffold

Create `FlowBlox.UICore.Avalonia` with native resources and a minimal test setup. Inventory
all views and their dependency closures, including popups and extension dialogs. Classify
them by ordinary layout, custom templates, complex interaction and generated editors.
Select the smallest self-contained view for the first actual port; confirm the choice by
reading its behavior instead of preselecting a view from its name.

Establish the host factory boundary and verify switching between a WPF view and its native
replacement. Prove native dialogs can be opened from still-WPF callers through host adapters,
without a dependency from the new UI project to WPF. Create the first shared theme tokens.

Do short compatibility investigations for editor, Markdown and grid dependencies, without
porting their full integration ahead of the agreed order. These investigations must not
turn into a premature property-rendering rewrite.

**Runnable result:** the existing Windows desktop plus the first isolated native view.
**Gate:** both implementations can be exercised, the first parity UI tests pass, and the
first implementation learning is recorded. Do not claim Linux application support yet.

### Phase 1 — Complete native UICore, one view at a time

This is one overall migration phase with independently accepted view iterations:

| Order | Group | Completion evidence |
| --- | --- | --- |
| 1 | Small informational views and straightforward dialogs | Open/close, commands, owner, localization and theme parity. |
| 2 | Forms, list/tree views and dialogs with modest state | Validation, selection, apply/cancel and model-change behavior. |
| 3 | Larger workspaces, runtime/output views and Assistant UI | Streaming, cancellation, scrolling, links, history and lifetime behavior. |
| 4 | ProjectPanels and graph interaction | Navigation, editing, docking and graph-specific acceptance below. |
| 5, final | Property rendering, PropertyView/PropertyWindow, editor-dependent views and AvalonEdit port | Full property/editor acceptance matrix below. |

Dependency closure takes precedence over a superficial size ranking. A view with an
embedded generated property editor or AvalonEdit is assigned to the final group. A native
view that merely opens a property dialog may use a host adapter to the existing WPF dialog
temporarily. Keep all WPF embedding in the Windows host, not in native UICore.

Preserve AI provider/tool/history services in AIAssistant. Adapt only its WPF-specific
view code, owner access and dispatch. Test streaming Markdown, code-copy actions,
cancellation, run/pause/stop, costs and debug cards. Follow the existing processing contract.

For runtime output, replace WPF document presentation with an appropriate native control
while preserving filtering, severity, links, selection and bounded/virtualized rendering.
Migrate sample UI extensions and document the new extension UI contract before retirement.

**Runnable result:** Windows desktop using accepted native implementations alongside the
remaining WPF implementations, until all groups pass.
**Gate:** every active UICore view has a native replacement, native UICore builds without
WPF, and no active feature relies on a WPF-only UI extension. No permanent duplicate resolver.

#### ProjectPanel acceptance

Reuse node/edge models, connection rules, summaries and auto-layout logic. Port the
existing Canvas/control arrangement first. A new graph library or custom GPU renderer
needs measured justification. Preserve serialized Core coordinates; adapt presentation
geometry at the UI boundary instead of changing project files.

Exercise node dragging, multi-selection, rubber-band selection, pan/zoom, auto-scroll,
edge creation/reconnection, branching/iteration rules, keyboard shortcuts, context menus,
Escape, pointer-capture loss, docking and floating windows. Measure interaction and redraw
cost against synthetic small and large graphs. Check save/reload and undo/redo behavior.
Preserve [graph connection semantics](graph-connections.md).

#### Final group: generated property rendering

Keep annotation-driven schema discovery, grouping, ordering, activation and read-only
rules. Reuse the framework-free parts of `PropertyViewControlFactoryBase` and existing
association/transaction behavior. Replace concrete control factories and WPF owner types;
do not replace FlowBlox's annotation architecture with an unrelated property-grid product.

[PropertyEditorBinding](../legacy/FlowBlox.UICore/Utilities/PropertyEditorBinding.cs) currently
uses WPF source-update events to distinguish successful user writeback from model refresh.
This is an important behavior contract. Implement an explicit native editor adapter/commit
path with validation, equality checks and reentrancy handling. An initial binding refresh
must not mark a project modified. Reuse the existing
[validation model](https://docs.avaloniaui.net/docs/app-development/data-validation).

| Behavior | Required parity |
| --- | --- |
| Scalar editors | String, bool, numeric, nullable, enum, date/time, culture and empty values. |
| Special editors | Password, file/folder, code/text, optional buttons and field insertion. |
| Dynamic state | Activation, visibility, runtime lock, read-only and model-to-view updates. |
| Collections/grids | Generated columns, editing, add/remove/move, selection and non-sortable movable order. |
| Associations | Link/unlink/create/edit/delete, permitted types and lifecycle callbacks. |
| Transactions | Nested apply/cancel, pending changes, undo/redo and validation failure. |
| Change tracking | User commits mark changes once; initialization/model refresh does not. |

#### Final group: AvalonEdit parity

Use AvaloniaEdit as the first candidate because it is a direct port, rather than replacing
the editor with a different syntax engine. Port the integration only in this final group.
The [existing factory](../legacy/FlowBlox.UICore/Factory/PropertyView/AvalonEditTextBoxFactory.cs)
and [soft-wrap renderer](../FlowBlox.UICore/Rendering/SoftWrapContinuationRenderer.cs)
define FlowBlox-specific requirements beyond the editor package itself.

Verify built-in highlighting, embedded SQL/JQL XSHD definitions, runtime language changes,
field-reference and default-value colorizers, read-only mode, text selection, caret,
undo/redo, field insertion, keyboard actions, nested scrolling, minimum sizes and model
updates during edits. Preserve guards preventing feedback loops and edits inside active
document-update operations. Recreate the soft-wrap continuation rendering without drawing
continuation markers for actual newline characters.

AvaloniaEdit has an [XSHD loader](https://github.com/AvaloniaUI/AvaloniaEdit/blob/master/src/AvaloniaEdit/Highlighting/Xshd/HighlightingLoader.cs),
but compatibility of the actual embedded definitions must be tested. Evaluate folding,
completion and custom renderers where FlowBlox uses them; a library feature list does not
prove application parity. TextMate is optional and is not required to retain existing XSHD.

### Phase 2 — Portable Core and headless execution

Separate compile-time portability from operating successfully on Linux. Fix startup paths
first, then OS service selection, credentials and process execution. Remove unnecessary
WindowsDesktop references and Windows TFMs from CLI, RunnerHost and WebServer. Keep
Windows-targeted variants only where an actual platform dependency requires them.

Reuse existing interfaces and resolvers. For example, extend `RunnerHostResolver` rather
than replacing it; verify native apphost and `dotnet <host>.dll` startup per OS. Condition
Windows service/event-log integration in WorkerService and provide Linux service hosting.

Make shared build targets runnable on Linux: remove unconditional `.bat` execution and
select native assets by RID. Prefer MSBuild/native .NET operations for ordinary copying;
do not make a Windows batch or PowerShell installation a hidden Linux prerequisite.

Introduce the versioned Input File/Shell Execute migration described below in this phase,
before treating existing projects as Linux-compatible. Add Linux tests to portable code
without dragging WPF tests into the same target.

**Runnable result:** Windows remains usable; CLI, RunnerHost, WebServer and the portable
WorkerService execute representative synthetic workloads on Linux.
**Gate:** actual Linux startup, project load/save, execution, cancellation, logging and
shutdown pass. Unsupported platform-dependent operations report explicit capabilities.

### Phase 3 — Native desktop on Linux

After native UICore and portable startup are accepted, remove `UseWPF`, WPF initialization,
`WpfPanel`, WPF dialog hosts and Win32-only rendering/input assumptions from the active
desktop path. Retain the existing Avalonia shell and Dock layout handling. Remove temporary
switches and the active WPF UICore reference after all callers have moved.

Test Linux file pickers, clipboard, focus, menus, keyboard/IME, scaling, font fallback,
floating windows and persistence on a declared distribution/display-server combination.
Extend the matrix to X11/Wayland as supported by the selected Avalonia release and target
environment. Do not infer desktop parity from a Linux build or headless tests alone.

**Runnable result:** native desktop on Windows and an initial Linux desktop.
**Gate:** common desktop scenarios pass on both; unavailable OS integrations are explicitly
identified. Remaining platform capabilities are completed in the next phase.

### Phase 4 — OS integration parity

Complete the path, credential, scheduler, service and update implementations below.
Use one composition root per host and a shared capability model where features genuinely
differ. Avoid silent no-op implementations that make unsupported features look successful.

**Runnable result:** supported Windows/Linux desktop and headless workflows use their own
OS integrations behind shared contracts.
**Gate:** scheduled runs, service lifecycle, update preparation and secure persistence
pass real OS integration tests, including refusal/failure/recovery paths.

### Phase 5 — Native dependencies, packaging and release readiness

Audit dependencies per capability: ONNX/GenAI providers, OCR/Tesseract, browser drivers,
FFmpeg, fonts, image/PDF rendering and other native assets. Begin Linux AI validation with
a known CPU configuration; make GPU support a separately tested capability. Keeping an
existing library does not establish that its current version and native dependencies work
on every Linux distribution.

Start with one declared Linux architecture/distribution and a portable publish/archive.
Use standard `dotnet publish` and packaging tools; commercial packaging services are not
required. See the [Linux deployment guidance](https://docs.avaloniaui.net/docs/deployment/linux).
Add `.deb`, `.rpm` or AppImage only when the distribution strategy justifies their cost.

Add Windows and Linux CI jobs for portable tests and builds, retain Windows desktop tests,
and introduce Linux desktop validation for the supported environment. Verify installation,
first launch, upgrade, failure recovery and uninstall/data retention. Keep trimming/AOT out
of the initial port because reflection, extensions and dynamic UI need separate assessment.

**Runnable result:** reproducible Windows/Linux packages with documented prerequisites.
**Gate:** supported features pass the release matrix and all exceptions are documented.
Publishing artifacts or changing release automation requires its own implementation work;
this document does not authorize publishing a release.

## OS integration design

### Application paths: one service, stable existing callers

Introduce `IApplicationPaths` with `WindowsApplicationPaths` and `LinuxApplicationPaths`.
Register one instance per process before loading options, logs or project stores. Keep
`GlobalPaths` temporarily as a compatibility facade delegating to that instance, so existing
callers do not all need to change at once. Respect the existing explicit data-directory
override for desktop/service/runner coordination. Do not create a second independently
configured singleton with different paths.

The current [GlobalPaths](../FlowBlox.Core/Constants/GlobalPaths.cs) directly combines
`LOCALAPPDATA` during static initialization. Fix that bootstrap hazard first: a later setter
cannot reliably rescue a failed static initialization on Linux.

| Category | Windows | Linux |
| --- | --- | --- |
| Existing user configuration/data | Preserve current `%LOCALAPPDATA%\FlowBlox` layout | Separate config and data roots below. |
| Configuration | Preserve existing location | `$XDG_CONFIG_HOME/FlowBlox`, default `~/.config/FlowBlox`. |
| Durable user data | Preserve existing location | `$XDG_DATA_HOME/FlowBlox`, default `~/.local/share/FlowBlox`. |
| Logs and persistent operational state | Preserve existing location | `$XDG_STATE_HOME/FlowBlox`, default `~/.local/state/FlowBlox`. |
| Re-downloadable packages/cache | Existing update/cache location | `$XDG_CACHE_HOME/FlowBlox`, default `~/.cache/FlowBlox`. |
| Ephemeral per-user IPC state | Existing Windows mechanism | Valid `$XDG_RUNTIME_DIR` where required; define secure fallback behavior explicitly. |
| Installed binaries/resources | Current installation root | Read-only install root; never assume it is writable user storage. |

Follow the [XDG Base Directory Specification](https://specifications.freedesktop.org/basedir/latest/).
System services need explicit service-account paths/permissions; they must not guess the
interactive user's home. Preserve portable-mode overrides and define whether they override
all categories together. No automatic movement of existing Windows data is needed.

Audit separator assumptions, case sensitivity, path containment, symlinks, permissions,
executable bits and line endings. Use platform paths for actual files; do not rewrite
arbitrary command text, connection strings or project placeholders by replacing slashes.
`System.Drawing.Point`/`Size` primitives do not justify rewriting persisted graph coordinates.

### Input Files and Shell Execute: shared OS selection

Decision updated on 2026-12-03: use manually maintained commands for every supported OS.
The proposed runtime translation was explicitly discarded. No translation checkbox, AI
translation, PowerShell prerequisite or command-translator package is part of this design.
FlowBlox launches a shell and passes the command; it does not manage a Python interpreter.

Reuse a PlatformCommand class derived from FlowBloxReactiveObject and an
ObservableCollection<PlatformCommand> on both Input Files and ShellExecuteFlowBlock.
Synchronize the entries with one central list of supported platforms through the existing
after-load/synchronization lifecycle. Initially that list contains Windows and Linux.
There is exactly one entry per supported OS; its OS is fixed, without an OS-selection
dropdown, combined Windows & Linux flag or user-managed platform rows. Preserve configured
values during repeated synchronization and add newly supported platforms as empty entries.
Each entry contains Command and, where needed by Shell Execute, WorkingDirectory.
Timeout, output policy and result-field configuration remain owner-level.

| Variant | Meaning |
| --- | --- |
| Windows | Manually maintained command passed to cmd.exe. |
| Linux | Manually maintained command passed to the documented Linux shell, initially Bash. |
| Empty execution-host variant | Clear configuration failure when execution is requested; no fallback to another OS. |

Use a grid for the Shell Execute variants. For Input Files, put command management on the
right with a command tab and one OS tab/editor per supported platform. Reuse the native
code editor with appropriate cmd/batch or Bash syntax highlighting and the shared LightBlue
layout. Do not duplicate shared files solely to change their preparation command.
Existing file content, SyncMode, startup execution flag, execution order and content-only
inheritance stay unchanged. Commands are not inherited implicitly. This simplified design
does not introduce per-file OS filtering or disjoint same-relative-path file variants.

Select using the actual execution-host OS, including remote/RunnerHost execution, rather
than the UI host. Resolve that variant's placeholders and execute the resulting command
without translating its syntax. A Python script may be portable while its invocation is
manually configured as python on Windows and python3 on Linux. Those commands must exist
on the execution host's PATH; a Python-specific service is not introduced for shell commands.
Keep structured process arguments and the common FlowBloxShellExecutor. Assess the current
Bash -lc login-profile behavior separately before changing it.

Migration must be versioned and idempotent. Import a legacy single Command and its existing
WorkingDirectory into the Windows entry only when the new representation is absent. Add
an empty Linux entry and retain placeholders, timeouts and all other original behavior.
Never infer Linux compatibility from an extension or a command that looks portable.
Cover Input Files as well as FlowBlock component migration, change tracking, cloning,
serialization, AI schema/quick updates and card summaries. Define minimum-reader behavior
so older applications cannot silently ignore the new variants. Keep one editable source
of truth rather than old and new command properties side by side.

Regression cases: legacy import and repeated synchronization, manual Windows/Linux values,
missing variants, host-specific selection, startup/manual execution and ordering, inheritance,
spaces/quotes/Unicode in placeholders, stdout/stderr, exit codes, working directories,
cancellation and process-tree cleanup. No real Linux run has been established by the
Windows UI tests or by deterministic tests of the two separator conventions.

### Filesystem separators and relative path composition

Decision updated on 2026-12-03: normalize configured filesystem paths centrally using
IOUtil.NormalizeDirectorySeparators. It accepts both separators and returns the current
host's directory separator without turning a relative value into an absolute path.
Normalize configured relative parts before Path.Combine; Combine does not reinterpret an
embedded backslash on Linux. Prefer Path.Combine over literal separator concatenation.

The central typed Resolve pipeline normalizes string properties marked with file/directory
selection (UISelectionButtons.FL or DI) after resolving placeholders. FLD alone is not a
path marker: ordinary text, regex and shell commands also support field selection.
Preserve the stored property/field value and normalize only the consumed value. Audit
filesystem consumers outside that pipeline: project roots and paths, options, Runner path
templates, materialization, plugin/source directories, UI file actions and service inputs.
Reuse the same helper there; avoid independent replacement implementations in each caller.

Absolute paths retain their OS-local meaning. Separator conversion does not map drive
letters, UNC shares or Linux mount points. No automatic drive-mapping architecture is
required for this task. Avoid rewriting URLs, archive entry names, regex, command syntax,
connection strings and arbitrary user text. Managed Input File relative keys may retain
canonical forward slashes; their actual filesystem targets use native separators.

### Platform-specific setup guidance (deferred)

Review all installation/setup popups after the remaining view ports. Python, Chrome,
WebDriver and similar prerequisites need OS-appropriate instructions and download links.
Keep existing View.resx (English) and View.de.resx (German) unchanged. Add separate
View.linux.resx (English) and View.linux.de.resx (German) resource bases where instructions
differ. A small central selector chooses the Linux resource base with fallback to the
existing texts; OS is not a culture. Reuse the guidance renderer and owner-specific resources. Verify actual links and installation behavior when implementing this group.

### Secure storage and platform-only APIs

Put secure persistence behind a small provider contract. Keep Windows DPAPI behavior.
Linux desktop can use Secret Service; a headless service needs an explicitly configured
secure provider or supplied credentials. Never silently store secrets as plaintext when a
desktop keyring is unavailable. Existing DPAPI blobs are not portable: require re-login or
an explicitly designed export/import process.

Audit registry, WinINet cookies, GDI/user32, WMI and COM call sites. Supply OS implementations
for genuine shared capabilities. Windows-specific automation can remain explicitly
Windows-only; not every OS primitive needs an artificial Linux imitation.

### Task management and services

Reuse [ITaskManagementService](../FlowBlox.Core/TaskManagement/ITaskManagementService.cs)
and the existing scheduled task/session models. Retain `WindowsTaskManagementService` and
add `LinuxTaskManagementService`; register one implementation at startup.

Prefer systemd user services/timers for the first supported Linux environment. Map manual,
startup, daily and interval schedules explicitly. User-manager startup is not necessarily
machine boot; boot execution needs a documented system-service or lingering policy.
Define timezone/DST, missed-run and overlapping-run behavior. An interval from previous
start differs from an interval after completion. Disabling a timer does not stop its active
service. See [systemd timer semantics](https://www.freedesktop.org/software/systemd/man/latest/systemd.timer.html).

Manage only FlowBlox-owned units, use safe argument/escaping rules and expose failures.
Keep the task window and business model common. On systems without the selected scheduler,
report unsupported capability; do not silently create an independent in-process scheduler.

### Updates

Preserve platform-neutral detection, version/cache state, detached native CLI downloads,
notifications, options and maximum-latest-package retention. Extend release metadata and
package selection to include OS, architecture, package type and integrity information;
the current MSI-only assumptions cannot serve Linux unchanged.

Split the existing `IUpdateShutdownService` implementation into Windows/Linux variants.
Retain the shared shutdown listener/protocol under `FlowBlox.Core.Util.Updates`. Linux
process/service inspection and elevation must not use WMI, Windows identities or `runas`.
Account for managed timers restarting runners during update preparation; quiesce them
before replacement and restore their intended enabled state afterward.

Introduce `IUpdateInstaller` only at the actual package-install boundary. Windows keeps
direct MSI installation after the confirmed graceful shutdown. For an initial portable
Linux package, stage a versioned directory and activate it atomically, retaining rollback;
any finalizing helper must live outside files it replaces. Distribution-managed installs
must use their package manager and must not be overwritten by a portable self-updater.
Do not promise a generic silent Linux install without choosing a distribution model.

## Risk, effort and implementation handoff

| Work | Relative uncertainty | Cost control |
| --- | --- | --- |
| Simple views and dialogs | Lower | One view per iteration; reuse theme and adapter lessons. |
| Styled forms, Markdown and owner/focus handling | Medium | Verify actual interactions and package compatibility early. |
| ProjectPanels | High | Preserve graph logic and current rendering structure first. |
| Generated property UI and custom editor integration | Highest UI risk | Final cohesive group with explicit behavior matrices. |
| Scheduler, services, credentials and native assets | High platform risk | Small OS providers and tests on real target environments. |

Do not estimate the entire migration from XAML line counts or promise a percentage of
automatic conversion. After several representative view iterations, record actual effort,
reusable infrastructure and remaining dependency groups, then update the estimate.

An implementation request should identify the selected view/group, its current callers,
the expected native route and acceptance scenarios. It must state whether platform runtime
work is in scope. Read accumulated learnings first and append only verified new findings.
If tests or required parity are incomplete, report that explicitly and leave the item open.
The final outcome is one native UI, not two permanently maintained UI stacks.

## Final source-tree handoff (after view parity)

Keep this as the final migration step, after remaining native routes and acceptance tests:

1. Inventory original-to-native source pairs, including split adapters, resource owners and
   XAML-to-AXAML replacements. Preserve original filenames and relative folders where the
   native framework does not give a concrete reason to differ. Preserve resource key and
   translation ownership; avoid leaving renamed duplicate resources behind.
2. Move the retained WPF UICore and retired WinForms host into a consistent `legacy` tree.
   Update their references explicitly if they remain buildable as migration references.
3. Move native UICore into the original `FlowBlox.UICore` project location. Fold the
   temporary Shared project's classes and resources into this final UICore and remove
   the Shared project, linked compile items and project references. The final active
   tree must have one source for every component; Shared is not a permanent UI layer.
   Update solution/project references, namespaces, XAML bindings, resource identifiers,
   build scripts and tests together. Preserve native Avalonia conventions such as `.axaml`.
4. Inspect the complete original-to-final diff with Git rename/copy detection. Git derives
   renames from content similarity, including after `git mv`; a move command alone does
   not guarantee the intended presentation. Record source mappings for heavily rewritten
   files that cannot be shown reliably as a rename. Do not mix unrelated reformatting into
   this handoff. Compare ViewModels, views, factories and resource translations explicitly.
5. Build and rerun affected Windows/Linux acceptance suites from the final tree. Remove
   active WPF references only after native/custom/extension routes are accounted for.

The project moves and Shared consolidation are implemented on `linux-port`. See
[the handoff](migration-learnings/017-source-tree-handoff.md) for verified paths and remaining platform work.
