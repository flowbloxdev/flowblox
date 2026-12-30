# 003 - Small native views and Windows host adapters

Date: 2026-12-02
Status: Windows functional checks passed; wider DPI/keyboard/Linux acceptance remains open.

## Views and routes

| Native view | Existing logic kept | Active route | Evidence |
| --- | --- | --- | --- |
| AboutWindow | Shared existing AboutViewModel, metadata formatting, English/German resources | Host About menu awaits native dialog | Open/back/owner, local logo resource, screenshot |
| ExecutionIndexWindow | Non-negative integer contract, -1 unset sentinel; caller's existing change action/undo path | WPF ProjectPanel uses IExecutionIndexDialogService and host NativeEditorDialogs | Reject negative input, Save zero, remove, Back |
| ManageDashboardWindow | Shared original DashboardSectionVisibility model, host draft creation and persistence | Host ManageDashboard button awaits native result | Back discards, Save changes actual section visibility |
| ProjectPanelGridSettingsWindow | Existing ViewModel compiled once in Shared, validation and options/project persistence | WPF ProjectPanel uses IProjectGridSettingsDialogService and host NativeEditorDialogs | Minimum-width failure, Save dimensions/toggle, Back discards |

`--native-views-only` passes 12 assertions. Reports and four native screenshots are in `TestResults/native-views`.
The desktop runner builds with 0 errors; its existing obsolete Bitmap.Save warning remains outside this change.
No generic property-rendering or editor architecture has been changed.

## Reusable findings

- Keep viewmodels with framework-free state in Shared rather than copying their behavior. Link the original resource source
  into neutral resource markers; use explicit neutral and `.de` resource entries so linked culture suffixes are preserved.
- The About logo is actually window-specific: its resource dictionary is included locally and links the existing PNG.
  Common Back/Save/selection images remain central.
- Native dialogs invoked from WPF need a host adapter with WpfModalScope. The portable library has no WPF reference;
  the WPF caller only sees a small neutral async interface. Keep old WPF routes as fallback for hosts without the registration.
- Capture the target object before awaiting an editor. Apply the result through the original change action, rather than
  writing a second undo implementation in the native view.
- Dashboard dialog order differs from rendered dashboard section order; hidden/empty sections may be absent from the latter.
  Match test interactions by technical section name, never by assuming the first toggle edits the first rendered card.
- Grid settings must reject binding conversion errors before calling TrySave, otherwise the previous valid bound integer
  could be saved while invalid text is visible. Domain minimum validation remains in the existing ViewModel.
- A public parameterless constructor can initialize XAML without inventing a domain project. Assign a real ViewModel only
  from the constructor that receives the domain model, and guard an unconfigured designer instance before Save.

## Next dependencies

- Continue with remaining small selection/confirmation/forms before large runtime/Assistant/ProjectPanel workspaces.
- Views embedding generated properties or AvalonEdit remain in the final UI group. Keep file/command OS variants,
  secure storage, scheduler capabilities and GlobalPaths bootstrap as explicit runtime prerequisites, not UI-only claims.
- Task management must use the execution host OS and the shared Windows/Linux command applicability model from the concept;
  do not implement a Linux scheduler lookalike or silently run Windows commands on Linux while only porting its view.
