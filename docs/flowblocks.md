# FlowBlocks and execution

[Back to the README](../README.md#how-flowblocks-work)

## FlowBlocks

A **FlowBlock** is the basic executable unit in FlowBlox. Each block encapsulates an operation, such as reading table data, formatting text, calling web endpoints, or writing output.

FlowBlocks can define:

- Activation conditions.
- Required fields.
- Structured inputs and outputs, depending on block type.

## Input validation and notifications

`ValidationFlowBlock` checks valid input conditions with AND/OR and nested groups. Configure a detailed
`ValidationMessage` with optional field references and an Info, Warning or Error log level. It emits one
row with `Success`, `LogLevel` and `LogMessage`; successful validation leaves the text outputs empty.

`MultiValidationFlowBlock` checks an ordered list of validations, each with its own conditions and message.
The Validations tab uses the split list editor. Only failed validations contribute to the combined `LogMessage`,
with an optional heading and configurable separator. All validations are checked before reporting; one Error aborts
with the complete message. The node lists messages instead of condition details. Both validation blocks share
the same result and notification handling.
Notification overrides apply before reporting. Error failures retain the result row and abort execution;
Info and Warning failures keep `Success=true` and follow the runtime's warning behavior.

Runtime errors always abort execution. There is no configurable stop/abort-on-error switch.
The AI Assistant can inspect defaults and overrides with `GetNotificationSettings` and change or reset
individual keys with `UpdateNotificationSettings`, including multiple updates and batched tool calls.

## Dataset-driven execution

Flow execution is dataset-driven:

- If a source FlowBlock produces result datasets, each direct successor is invoked once per dataset.
- If the source produces no result datasets, successors are invoked once.
- Successors run in creation order unless an explicit execution index is set (starting at `0`).

Set an index through **Right-click FlowBlock → Set index**.

## Datasets and field propagation

Result FlowBlocks produce one or more datasets. Each dataset contains field values defined by the producing block.

For example, a `TableReader` with `FirstName`, `LastName`, and `Salutation` mappings produces a dataset for each input row. Successors receive these datasets one at a time.

Field values can be consumed through direct field references or fully qualified field names in text properties. Field propagation stays unambiguous along the invocation path, including deeper successors.

## Result block variants

| Pattern | Behavior |
| --- | --- |
| Result FlowBlock | Produces N results |
| SingleResult FlowBlock | Produces one result |
| Pipe FlowBlock | Transforms one input into one result |

## Multi-input combination

When multiple input FlowBlocks connect to a successor, FlowBlox combines datasets according to the configured input behavior. The default is **FIRST** (the first dataset from each incoming source). Use **CROSS** when a combinational Cartesian-product behavior is required. The successor is invoked once per resulting combined dataset.

Configure behavior for each incoming source under **Edit FlowBlock → Input**. Supported approaches enable scenarios such as taking the first dataset from source A, combining rows from sources B and C, or selecting the last dataset from source D.

## Iteration context

In multi-input scenarios, the iteration context determines when dataset combination and target invocation occur.

By default, FlowBlox resolves the context to the **first common upstream FlowBlock** across the incoming paths. Override it under **Input → IterationContext**.

The target FlowBlock executes at the end of **each individual iteration** of its iteration-context FlowBlock, after the connected input paths have finished processing the current dataset. It combines the input values according to the configured input behaviors and processes the resulting datasets before the next iteration begins. For example: process page 1 → extract its title, description, and author → run TableWriter; then repeat for page 2.

When every successor collects inputs, the producer hands off its complete result batch once per successor through
the scheduler. Its output fields remain pending until a consumer selects and applies a dataset, including its
preceding field values. This rule also applies to batches containing one dataset; a later sibling must not read
those pending fields as though a dataset had already been selected. Connect a dependent operation as a normal
successor when it needs the producer's selected output.

When dependent collectors or multi-input joins share a context, their queued processing runs after their upstream
producers have supplied the inputs for that iteration, including paths through intermediate blocks. This work
finishes before the next outer dataset begins. Receiving the first input alone does not execute a multi-input join early.

## ProjectPanel search

Press **Ctrl+F** or choose **Edit -> Find in project** to search the values displayed in FlowBlock rows, including names.
Search is literal and case-insensitive; labels, tooltips and undisplayed properties are excluded. Each matching row
counts as one result. The floating search bar shows the current result and total count. Use its arrows, Enter/F3 or
Shift+Enter/Shift+F3 to navigate; the panel and node content scroll to the active row. Matching text is highlighted,
and the active row and node receive a separate search highlight without changing normal selection. Close with X or Esc
to clear the highlights.

## Flow design patterns

**Sequential chain:** Connect dependent operations in a downstream sequence when each step needs the previous step's output.

**Stack pattern:** Connect several independent next FlowBlocks to a shared source to organize prerequisites or preparation tasks. This can improve readability and avoid excessively long horizontal chains.

