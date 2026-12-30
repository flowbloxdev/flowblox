# 004 - Selection views and bounded grid pilot

Date: 2026-12-02
Status: Windows functional workflows passed; full keyboard/DPI/Linux acceptance remains open.

## Views and routes

| Native view | Existing logic kept | Active route and evidence |
| --- | --- | --- |
| MultiValueSelectionDialog | GenericSelectionHandler, typed DisplayItem identity and original ViewModel | File-edit selection awaits IGenericSelectionDialogService; selected item, empty disabled state and cancellation verified. Property-factory callers remain WPF until their parent migration. |
| DemoPromptsWindow | Original loading, language fallback, sorting, metadata and command logic | Assistant command awaits IDemoPromptsDialogService; explicit selection enables Use, returns exact prompt and closes; Back discards. |
| UnusedRequiredFieldsWindow | Existing property commit/removal pipeline and original FieldElement instances | PrepareCommitAsync awaits IUnusedRequiredFieldsDialogService; actual grid checkbox, partial header state, bulk selection, result identity and cancellation verified. |
| ManageNotificationsWindow | Shared original load/save/reset/OnAfterSave ViewModel | ProjectPanel awaits INotificationSettingsDialogService; actual dropdown editing, commit-before-save and confirmed Reset verified. Reset immediately applies defaults and stays open, matching WPF. |
| TransactionMonitorWindow | Shared original history/entry models and localized formatting | Existing factory selects ITransactionMonitorWindowService; one modeless owned instance, background updates, context-menu clear and event cleanup verified. |

The focused Windows runner `--native-views-only` now passes 31 assertions across nine views.
The Options group was rerun after shared style/grid changes and passes 24 assertions.
Reports and screenshots: `TestResults/native-views` and `TestResults/native-options`.
The integration build passed with no errors and the existing obsolete Bitmap.Save warning.
No generic property-rendering architecture was introduced or ported.

## Reusable findings

- Share existing framework-free ViewModels instead of copying them. Replace a direct Window dependency with a completion
  callback, and Dispatcher with an Action<Action> supplied by each UI. Keep registry/domain services unchanged.
- When moving a ViewModel into Shared, WPF XAML that constructs it explicitly must specify `assembly=FlowBlox.UICore.Shared`.
  A matching namespace alone does not resolve a moved CLR type. ManageNotificationsWindow failed to compile until this was corrected.
- Native dialogs called from WPF complete asynchronously through the host adapter. Change caller helpers to Task-returning methods
  and await them through the whole chain; do not retain an async void helper that callers cannot await.
- A DataGrid template edit is not necessarily committed when Save runs. Notification Save explicitly commits the active row before
  invoking the original save command. The test changes the live ComboBox and saves while it is still editing.
- Context menus have a separate popup tree. Assign the monitor menu's DataContext explicitly to the same ViewModel and verify
  its command after opening. Do not assume every binding inherits through a popup.
- A live modeless view needs event cleanup on Closed and a disposed guard for already queued refresh callbacks. The background
  transaction test verifies updates arrive before close and do not mutate the disposed model afterward.
- Tree glyph size and hit area are independent: keep the original 12 x 12 DIP glyph inside a transparent 20 x 20 DIP control.
  The corner InputHitTest passes. This establishes hit coverage, not the cause of every subjectively missed physical click.

## Dependency review and decision scope

- Pilot package: [ProDataGrid 12.1.0.6](https://www.nuget.org/packages/ProDataGrid/12.1.0.6), MIT.
  Its package metadata targets Avalonia >= 12.1.0; the application remains pinned to Avalonia 12.1.4.
- Dependencies ProDataGrid.FormulaEngine and ProDataGrid.FormulaEngine.Excel 12.1.0.6 are also MIT, checked in the exact
  NuGet nuspec metadata. Adding the package required one restore; subsequent builds use --no-restore.
- The package exposes Avalonia.Controls.DataGrid and its Fluent.v2.xaml theme. Include that theme once through shared native styles.
- Three bounded scenarios now work: checkbox editing with bulk state, a dropdown editor with explicit save commit,
  and a live read-only monitor with a context menu. Screenshots were inspected at the current Windows display scale.
- The official Avalonia DataGrid fallback has not been runtime-compared. These results support continuing the ProDataGrid pilot;
  they do not establish full generic-grid parity or finalize the property-rendering architecture.
- Dynamic columns, validation, row add/delete/reorder, keyboard editing and nested property transactions still require their own
  representative checks when their actual views migrate. Do not duplicate the already proven checkbox/dropdown workflows per view.
- Original MDI assets retain their Apache 2.0 asset license; the upstream code license is MIT. Keep the included license notices
  when redistributing owner-specific SVGs as well as shared action SVGs.

## Next boundaries

Continue small forms/selection views before larger runtime, Assistant and ProjectPanel groups. Views embedding generated
properties and AvalonEdit remain in the final UI group. Task management, command/InputFile OS applicability, secure storage,
GlobalPaths and real Linux execution remain explicit platform work; Windows-native view tests establish none of those.
