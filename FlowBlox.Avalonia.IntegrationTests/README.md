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

Use `--project-state-only` to check independent hybrid save groups, dirty title markers, Conflict/RemoteChanges colors,
localized semantic MessageBox sections and preservation of the active project when source selection is canceled.
It also checks an actual revision-aware source chooser and snapshot restoration while save checkpoints advance.
It writes `project-state-conflict.png`, `project-state-panel.png`, `project-state-message.png`, `project-state-chooser.png`
and `smoke-result.json` in the results directory.
The projects and remote observations are synthetic; this mode does not publish to Project Space.

Build with `dotnet build FlowBlox.Avalonia.IntegrationTests -c Release -p:FlowBloxPortable=true`
and run the resulting executable with `<results-directory> <example-project.fbprj> --portable-only`
for portable checks. This uses synthetic GitHub responses and the actual desktop lifecycle:
release-link-only notifications, real 15-second expiry, manual recheck, absent portable assets,
prereleases, older versions and transport failures. It also checks movable data defaults and
localized ONNX rejection before model loading for QA, GenAI, compression and embeddings.
Build again without `FlowBloxPortable=true` before running installer-update checks.

Use `--dashboard-local-variant-only` with the direct runner command to check the local hybrid confirmation
for the shared interactive PS opening boundary. Synthetic files in the configured project directory exercise discovery in subdirectories,
display of local working names and relative paths, full-path tooltips, the Project Space GUID, and opening/close actions.
It loads local edits from the working file, checks cancellation and excludes stable files and projects outside the configured directory.
Screenshots are saved as `local-variants-<count>-<action>.png`. Stable-only local files do not trigger a dialog.
The Project Space action preserves the original shortcut for existing cached retrieval; `ProjectSpaceContentCacheTests` covers cache reuse.
No remote API is called.
The same mode checks that both PS menu commands ask for project-switch confirmation first. Declining preserves the
active project; accepting continues selection without unloading it. Canceling a later chooser also preserves it.
The opening service raises BeforeOpen exactly once for a committed local/remote/stable request and never for cancellation;
its host consumer finishes closing before the loader starts. A committed load failure leaves the dashboard.
Recent PS entries reuse the chooser, and the central opener loads selected local edits once.
Explicit stable selections bypass local working discovery.

Use `--project-space-save-only` for save-dialog checks with a synthetic loopback API. Owned working projects offer Update;
foreign projects and stable versions offer only Create new project. The existing missing-GUID recovery is also checked.
PS Save As additionally verifies that the active project and desktop host clear their local paths, retain the new PS GUID,
and preserve the original project and sidecar files. All API requests use a synthetic loopback server.

Use `--workspace-surfaces-only` to inspect the card-free loading overlay and the six LightBlue docked views.
It activates Component Library, Managed Objects, Field view, AI Assistant, Problems and Tests in their native hosts,
checks that their outer margins paint opaque white, and saves each content view plus `loading-without-card.png`.
The AI Assistant check also restores synthetic context usage at 25%, 50%, 75%, 100% and above capacity,
captures `assistant-context-*.png`, and verifies that a fresh chat clears and hides the usage ring.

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

The runner uses an editable working copy, checks the original project and sidecars for concurrent changes, and copies
the saved project, dependencies and local checkpoint metadata back together.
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

Use `--node-styling-only` to render synthetic FlowBlocks in normal, selected,
reference, running, disabled, warning and error states. The desktop check verifies
selection/runtime visibility and stable node dimensions, and writes
`node-styling-states.png` with its report. It does not execute external flows.
The same mode checks ProjectPanel value search, text highlighting, empty results, selection preservation and scrolling
to distant nodes and rows inside their scrollable content. It saves `project-panel-search.png`.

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

## Browser regression tests

The separate MSTest suite in `FlowBloxTest` covers clicks after login with immediate
or delayed DOM changes, navigation and form submission, including duplicate-submission
checks. It uses its own loopback server on a free port, without Apache or local htdocs sites.
Chrome and a matching ChromeDriver must be available. Run from the repository root:

```powershell
$env:FLOWBLOX_BROWSER_TESTS = '1'
dotnet test FlowBloxTest/FlowBloxTest.csproj --no-restore --filter "FullyQualifiedName~WebClickAfterLoginIntegrationTests"
```
