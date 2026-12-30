# 010 - Native task management

Date: 2026-12-03
Status: Native Windows UI workflows verified; Linux scheduler and OS command model remain open

## Scope and retained behavior

FlowBloxTaskManagementWindow is native and the active main-menu caller uses it. Its original
business model remains at its original source path as FlowBloxTaskManagementViewModelBase.
Task items, input parameters and option override models compile once in Shared. Thin adapters
handle file selection, directory/log opening and closing; the original scheduler contract,
runner request generation, validation and session analysis are retained.

The original toolbar order, semantic icon colors and action placement are preserved: Apply
is a toolbar action; the footer contains only Back. Use the common DialogHeader, dialog-footer,
LightBlue surfaces and compact shared 15 DIP tab headings. Do not add footer actions during a port.

DateTimeEditor combines native CalendarDatePicker and TimePicker; its TwoWay value retains
the date, time and DateTimeKind. It uses SetCurrentValue so edits do not replace the binding.
The task uses the same editor for schedule dates and DateTime input parameters. It has not
yet replaced the generic property's existing calendar editor.

DesktopFileEditor preserves the existing choice between the configured editor and system
application. It uses the native generic selection service and asynchronous application messages.
Do not silently replace that choice with an embedded viewer. Process arguments stay structured.
The empty task-directory fallback now uses GlobalPaths.UserDataDirectory and Path.Combine.
The broader migration of existing Windows-specific option defaults is still outstanding.

## Evidence and confirmed test corrections

--native-hosted-only=tasks passes nine real Windows desktop assertions in two workflows:

- Local project selection; dirty Run/Apply availability; native date/time and interval editing;
  lazy input parameter loading/editing; Apply writes the real runner request and stays open;
  Run/Stop update state; option-grid edits persist; existing response/log files produce session status.
- Owned native Project Space selector; exact remote project identity in the runner request;
  staged task removal applies to the scheduler and clears selection-dependent commands.

MemoryTaskManagementService isolates the test from the Windows scheduler and runner process.
Only synthetic projects, request files and logs below TestResults are written. No real task
is registered, executed or stopped. The real OS file picker and editor launch remain unverified.
Report and reviewed screenshot: TestResults/remaining-native-tasks.

Wait for a tab's visual row/editor before calling BeginEdit; model collection population is
earlier than native template realization. Scroll the row into view and focus the grid. A fixed
delay proved unreliable. Capture ownership while the child is open: Avalonia clears Owner on
close, so testing Owner after accepting a dialog incorrectly reports an ownership failure.

Both native UI Core and Windows host compile with --no-restore. The shared extraction exposed
an internal SetAvailableOptionKeys caller in retained ProjectExecutionWindow; the existing
method is now public so both assemblies can reuse it without duplicating option logic.

## Explicit remaining platform work

This UI port does not implement Linux scheduling. TaskManagementProvider still requires a
registered OS service; WindowsTaskManagementService remains the active implementation.
The concept requires LinuxTaskManagementService with FlowBlox-owned systemd user services/timers,
explicit startup/daily/interval behavior, failures and real Linux verification. Do not claim
that the isolated UI tests establish scheduler correctness or Linux support.

The shared Input File/Shell Execute OS command migration is also still open. Follow the
[single PlatformCommand/TargetOS design](../platform-neutral-avalonia-migration.md#input-files-and-shell-execute-shared-os-selection):
Fixed Windows/Linux entries, manually maintained commands, no OS dropdown or runtime
translation; select on the execution host; idempotent Windows import for legacy commands.
Selecting cmd.exe versus Bash in the existing executor alone does not implement that design.

Continue with remaining custom/execution/vault/example dialogs, then the interaction matrix
and final source-tree handoff from iteration 007. Shared remains temporary until that gate.
