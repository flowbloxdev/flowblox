# FlowBlox.Avalonia.IntegrationTests

Separate executable runner for the Avalonia/WPF desktop integration checks.
All assertions, UI input simulation, reference-image rendering and report generation
live in this project. The application does not reference or ship this runner.

This is deliberately not an MSTest/xUnit test project. It runs the actual Windows
desktop application on an STA thread and executes the checks inside its UI
lifecycle. Checks are grouped in `InteropSmokeTest.cs`, `HostedFocusSmokeTest.cs`
and `WorkspaceBehaviorSmokeTest.cs`; they do not appear in the Test Explorer or
run through `dotnet test`.

## Running

Use `--native-options-only` for the first native UICore view. Two workflows cover the actual menu route,
creation, editing, validation, tree selection/filtering, command availability, placeholder insertion,
Boolean/password editors, protected persistence, dirty close, system-option restrictions, reset and deletion.
The runner selects a separate `native-options-data` directory before application initialization, so these
checks never use the developer's option file. It captures native PNGs plus the retained WPF baseline.
The focused checks include real pointer hover, aligned action icons and transparent tree-chevron hit areas.
Use `--native-views-only` for About, execution index, dashboard visibility, grid settings, generic selection,
example prompts, unused required fields, notification settings and the transaction monitor.
It uses the same isolated configuration setup and records its results in `smoke-result.json`.
Use `--native-hosted-only` for all nine native workspaces, with one fresh synthetic project per view, native
screenshots and isolated options. Focus one panel with `=problems`, `=fields`, `=subflows`, `=runtime`, `=library`,
`=objects`, `=tests`, `=assistant` or `=project`. `=docking` reuses the native floating/persistence checks.
System clipboard checks are explicit `=fields-clipboard` and `=library-wire` filters; current Windows reads fail
with CLIPBRD_E_CANT_OPEN. They are open platform checks, not passing assertions in the normal view suite.
The graph and library are both native; no built-in workspace needs the old WPF OLE bridge.
The final hosted suite passes 92 assertions, the separate graph-state suite five, and native docking eleven.
The final Options run passes 23 logical assertions before its real pointer-hover check hits a Windows lock-screen
window. Its report deliberately stays failed until an unlocked desktop can repeat that check.
Reuse control evidence for later views; normally add only one or two workflows for each view's own behavior.
The grid pilot edits actual checkbox/dropdown cells and checks commit-before-save; the modeless monitor checks
background refresh, reuse, context-menu binding and event cleanup. These are Windows desktop checks.
See [cumulative UI feature coverage](../docs/migration-learnings/ui-feature-coverage.md) before repeating
these control checks for another view. Keyboard/IME, scaling and Linux desktop checks remain separate.

```powershell
dotnet build FlowBlox.Avalonia.IntegrationTests --no-restore
& .\FlowBlox.Avalonia.IntegrationTests\bin\Debug\net10.0-windows10.0.19041.0\FlowBlox.Avalonia.IntegrationTests.exe `
  TestResults\native-options FlowBlox.Build\data\example_project\Recursion.fbprj --native-options-only
```

Use `--workspace-surfaces-only` to inspect the card-free loading overlay and the six LightBlue docked views.
It activates Component Library, Managed Objects, Field view, AI Assistant, Problems and Tests in their native hosts,
checks that their outer margins paint opaque white, and saves each content view plus `loading-without-card.png`.

Use `--gradient-background-only` for background banding checks at 100% and 150% display scale. It renders before/after
PNGs directly from the shared dashboard brushes, checks palette preservation and narrower constant-color bands,
and verifies that repeated frames do not shimmer. Images are written as `gradient-before-100.png`,
`gradient-after-100.png` and their `150` equivalents.

Use `--notification-options-only` with the direct runner command for generic notification actions/options and the
downloaded-update install-on-exit switch. It uses synthetic update/shutdown services and saves preferences in a test
subdirectory. Checks cover command reentry and failure recovery, option rejection, control order, persistence and
keeping immediate installation available. `--updates-only` additionally exercises real local download transport.

To open a local project, run the Project Panel automatic layout command, save it through the application and close:

```powershell
.\FlowBlox.Avalonia.IntegrationTests.exe <results-directory> <project.fbprj> --layout-save
```

The runner uses an editable working copy, checks the original for concurrent changes and copies the saved project back.
It does not upload the project. The result is written to `layout-save-result.json`.

For notice-only maintenance, edit `Notice` first and use `--save-only`. It skips automatic layout and saves an application
working copy, verifying the saved notice and that saving preserves the initialized graph. The source definition stays intact
to avoid carrying unrelated normalization changes from opening older projects into a notice-only upload.
The report includes `AutoLayout: false`; this mode does not execute or upload the project.

From the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-FlowBloxAvalonia.ps1
```

The script builds this project, starts its executable, enforces a 60-second timeout,
and verifies the process exit code and JSON report. An interactive Windows desktop
is required. Use `-Configuration Release` or `-ProjectFile <path>` to override the
defaults.

For direct execution after building:

```powershell
dotnet run --project FlowBlox.Avalonia.IntegrationTests -- "FlowBlox.Avalonia.IntegrationTests\TestResults" "FlowBlox.Build\data\example_project\Recursion.fbprj"
```

Results, layout files and images are written to
`FlowBlox.Avalonia.IntegrationTests/TestResults` by default. The runner uses an
isolated workspace and a copy of the supplied project, skips interactive startup
and online services, and returns a nonzero exit code if a check or startup fails.
A second run reuses the isolated saved layout to exercise restoration at startup.

For focused Quick Start checks, append `--quick-starts-only` to the direct runner command.
This opens every registered Quick Start from Help without a configured target, navigates both AI Prompt pages,
and writes `ai-prompt-quick-start-1.png` through `ai-prompt-quick-start-2.png` into the result directory.
The Quick Start image checks also cover wheel zoom, the 400% limit, slim scrollbars,
left/middle-button capture and release, fitting with Home and resetting zoom on page changes.
They write `quick-start-image-fitted.png` and `quick-start-image-zoomed.png`.
The same mode opens Local AI setup from a real property transaction in English and German,
checks ownership and overwrite defaults, and writes `local-ai-setup-in-property-window-en-US.png`
and `local-ai-setup-in-property-window-de-DE.png`.

For focused property editor checks, append `--field-selection-only` to the direct
runner command. This runs the real desktop lifecycle and checks explicitly enabled field
buttons, scalar selection/unlink, password and combobox editors, grid cells and Project Space project cards
without running unrelated authentication and workspace checks.
Use `--list-view-edit-only` for the focused Split separator row regression. It edits and saves
the generated separator dialog, verifies visible cells and selection, checks cancellation and
clearing Special, and confirms changes remain in the parent property transaction.
It writes `split-separator-list-after-edit.png`.

`ProjectSpaceCardsChecks.cs` uses prepared projects without remote API calls to verify card selection, version details,
mouse-wheel scrolling and opening with Enter. It writes `project-space-cards.png` alongside the desktop report.

`ConnectionPreviewChecks.cs` checks toolbar and temporary Ctrl+Shift connection gestures during a real rejection message box.
The gesture must release mouse capture and hide its preview before the message appears, including subsequent mouse movement.

The reference to `FlowBlox.Avalonia` is one-way. `InternalsVisibleTo` permits the
runner to inspect internal application state without introducing public test APIs.
The shared desktop startup path accepts hosted-session settings; the normal
application keeps its interactive defaults and standard per-user workspace.

## Component assistant

For native generic property rendering use `--native-hosted-only=properties` (50 assertions).
It covers scalar conversion and drafts, repeated dependencies, generated grids with recycling,
association actions, nested Apply/discard, dynamic choices, grouped enums and code insertion/Undo.
Use `--native-hosted-only=properties-compat` separately for 20 retained WPF assertions after
shared resolver/transaction extraction. Run desktop suites sequentially.
The synthetic property fixtures temporarily isolate deep-copy protocols below the supplied
result directory and restore the original option without saving user configuration.
The properties filter now includes 38 parent/nested dialog workflows in addition to the
original 50 factory assertions. Generic production PropertyWindow routes are native;
custom WPF factories remain a compatibility boundary. Use `property-dialogs` separately
for those 38 workflows and `property-deletions` for the 13 TableReader dependency checks.
See [the findings](../docs/migration-learnings/007-remaining-views.md).

The small-dialog suite now passes 46 assertions, including native input-file Ctrl+F,
local command execution, multi-delete/read-only, generation and Local AI setup. Its
CSV command writes only below the result directory; Local AI prepares the bundled script
and provider but does not execute/download a model. `--native-hosted-only=assistant`
passes 13 assertions including the native debug window, live refresh and filter popup.
Use `--native-hosted-only=accounts` for 37 account/Project Space/extension assertions
against a synthetic loopback HTTP endpoint. No production account/email/provider is used;
temporary option overrides restore without saving credentials. Project Space publication checks
inspect the actual ZIP package; extension checks cover metadata and installation configuration
without loading plugins or restarting. See [iteration 009](../docs/migration-learnings/009-catalogs-and-dialog-layout.md).

Use `--node-styling-only` to render synthetic FlowBlocks in normal, selected,
reference, running, disabled, warning and error states. The desktop check verifies
selection/runtime visibility and stable node dimensions, and writes
`node-styling-states.png` with its report. It does not execute external flows.

Use `--component-assistant-only` for a synthetic desktop check covering expansion/collapse,
working-copy updates, history navigation, fresh chats and cancelling the editor.
It also writes `assistant-opening-timings.json` with property-window construction,
first-open synchronous work, time until dispatcher idle and reopening time. Fixed test
delays are excluded. Initialization phases are recorded in the application log.
For history-size profiling, place synthetic history files in the result directory's
`assistant-history` subdirectory before starting the test; real chat files are not needed.

`--component-assistant-live` additionally runs the configured assistant, checks its regex against
an independent extraction from a real page, commits the editor, and saves the sample flow via
Project Panel layout/save. Supply `FLOWBLOX_COMPONENT_ASSISTANT_URL`,
`FLOWBLOX_COMPONENT_ASSISTANT_PROMPT` and `FLOWBLOX_COMPONENT_ASSISTANT_EXPECTED_PATTERN`.
The expected pattern's first capture group supplies the expected values. This opt-in check
uses the current provider and temporarily isolates chat histories in the result directory.
It accepts one-time research-skill approvals only when their input contains the supplied URL.
It writes `regex-result.json`, screenshots, a transcript and `smoke-result.json`.

## Full assistant project live check

`--assistant-project-live` creates an empty project in the desktop app, submits a task through the project assistant,
opens Session Usage, and saves the resulting project through Project Panel automatic layout/save.
Set `FLOWBLOX_ASSISTANT_URL`, `FLOWBLOX_ASSISTANT_PROMPT`, `FLOWBLOX_ASSISTANT_EXPECTED_PATTERN`
(first capture group contains expected values), and `FLOWBLOX_ASSISTANT_OUTPUT` (a new XLSX file).
The runner compares workbook cells with an independent extraction from the page. It isolates histories,
uses the configured provider, and accepts research confirmations only when their inputs contain the supplied URL.
It writes usage details, screenshots, the transcript, extraction results and `smoke-result.json`.

Use `--native-hosted-only=tasks` for nine task-management assertions in two workflows.
They use an in-memory scheduler, synthetic local/remote projects and real runner-request files
below the result directory. No OS task or runner process is started. See
[iteration 010](../docs/migration-learnings/010-task-management.md) for platform gaps.

Use `--native-hosted-only=test-definition` for nine assertions covering the native production
editor route, transaction actions, expectation commands, Core test execution and read-only state.
It captures an original WPF screenshot baseline for row/icon comparison.
Use `--native-hosted-only=component-assistant` for eight offline assertions covering the native
PropertyWindow rail, scoped tool updates, detached settings, diagnostics and context renewal/disposal.
This native check does not invoke a paid provider or verify Chat.IsBusy transitions. The older
`--component-assistant` mode above still exercises the retained WPF editor.
See [014](../docs/migration-learnings/014-test-definition.md) and
[015](../docs/migration-learnings/015-component-assistant.md) for exact evidence and remaining gates.

Use `--native-hosted-only=guidance` for ten assertions in two native Quick Start workflows,
including image zoom/pan, step navigation and isolated completion persistence. It captures the same
original WPF/native browser guidance for comparison. `--quick-starts-only` now runs the native manual
Help/image workflow without changing onboarding options. Prerequisite queue tests live in
`FlowBloxTest/Notifications/ExecutionEnvironmentPrerequisiteQuickStartTests.cs`; they await native dialogs.
See [016](../docs/migration-learnings/016-popup-guidance.md) for the portable resource boundary and gaps.
