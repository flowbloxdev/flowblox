# Building FlowBlox flows

Use these guidelines when a developer asks for a new flow or changes to an existing one.
Read [AGENT_CONVENTIONS.md](../AGENT_CONVENTIONS.md) and follow the developer's current scope,
layout, verification and publication instructions.

## Solve the task in the flow first

Before changing application code, inspect relevant `.fbprj` examples in `FlowBlox.Build/data/example_project`,
existing local projects and the corresponding tests in `FlowBloxTest/FlowBlocks`. Check how they combine
blocks, field conditions, modifiers, managed objects and subflows. Reuse those patterns and verify the
result in the project. For example, assemble structured prompts with the JSON object, writer and output
blocks and pass the results to the existing prompt and system instruction fields.

Only add code for a concrete capability missing from the available components. Explain the gap and
keep the implementation reusable across projects. Keep business rules and example data in the flow.

## Make the graph explain the workflow

Give blocks names that describe their purpose.
Use branches for alternative processing paths and a common continuation for shared work.
Introduce modes only when they represent necessary behavior; remove obsolete planning and routing steps.

Give independent operations their own branches from the same upstream block. This applies when every branch
runs, for example when a benchmark runs separate ONNX workloads or several selectors read the same JSON.
Use a sequential connection when a later operation consumes an earlier result or requires its completion.
When the branches share a continuation, connect them to the block that performs the shared operation.
A Node can provide a common connection point when the flow has no block that already serves that purpose.

## Guard each branch once

Place the activation condition on the first block of a branch. A `NodeFlowBlock` can make that
entry explicit when the condition does not naturally belong to the first operation.
Keep `InheritRequirementsNotMet` enabled on downstream blocks so an inactive branch stays inactive.
Do not repeat the same mode check on every block or turn inheritance off throughout a linear chain.
Add downstream conditions only when an operation has an additional, independent requirement.

For example, connect a shared predecessor to two branch-entry nodes, each with its own condition.
Each node then leads to its branch's operations. This is clearer than linking both alternatives
sequentially and repeating their conditions on every operation.

## Merge alternatives explicitly

Use a Decision when the continuation needs one value from alternative branches. For example:

1. If the first branch's result has a value, use that result.
2. Otherwise, if the second branch's result has a value, use that result.
3. Otherwise, use an explicit fallback or handle the missing result.

At this merge, allow the inactive alternative to be empty. Configure requirements and
`InheritRequirementsNotMet` deliberately so a skipped branch does not suppress the common continuation.
Do not require both alternative outputs or repeat the branch conditions throughout the shared tail.
Document precedence when both branches can produce values.

## Respect datasets and iteration scopes

Distinguish per-record work from work over a collected corpus. Format each record, collect the records,
then run operations that should execute once over the complete collection.
Set a collector's iteration context to the enclosing scope that owns the iteration, rather than the
per-record formatting block. Verify that the shared continuation runs the intended number of times.

Keep automatic input behavior unless a specific join requires an override. Do not assign `Cross` to
every connection: it can multiply work or invoke expensive operations for partial collections.
For multiple incoming paths, choose input behavior and merge conditions together.
See [Selecting flow connections](graph-connections.md) and [FlowBlocks and execution](flowblocks.md).

## Keep reusable operations generic

Normalize content where its format is known, such as HTML at a website or mail-content boundary.
Preserve source identity and useful metadata through retrieval and context selection.
Keep budgets and model settings consistent across flows that share the same processing stage;
distinguish retrieval similarity, selection scores, character budgets and generation token limits.

Use reusable subflows for shared multi-step operations and managed objects for interchangeable algorithms.
Keep domain examples in prompts or synthetic fixtures; avoid domain-specific rules in general FlowBlocks.
Do not automatically migrate existing block types or add legacy handling without a compatibility requirement.

## Preserve the developer's working state

Read and fingerprint the current project before editing. Reread it after the developer saves or changes it,
and preserve their layout, configuration and local inputs. Store backups outside the configured project directory
when possible; automatic project discovery excludes directories whose names contain `backup`.

Update descriptions and notices only for behavior that changed. Keep real credentials and private source contents
out of shared project definitions, committed tests and documentation. Use local input data or Vault references.
Use synthetic checks for routing and merge behavior, and run external data/model tests only within the authorized scope.

Follow the developer's requested layout and publication workflow. For authorized Project Space uploads, publish new
dependencies first and use their GUIDs in callers. Follow [Project Space CLI](project-space-cli.md) for checkpoints
and upload handling; a successful upload is confirmation without a routine content re-download.
