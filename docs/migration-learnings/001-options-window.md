# 001 - OptionsWindow and native project scaffold

Date: 2026-12-02
Status: Open - Windows functional workflows verified; full visual/DPI/keyboard acceptance pending.

## Scope and baseline

- First selected view: `FlowBlox.UICore/Views/OptionsWindow.xaml`, its code-behind, two Options ViewModels, command and resource dependencies.
- `FlowBlox.UICore.Avalonia` targets `net10.0`, references Core/AIAssistant/Shared, uses existing Avalonia 12.1.4 and adds no new package family.
- `FlowBlox.UICore.Shared` compiles the existing Options ViewModels once. Their source and namespaces remain in place; WPF excludes those two sources and references Shared.
- Linked existing English/German resources have one editable source. The neutral resource marker resolves strings through `FlowBloxResourceUtil`.
- Active host route: `AppWindow.itmOptions_Click` awaits the native owned window. Existing WPF OptionsWindow remains available as a reference.
- Prior entries: none. Read the migration concept and feature coverage before the next iteration.

## Acceptance scenarios and evidence

Two workflows in `NativeOptionsWindowChecks.cs`, executed by the existing desktop integration runner:

1. Real menu opens native owned window; add/select an option; edit and reject an empty name; insert a placeholder over a selection;
   apply/rename/persist; filter case-insensitively; capture native and WPF baseline.
2. Select Boolean and persist it; select Password, mask and persist through existing secure storage; cancel then confirm dirty close;
   protect system metadata; cancel/confirm reset; delete a custom option and verify its persisted removal.

The fixture uses synthetic `Migration.*` options. `--native-options-only` selects an isolated data directory before
the application creates `FlowBloxOptions`; the normal developer configuration is not used.

## Verified findings

- Binding both TreeView.SelectedItem and each TreeViewItem.IsSelected TwoWay cleared selection during creation.
  Retain only the TreeView.SelectedItem binding; bind expansion independently. The final desktop workflows passed.
- Avalonia's AutoScrollToSelectedItem replaces the manual WPF tree-container traversal and dispatcher callback.
- Command CanExecute affects IsEffectivelyEnabled; IsEnabled can remain true. Test the effective UI state.
- Framework-free ICommand with explicit CanExecuteChanged works for both frameworks. No WPF CommandManager is required for these two commands.
- The existing SetDetailValue helper raised PropertyChanged for the helper's name. Forward CallerMemberName so consumers receive Name/Value/etc.
- Native TextBox.PasswordChar supports normal TwoWay binding. The WPF PasswordBox synchronization code is unnecessary.
- Standard ComboBox suffices for option types and placeholder choices. This verifies selection/binding, not popup keyboard/search behavior.
- Code-created dialog controls have no XAML namescope. Test them through the visual tree; do not add production namescope plumbing only for tests.
- Reuse existing MDI SVG resources and the host's single-path geometry parser. Full-width localized toolbar labels overflowed the narrow tree column;
  native PathIcon buttons with localized tooltips/accessibility names restore compact layout.
- Avalonia build telemetry attempted to write its buildtasks.log outside the workspace. The build succeeded with permitted profile access;
  do not change output directories or application paths to work around that sandbox restriction.

## Validation evidence

- Native project build: `dotnet build FlowBlox.UICore.Avalonia --no-restore`.
- Desktop runner build: `dotnet build FlowBlox.Avalonia.IntegrationTests --no-restore`.
- UI command: see the integration test README, `--native-options-only`.
- Reports/screenshots: `TestResults/native-options/smoke-result.json`, `native-options-edit.png`, `native-options-password.png`, `wpf-options-baseline.png`.
- Native FrameworkReference evaluation contains only Microsoft.NETCore.App. Shared/native target net10.0 without UseWPF.
- Windows desktop run: 2 workflows, 19 passing assertions, runner exit code 0. Native build: 0 warnings/errors.
  Desktop runner build: 0 errors; one pre-existing obsolete Bitmap.Save warning in NotificationBarPreview.cs.
- The local Avalonia 12.1.4 package manifest declares MIT. No editor, grid, Markdown or other new dependency family was added.

## Completion and next iteration

- Parity accepted: not yet. The native route is active at the user's request; functional scenarios pass on Windows.
- Intentional native replacements: Fluent ComboBox/ToggleSwitch/TextBox and PathIcon instead of MahApps/WPF controls.
- Remaining visual differences: standard native title bar, Fluent input/selection/focus appearance, simplified header and compact native prompt/picker layout.
  LightBlue content and dark confirmation/error surfaces are preserved; visual equivalence across DPI scales still needs review.
- Still open: real keyboard/default/cancel/Tab navigation, IME, clipboard, larger option collections/popup search,
  equivalent Windows scaling checks and Linux desktop execution. Do not infer these from screenshots or binding tests.
- Linux runtime blockers remain outside this view: GlobalPaths bootstrap uses LOCALAPPDATA, and protected storage uses Windows DPAPI.
- Next bounded views should add missing feature coverage, for example AboutWindow (read-only dialog) and a confirmation/form view.
  Keep the first few iterations broader; later use one or two workflows for view-specific behavior and newly introduced features.
- Generic property rendering remains the final large group. Prefer data-driven descriptors/editor templates if they fit Avalonia;
  retain domain annotations/validation and do not mechanically reproduce WPF factories.
