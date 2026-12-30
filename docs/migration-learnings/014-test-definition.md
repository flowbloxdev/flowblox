# 014 - Native test-definition editor

The production property-dialog route now opens native `TestDefinitionView`. Original dataset
synchronization, validation, expectation operations and Core test execution remain in the original
`TestDefinitionViewModel.cs`, compiled once as a framework-free base. WPF and Avalonia adapters
only supply their dialog, dispatch and column presentation.

## Appearance and behavior

Keep the original dataset column order, target/required MDI markers and semantic colors.
Rows retain 3 DIP padding, 5 DIP corners and 1.5 DIP validation borders; invalid rows use
`#FFD05A5A` and `#18FCE8E8`. These semantics belong to this view. Central LightBlue styles
provide the header, footer, controls and compact table typography. ProDataGrid's independent
15 DIP cell default is overridden centrally through `DataGridCellFontSize` and
`DataGridColumnHeaderFontSize` (12 DIP), rather than individual generated text controls.

Preserve Expectations / Runtime Logs / Results order and show execution tabs only when relevant.
Back discards, Apply commits and renews the working copy, Save commits and closes. Read-only and
execution state guard both controls and commands. Existing asynchronous message services handle errors.
No-data hints use the central muted icon/text `EmptyState`, including separate result/log messages.

## Confirmed binding pitfall

A read-only TextBox still has a default TwoWay Text binding. Binding a converted expectation
collection summary without explicit OneWay attempted to write its formatted string back into the
collection; adding an expectation then appeared to do nothing. Use explicit OneWay for formatted
displays and explicit TwoWay only for actual editable values. `IsReadOnly` does not choose binding mode.

## Windows evidence

Nine assertions in two workflows cover the real production route, owned transaction, validation-row
presentation, Back/Apply/Save, expectation command availability, real Core execution/results/logs,
busy/reentry guards and read-only direct-command guards. A WPF screenshot baseline is captured from
the same synthetic fixture; native configuration and result screenshots were reviewed against it.
The typography follow-up is under `TestResults/test-definition-typography-final`.

Three existing test-definition unit tests, 90 native property checks, eight execution checks and
20 WPF property compatibility checks also passed during this port. Validation-color evidence sets
the UI validation flag explicitly; it does not claim a new end-to-end validation scenario.
Linux desktop and the remaining component-assistant/popup routes are separate unfinished gates.
