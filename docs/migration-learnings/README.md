# Avalonia migration learnings

Read this index, relevant entries and the
[migration concept](../platform-neutral-avalonia-migration.md) before each migration run.
Follow repository conventions. These files are persistent implementation knowledge for
subsequent Codex/developer iterations; do not rely on conversation memory.

## Workflow

1. Select the smallest remaining view by behavior and dependency closure. Keep property
   rendering, PropertyWindow and AvalonEdit integration in the final UI group.
2. Define baseline behavior and UI acceptance before editing. Port one bounded view/group.
3. Run meaningful UI tests and real desktop checks where required. Correct differences
   until behavior and appearance meet the defined parity criteria.
4. Create an entry using [the template](_template.md), then add its link to this index.
   Record failures and their confirmed fixes, not speculative framework advice.
5. Mark acceptance complete only when the required tests and parity checks pass. An
   incomplete attempt remains explicitly open and records the next action.

Use filenames such as `001-view-name.md`. Keep an entry concise, specific and useful to
the next implementation. Prefer a failing scenario and its solution over a work diary.
Separate confirmed repository behavior from hypotheses requiring verification. Do not
include private projects, credentials or user-specific project-space identifiers.

## Implementation entries

- [001 - OptionsWindow and native project scaffold](001-options-window.md): Windows desktop workflows verified; full visual/DPI/keyboard acceptance remains open.
- [002 - Native UI foundations](002-native-ui-foundations.md): shared LightBlue action buttons, central/owner-specific icon resources and reuse of the asynchronous application message service. Read before styling another native window.
- [003 - Small native views](003-small-native-views.md): About, execution index, dashboard visibility and grid settings; native host routes, shared logic and passing Windows workflows.
- [004 - Selection views and grid pilot](004-selection-and-grid-pilot.md): typed selection, example prompts, checkbox/dropdown editing and a live modeless transaction monitor; package review and confirmed migration fixes.
- [005 - Hosted views](005-hosted-views.md): all nine built-in hosted views native; shared graph/assistant logic, 92 Windows assertions, source/final screenshots and confirmed harness corrections. ProjectPanel/Runtime retain DarkStyle/petrol. Pause boundary reached; hardware/clipboard/Linux acceptance stays explicit.
- [006 - Property rendering](006-property-rendering.md): native resolver, descriptors, scalar/choice/association/collection/split/code factories; original shared transaction workflow. 50 native and 20 WPF compatibility assertions pass. Parent PropertyWindow routes and remaining editor dependencies are still open.
- [007 - Remaining dialogs and interaction acceptance](007-remaining-views.md): ongoing native PropertyWindow/FieldSelection/Toolbox/EditValue/deletion dialogs, real owner/centering workflows, runtime read-only, dynamic TypeElement tabs and graph regression checks. Full remaining-view port and final source-tree handoff are still open.
- [008 - Input files, account and diagnostic dialogs](008-input-account-and-diagnostic-dialogs.md): native inspection/generation, execution approval, Local AI setup, diagnostic cards, input-file management, account and Project Space metadata/version dialogs. Shared original logic; 46 small-dialog, 13 assistant and 11 loopback account/metadata assertions pass. Larger administration/execution/custom-editor groups remain open.
- [009 - Catalogs and shared dialog layout](009-catalogs-and-dialog-layout.md): native Project Space browsing/publication and extension catalog/administration/forms; central original-style headers, full-width content and shared footer layout. 37 loopback account/catalog assertions plus affected dialog/property regressions pass. Task/custom/execution groups remain open.
- [010 - Native task management](010-task-management.md): original shared task/runner/session logic, native scheduling and input controls, owned Project Space selection; nine isolated Windows UI assertions pass. Linux scheduler, option defaults and shared OS command model remain open.
- [011 - Configured filesystem paths](011-filesystem-paths.md): central post-resolution path normalization, active consumer audit and 82 targeted Windows regressions; real Linux acceptance remains open.
- [012 - Vault and example selection](012-vault-and-examples.md): native menu routes, shared original Vault logic, protected persistence and discard handling; nine Vault checks and three example-selection checks pass.
- [013 - Execution and empty states](013-execution-and-empty-states.md): native execution/output routes, password reveal, shared original empty-state presentation and passing Windows workflows.
- [014 - Test-definition editor](014-test-definition.md): native production route, original dataset rows/icons, shared execution and transactions, compact central table fonts and nine passing Windows assertions.
- [015 - Component assistant](015-component-assistant.md): native transaction-scoped rail, retained conversations, owned settings/diagnostics and eight offline Windows assertions; live busy-state acceptance remains open. Popup guidance follows in 016.
- [016 - Popup guidance](016-popup-guidance.md): native Quick Starts/setup popups, portable PNG resources, original completion semantics and Zoom/Pan; ten Windows UI assertions and five prerequisite unit tests pass. Linux guidance text and explanation continuation remain open.
- [017 - Source-tree handoff](017-source-tree-handoff.md) records the project moves, the final built-in dialog routes and Windows verification from the new layout.
- [018 - Avalonia-only desktop](018-avalonia-only-host.md) records the removal of the WPF host, the native extension contract and the Windows regressions.
- [UI feature coverage](ui-feature-coverage.md): cumulative, evidence-based feature inventory and remaining gaps. Read before choosing tests for the next view.

## Test effort and reuse

- Examine the first few views more thoroughly to establish reliable Avalonia patterns. Maintain one cumulative feature list rather than repeating a general control suite per view.
- Normally keep one or two workflows per later view. Cover its own state changes, persisted effects and new interaction risks; reference existing evidence for unchanged shared controls.
- A verified native ComboBox does not verify every custom dropdown, data source, keyboard path or validation rule. Record the exact tested scope and platform.
- Recheck shared behavior when its implementation or package version changes, or a regression makes it necessary. Do not repeat broad checks solely because another view uses the same control.
- Preserve framework-free logic; prefer native Avalonia controls and data-driven templates. For the future generic property UI, assess descriptors and editor DataTemplates before deciding whether any WPF factory structure is useful.

## Agreed guardrails

- New native UI lives in `FlowBlox.UICore`, without referencing the legacy WPF project.
- The Windows host owns temporary WPF/native switching and interop.
- Reuse domain and AI services; keep shared UI logic single-sourced where practical.
- Follow the small-to-large view order and the UI-test/parity completion gate.
- Preserve FlowBlox look and feel, localization, shortcuts and model-change behavior.
- Select only reviewed dependency versions/licenses; package names do not prove compatibility.
- Keep Windows working at every accepted step; Linux support requires real Linux validation.
