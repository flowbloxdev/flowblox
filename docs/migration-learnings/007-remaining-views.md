# 007 - Remaining dialogs and interaction acceptance

Date: 2026-12-03
Status: Open - ongoing port; the remaining dialog inventory is not complete

## Native property dialog group

PropertyWindow now owns the existing shared PropertyView transaction model. The host routes
generic component/managed-object editing and nested object editing to it; custom WPF factory
contracts remain a temporary fallback. Native FieldSelection uses the original source discovery
ViewModel, linked once after replacing its window dependency with a completion callback.
Toolbox likewise retains its original ViewModel/repository/DTOs and original resource files;
presentation visibility is Boolean and the retained WPF view uses its existing converter.
EditValueWindow is native and the graph's name-entry route is switched.

`NativeDialogHost` centralizes `ShowDialog<bool>(owner)`, icon inheritance and CenterOwner.
OwnerService selects the nearest visible owned window. Keep this small service while the
application still has mixed child windows; native ownership does not require an alternative
window manager. WpfModalScope is a temporary mixed-host compatibility boundary.

## Confirmed findings

- Block external closing during an awaited commit, but allow Save's own successful close.
  The first native implementation blocked both; the real ManagedObjects creation workflow
  caught it. Apply keeps the transaction open; Back after Apply still reports committed changes.
- Dynamic, code-created action controls are found through the visual tree in tests, not the
  XAML namescope. Wait for deferred TextChanged validation before invoking a native Save button.
- Runtime-state tests can queue workspace activation. Wait for the editing state to clear and
  drain pending dispatcher work before activating the next hosted view.
- The existing Regex.xshd incorrectly nested Regex elements inside Rule. Both editor loaders
  expect the Rule's regex as its text. Fix the original single-sourced resource, rather than
  swallowing the loader exception or providing a divergent native definition.
- Ctrl-click deselection must not start a drag for the now-unselected node. Its omission in
  the native graph caused a missing drag-origin dictionary entry on pointer release. The
  multi-selection UI workflow now protects the corrected guard.
- Avalonia control Name is immutable after styling. Keep a stable association-cell name and
  update its classes, content, tooltip and automation name for Create/Edit state instead.
  Recycled grids can retain hidden duplicate visuals; tests select the visible cell.
- A grid row's constructor context must include the owning component. FieldElement creation
  from a TableReader mapping row uses its parent reader's compatible constructor, retaining
  Source and Field0/Field1 naming. Item factories still take precedence.
- Observe referenced objects and FieldElement name events for association display refresh,
  including explicit field names whose source prefix changes. Do not mark model refresh dirty
  or add another collection observation pipeline to the existing collection model.

## Verified workflows so far

Windows real-host runner, synthetic fixtures, actual native owned windows:

- Property enum popup and Apply/Save action popup; successful changes enable commit.
- Attached running runtime: text remains selectable/read-only, mutation buttons are disabled,
  and attempted adapter writes do not modify the model.
- ManagedObjects hosted Create -> FileObject Save -> hosted-list refresh; FileReader Connect
  -> native selection; association Create -> type selection -> nested property Save. Dialogs
  have the correct immediate owner and center. Cancelling the parent rolls back nested creation
  while retaining the separately saved file. The `.xlsx` path is configuration only, not a
  spreadsheet parsing/execution claim.
- Regex Toolbox: isolated user JSON and option paths; select snippet -> native code editor
  and working-copy update, original unchanged. No user toolbox writes.
- FieldElement -> TypeElement: Text hides the DateTime group; DateTime exposes the DateFormat
  editor; repeated DateTime/Text transitions refresh tabs without modifying the original field.
- ProjectPanel: routed drag/connect/pan/copy/paste/undo/redo, native name dialog, Ctrl+A,
  Ctrl+Right with the original directional rule, Ctrl-click add/remove, context-menu index
  editing and badge refresh/Undo. Existing menu/focus checks also pass (41 assertions).
- The new dialog filter currently passes 38 assertions, including field-name propagation,
  TableReader creation/deletion/Undo and native content format/document/Cancel/read-only.
  The combined run now passes all 88 native assertions (50 factory and 38 dialog checks),
  followed by all 20 retained WPF compatibility assertions.
- ManagedObjects' seven hosted selection/action/read-only/delete/Undo assertions pass after
  central LightBlue density changes. Tree headers/simple lists/read-only grid rows share a
  26-DIP metric; input grids keep automatic heights. Card shape is central; owner-specific
  semantic colors remain local. Header and glyph hit surfaces stay separate.
- Keep LightBlue presentation readable in one entry point, `Styles/FlowBloxTheme.axaml`:
  palette/metrics, density, surfaces/editors, button states and semantic actions. Shared
  `flowblox-panel` replaces repeated pale frame definitions in Options, ManagedObjects
  and Tests; `flowblox-card` supplies padded content surfaces. Panel padding/margins and
  domain-specific colors remain local. The central-style regression run passes ManagedObjects
  (7), Tests (7), Assistant (9), native properties (88) and WPF compatibility (20).
  ManagedObjects' compact rows and shared frames were also inspected in the screenshot.

Reports are under `TestResults/remaining-property-window` and
`TestResults/remaining-project-basics`. Use `--native-hosted-only=property-dialogs` for the
new dialog workflows without repeating the original factory suite; `project` for graph basics.
The central-style regression reports are under `TestResults/central-style-*`.
FieldSelection's direct native selection workflow also passes: confirmation is disabled
without a selection, and accepted selection retains field identity and chosen Required state.

## Outstanding authorized work

- Continue from [008](008-input-account-and-diagnostic-dialogs.md) for the next accepted groups:
  input files, account dialogs, assistant diagnostics, inspection/generation, Local AI setup
  and Project Space metadata/version forms now have native routes and passing Windows workflows.
- Finish production property callers, ComponentAssistant/custom editors, footer option parity,
  popup guidance and the remaining project-list/publishing/execution/extension dependencies.
- Complete the remaining native inventory and one or two relevant workflows per view; reuse
  verified common control coverage. Keep the LightBlue vs DarkStyle boundary.
- Property-change/ownership cases now being exercised: single-result derived field names and
  explicit field-name preservation after source renames; TableReader mapping-grid field creation,
  owner-local Field0/Field1 names and Create-to-Edit transitions; referenced-field row deletion
  and reader-FlowBlock deletion with native dependency confirmation and Undo. Keep the original
  deletion analysis/action architecture; do not replace reference analysis with UI-only checks.
- Final interaction matrix: separate runtime running from assistant external-project editing;
  verify all former hosted views' editing policy, toolbar actions and Actions dropdowns,
  focused/floating-window shortcuts, a small synthetic CSV-to-XLSX flow, start/end events and
  restoration of command availability. A paid/live provider run has not been performed here.
- Final structural step only after parity: move WPF UICore and WinForms into `legacy`, put
  native UICore in the original location, fold Shared into final UICore and remove the temporary
  project. Preserve source/resource structure where useful and review rename-detected deltas.
  See the final source-tree handoff in the migration concept. This step is planned, not done.
