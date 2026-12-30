# 013 - Native execution, output and password presentation

Date: 2026-12-03
Status: Native production execution routes and targeted Windows workflows verified

## Retained execution behavior

ProjectExecutionWindow and ProjectOutputsView are native; both Dashboard launch/history callers
are switched. Reuse Core ProjectExecutions, input configurations, request protection, output
table formatting and list-paste rules. The window retains original input ordering, saved
configuration selection/reset/rename, option overrides, directories, polling, termination,
completion/warnings/logs and footer order (Close, Execute, Terminate).

Input editors use the same native property resolver/factories. Resolvers and binding contexts
are disposed when replacing them with read-only history or closing the window. Start runs
off the UI thread, guarded against repeated clicks and closing while launch is pending.
Read-only history also blocks option removal after selecting a row. Directory actions use
DesktopFileSystem; log selection uses the existing configured-editor/system-application choice.
Configured override roots normalize separators before Path.Combine.

ProjectInputConfigurationItem keeps its framework-free status/summary logic in Shared, with
only MahApps icon typing in the WPF adapter. All original resource files stay single-sourced.
Native outputs reuse ProjectOutputTable for single fields and dynamic dataset grids; opening
a cell preserves its full multiline value in the owned read-only content editor.

## Password and empty-state standards

PasswordValueEditor derives from native TextBox and uses PasswordChar, RevealPassword and
InnerRightContent. No second editor or password synchronization is necessary. Reveal is local
presentation, available for read-only history, and does not change secret text or IsPassword.
Changing away from and back to masked presentation resets reveal. Common icon toggle surfaces
use the central LightBlue hover/pressed styling and a separate rectangular hit area.

EmptyState is the shared control for empty lists, missing selection and similar quiet inline
messages. Match the original FlowBlox.EmptyState: AlertCircleOutline, 18 DIP, 10 DIP spacing,
13 DIP wrapping text and brush #8F98A3. No extra colored card/background. Palette and vector
image stay central; template lives beside DialogHeader in FlowBloxDialogStyles. Use it in
dialog bodies, hosted views, generated collection controls and split-editor empty details.

The TestDefinitionView port preserves its own dataset rows and status semantics:
3 DIP padding, 5 DIP corners and 1.5 DIP validation border; invalid flow blocks use #FFD05A5A
and #18FCE8E8. Preserve target/required markers, execution selection, filters and column layout.
These are owner-specific semantics, not generic DataGrid row styling. See [014](014-test-definition.md)
for the completed native route and Windows parity evidence.

## Evidence and confirmed corrections

- Native execution: eight checks in two workflows cover required input, protected preset
  persistence/reset/restore, list paste distribution, useful form width and empty suggestions,
  read-only history/password reveal and polling a synthetic completed response into Results.
- Native outputs: five checks cover single/multiple/empty/reset states and owned read-only content.
- Property regression: 90 checks, including local password reveal and remasking, pass.
- Empty-state regression: execution (8), outputs (5), tests (7), objects (7), fields (8), problems (6)
  and the affected generic properties (90) pass. Reviewed screenshots are under TestResults/central-empty-*.

Wait for queued row rebuilds after changing an input configuration before editing a list row.
The first test edited the replaced editor. Also use a deadline longer than the actual three-second
poll interval; the generic two-second property wait is too short for execution completion.
Create fresh test storage directories on rerun so previous presets/responses cannot affect results.

A native Expander's text header consumes considerable width for horizontal expansion. Keep
the saved-configuration sidebar's header compact and accessible through its tooltip/name.
An optional null choice is not a real suggestion: free inputs hide the dropdown when no real
choice exists, while selection-only controls retain their selector. Existing choice regressions pass.

No runner process, termination, OS file picker/editor or Linux execution was exercised by these
isolated workflows. Real runtime/interaction and platform acceptance remain separate gates.
