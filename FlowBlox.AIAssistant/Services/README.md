# AI Assistant processing and context lifecycle

This is the control-flow guide for the FlowBlox AI Assistant. It explains how a user
request becomes model messages and tool operations, and how the conversation stays
usable as it grows. Configuration changes the limits; the processing phases below
remain the same.

## Main responsibilities

| Component | Responsibility |
| --- | --- |
| [AiAssistantService](AiAssistantService.cs) | Coordinates runs, rounds, history, summary updates, tool dispatch, run control, usage, and diagnostics. |
| [AssistantPromptBuilder](../Builder/AssistantPromptBuilder.cs) | Builds system instructions, session bootstrap, initial user prompts, and tool-response transcripts. |
| [AssistantChatRequestBuilder](../Builder/AssistantChatRequestBuilder.cs) | Selects recent history and renders it for the selected provider, including native tool-call history. |
| [AiProviderExecutor](AiProviderExecutor.cs) | Applies provider/model settings and executes an already prepared request. |
| [DefaultToolApi](../Tools/DefaultToolApi.cs) | Resolves requested tool names, applies execution policies, and invokes handlers. |
| [Compaction orchestration](AiAssistantService.Compaction.cs) | Runs the shared bounded compaction operation and the separate post-summary tool-result pass. |

## Runs and tool rounds

A run starts with `ExecutePromptAsync` for a user request and uses the current
session, or creates one. A session can span several user requests and be saved and
restored. A run can contain several model/tool rounds:

```mermaid
flowchart TD
    A[User request and session setup] --> B[Build system instructions and bootstrap]
    B --> C[Start next tool round]
    C --> D[Build context and determine summary boundary]
    D --> E[Merge older history if required]
    E --> F[Compact candidate summary if oversized]
    F --> R[Commit new summary and eligible retained system content together]
    R --> G{History successfully summarized?}
    G -- Yes --> H[Select remaining latest messages and compact oversized tool results]
    G -- No --> I[Rebuild context]
    H --> I
    I --> J[Execute conversation model request]
    J --> K[Parse response instruction]
    K --> L{Tool operations requested?}
    L -- Yes, nonfinal --> M[Dispatch tools and persist request/result pair]
    M --> C
    L -- No, or final --> N[Persist answer and finish run]
```

The first round sends the formatted initial user prompt. Later rounds continue directly
from the last tool result, without a synthetic continuation user message. Concrete
response-format correction feedback is sent as a user message and persisted unchanged
before execution, so subsequent requests preserve that message in their prefix. The
original user request and completed tool operations are already in history.
Bootstrap/system content is supplied on each request rather than stored repeatedly
as conversation entries.

`MaxToolRounds` bounds conversation-model iterations, not the number of individual
tool calls. Several calls, including a batch, can be handled in one round. The final
answer and response-format retries also consume conversation rounds. Summary and
compaction requests are separate model requests and do not consume additional tool
rounds. Reaching the round limit without a final response ends the run with an error.
The default round limit is 100.

## Initial instructions, bootstrap, and explanations

The service builds the main system instruction and a session bootstrap from the
[prompt catalog](AssistantPromptCatalog.cs) and embedded prompt templates. The
system instruction includes a compact capability hint in portable builds: local ONNX
FlowBlocks and embeddings cannot execute; remote AI remains available. This comes from
`ApplicationStateService` and remains stable for the process, without adding runtime messages.
The bootstrap contains the tool catalog, bootstrap contracts, workflow rules, type-alias guidance, and
routing information for additional explanations. Explanations designated as initial
guidance are included directly in that bootstrap; they do not need a tool round to
load them.

Tool contracts follow the same split: regular discovery, type inspection, snapshots,
FlowBlock/managed-object/field editing, connections, and basic project debugging are
included in full. They can be called directly without `GetToolDefinitions`.
Specialized operations (Skills, distributed data, input files, options, generators,
test definitions, and toolbox templates) are listed separately with short purposes;
load their contracts only when needed. A tool appears in exactly one group, as
declared by `ToolPurpose.IncludeContractInBootstrap`. Explanation routing likewise
lists only explanations that are not already included in the bootstrap.

Handlers and explanation declarations have an AssistantScope: All (the default),
Component, or Project. Scope is evaluated before initial/on-demand classification.
Inapplicable tools and explanations are absent from the current catalog; direct
and batch tool calls enforce the same scope. LoadExplanation also rejects keys
outside the active scope. Initial component guidance is declared with Component
scope and IsIncludedInInitialPrompt=true and is included by the normal bootstrap
builder, without a special preload path.

Skill guidance is split by operation: `explaining_skills` covers discovery in
Distributed Data or the session, parameter contracts, execution, and output inspection
in both scopes. `explaining_skill_project_editing` covers creation, intentional
adaptation, and the edit/debug/save lifecycle, and is available only in project scope.
Component mode retains Distributed Data discovery/reading and existing-Skill execution;
it does not expose Skill creation/editing or project-debugging instructions.

Component mode permits the current working copy, its reactive configuration and
owned managed objects, including result fields and TestDefinitions. General
managed objects, skill creation/editing, project debugging and Project Space
search are excluded. Existing skills remain inspectable and executable through
ExecuteExternalProject. TestDefinitions and generators may be configured;
RunGenerationStrategies remains restricted to the current FlowBlock. Incoming
ReferencedFlowBlocks may be changed, but outgoing connections and foreign
FlowBlock configuration remain protected. The component prompt requires a brief
user-facing explanation when a requested capability is unavailable.

`LoadExplanation` uses [Verbatim Context Retention](#verbatim-context-retention)
for on-demand guidance, through the same mechanism as static tool and type descriptions.

The initial user prompt includes the user's text, current editing/skill context,
and information about whether a project or component snapshot is attached. Snapshot
attachment is always hash-based: new or changed state is attached automatically;
unchanged state reuses the conversation's existing context. There is no attachment
configuration switch. Legacy configuration JSON containing that removed option
still loads, and serialization omits it. The same mechanism applies to component
working copies. Current attached JSON and successful snapshot responses are equally
valid state sources; choose project-wide or targeted component reads by scope and need.

## Tool catalog and on-demand contracts

The bootstrap groups scope-available tools into full core contracts and short-purpose
entries for on-demand contracts, as described above. Each handler's `ToolPurpose`
annotation supplies its purpose and `IncludeContractInBootstrap` classification.
Handlers that mutate project content override `ChangesActiveProject => true`, analogous to
`IsLayoutRelevantForAutoAdjustment`. Dispatch reads this handler property to track writes, including partial failures
and component transactions. The base handler defaults to false. This execution flag is separate from `ToolPurpose`
and does not add model-facing contract or prompt content.

`GetToolDefinitions(toolNames=[...])` retrieves one or several full contracts from
the same definitions previously rendered in the bootstrap: descriptions and argument
schemas are returned without shortening or rewriting. It applies the same current-scope
filter and tool-name resolution as dispatch. A request containing an unavailable name
fails before registering any partial result. Unknown names return the available names.

Before executing a non-bootstrap tool during an Assistant run, dispatch checks that
its contract is present in the context actually shown to the model: either selected
history or retained system content. This also applies to batch children and runs before
approval or side effects. Loading a definition and guessing its call in the same model
response is rejected; the model must read the result in the following round. Direct
programmatic Tool API calls outside Assistant execution retain their existing behavior.

Contracts use [Verbatim Context Retention](#verbatim-context-retention).
A contract outside the selected history without a retained system entry is fetched
in full again. New handlers must provide a short purpose annotation and their complete
`Definition`; include core contracts in the bootstrap and keep specialized contracts on demand.

## Message layout and history representation

Each conversation request is assembled in this order:

1. Main system instruction.
2. Session bootstrap, including applicable initial scope guidance.
3. One append-only sequence of retained explanations, type schemas, and tool contracts, in promotion order.
4. Conversation summary, if present.
5. Selected recent history entries.
6. Current initial user prompt or concrete response-format feedback, when present.

The persisted conversation has single user/assistant messages and
`AssistantMessagePair` entries. A pair stores the normalized assistant tool-request
instruction, its tool-response transcript, and provider-specific metadata. One pair
can contain several tool calls and results. Selection limits count persisted entries,
so one pair can expand into multiple model-side blocks.

For providers supporting native function-call history, a pair becomes an assistant
message with function calls and a tool message with associated function results. IDs
are generated consistently from the history-entry and call positions. Providers
translate these semantic messages into their native wire format. Other providers
receive the corresponding assistant/tool text representation.

The summary is represented as a user-compatible semantic message before recent
history. It is historical context rather than a new system instruction. The current
round prompt is appended only when present and persisted unchanged for future requests.

## Model responses and local tool dispatch

The model returns the structured response contract: assistant text, a final flag,
and requested tool calls. The response parser normalizes supported formats and can
use provider-specific parsing for compatible alternate output.

When a nonfinal tool instruction has an empty `assistantMessage`,
[AssistantActivityFormatter](AssistantActivityFormatter.cs) supplies a localized
description of its planned activities, including individual requests inside batches.
The service uses that text in the transcript and normalized history; provided model
text and the actual tool requests are preserved. This requires no additional model
request. Original model JSON remains available in the communication protocol when enabled.

- A final instruction, or an instruction without tool calls, completes the run.
- A nonfinal instruction with calls is dispatched locally through `DefaultToolApi`.
  Tools are not executed simply because they appear in historical native function
  messages; only the current parsed instruction initiates operations.
- Tool responses record success, results, errors, and logs. A tool failure is recorded
  as feedback for the next model round; it does not by itself force the whole run to
  end. Handler execution/approval policies still apply.
- Completed calls are serialized into a tool transcript and persisted with the
  normalized assistant request as one pair before the next round.
- An invalid instruction is recorded and receives one corrective format-feedback
  attempt on the next round. Another consecutive invalid response ends the run.
  Provider execution failures end the current run directly.

The principal handlers relevant to this lifecycle are:

| Handler | Effect on the conversation |
| --- | --- |
| `LoadExplanation` | Loads guidance into tool history; eligible content is promoted verbatim at the next successful context transition. |
| `GetToolDefinitions` | Loads complete tool contracts using Verbatim Context Retention. |
| `GetTypeKindsInfo` / `GetManagedObjectKindsInfo` | Return type metadata, or refer to metadata already available in the active context; successful full responses carry retention tags. |
| `GetProjectJson` / `GetComponentSnapshot` | Supply current state when the model needs inspection or verification. |
| `BatchExecuteToolRequests` | Groups handler operations while preserving each result and its retention metadata, including successful results from a partially failed batch. |

Other discovery, editing, execution, and debugging handlers use the same request /
response loop. Their domain-specific details are outside this guide.

Verification guidance favors execution and debugging tools. A debug target is a stop
boundary, not a new entry point or a resumable execution. TestDefinitions may be
proposed for useful, technically feasible partial verification, but creating or
configuring them requires an explicit user request or approval of the explained proposal.

## Selecting recent history and summarizing older entries

The context budget counts complete input size, including cached system content, and
reserves response capacity. Provider/model limits and measured usage can refine the
estimate. Cache discounts affect cost, not how much context the model can accept.
The default total budget is 128000 tokens, including the response reserve. With the
default 4096-token response reserve, up to 123904 input tokens remain, subject to the
selected model's limits. System, summary, history, and current-prompt tokens all count.

The request builder selects a contiguous recent window after the successful summary
checkpoint. `MaxLatestMessages` caps the number of entries; the available token
budget can reduce it. `MinLatestMessages` protects the newest entries even when their
estimated size exceeds the remaining budget. Defaults are 40 maximum and 4 minimum.
Retention never removes entries or rewrites their payloads. Existing history selection
and `MinLatestMessages` continue to determine which original entries remain active.

If selection leaves unsummarized entries behind, the service calculates a summary
target using the excluded range and `SummaryCompactionRate`. It merges the existing
summary with original messages in that range. Only a successful, nonempty response
advances `SummarizedMessageCount`. Failure, empty output, or cancellation does not
commit the proposed boundary. Summary input uses the
[Verbatim Context Retention](#verbatim-context-retention) availability inventory. It
instructs the summarizer to treat matching references as available content and correct
obsolete missing-schema/blocker claims in the existing memory. Original history entries
remain stored with unchanged roles, content, and tool-call associations.

The merge aims directly for `MaxSummaryTokens` (default 8000), using the same relevance
priorities as summary compaction: preserve active goals, constraints, unresolved work,
essential decisions and exact continuation details, regardless of age. Condense completed
work to outcomes, reasons and useful lessons. Current-task guidance determines relevance
but is not merged as new history. The existing structured memory sections and retention
inventory remain in use. Oversized results still pass through separate summary compaction
with the existing target ratio and bounded retry behavior; no hard truncation is applied.
Both operations display the localized "Compacting context..." status, while technical
request sources and diagnostics continue to distinguish summary merges from compaction.

The main conversation request is rebuilt after this work. The service also retries
necessary summary work when completing a run; a successful merge there uses the same
post-summary processing. It does not invent an additional conversation/tool round.

## Prefix-preserving context maintenance

Cache-critical: a normal tool/type request must not insert system messages before an existing conversation history.
Pending declarations stay in history until the established atomic summary/context transition. Only that transition may
append retained system content; the protected latest messages are the accepted cache-miss tail. Never rewrite earlier
responses or reorder the prefix to deduplicate metadata. This applies to every provider, including DeepSeek.

`AssistantChatRequestBuilder.BuildMaintenancePrefix` uses the same system/summary/history
renderer as ordinary requests, through the existing absolute history indexes. It includes
the old system messages and memory, followed by the older unsummarized range; protected
latest entries stay outside that range. No additional persistent request snapshot is needed.

`AssistantMaintenanceRequestBuilder` appends the existing summary instructions and retention
inventory at the end, without modifying the shared prefix. A stable maintenance exception
in the main system prompt permits Markdown for these internal operations while ordinary
Assistant requests retain their JSON contract. Maintenance never dispatches tool calls.
If a history result was previously compacted, its original source is appended as additional
summary input so prefix reuse does not sacrifice the original technical information.

A required summary compaction can continue that branch with the generated summary and
the existing compaction instructions. Prior requests are not mutated when adding their
responses. Tool-result compaction stays targeted and uses the same compaction engine.
Both operations remain conditional, with the existing one-attempt-plus-one-retry bound.

Each shared-prefix request must fit the input budget including response reserve. The
existing pricing calculator also compares its optimistic cache-read input cost with the
targeted request, including supported pricing tiers. If the shared request cannot fit or
is already more expensive even with cache hits, the targeted request is used. With unknown
pricing, a fitting shared prefix is preferred. This estimates input cost; it does not
guarantee a cache hit or include unknown cache-write charges. Provider usage remains authoritative.

The candidate summary, its checkpoint, and eligible retained contents are committed in
one locked transition only after summary/summary-compaction processing completes. Until
then auxiliary requests use the previous system prefix. Cancellation publishes none of
the staged summary or retention changes. A failed/empty summary does not advance its
checkpoint or promote pending content unless a separate successful summary compaction
changes the existing context. Original history and tool IDs stay intact.

## Separate summarization, retention, and compaction operations

| Operation | Trigger | Input and resulting change |
| --- | --- | --- |
| History summarization | Older entries no longer fit the selected recent window. | Merge original older history into the running memory and advance the checkpoint on success. |
| Verbatim Context Retention | A successful summary or summary-compaction context transition. | Copy eligible payloads into ordered system messages while preserving history; see the dedicated topic below. |
| Summary compaction | Existing memory exceeds `MaxSummaryTokens` (default 8000). | Shorten only that existing summary; do not consume additional history or move the checkpoint. |
| Tool-result compaction | A history summary merge has just succeeded. | Independently examine remaining latest messages and condense each tool result strictly exceeding `ToolResultCompactionThreshold` (default 4000 tokens). |

Tool-result compaction is a separate orchestration step reacting to successful
summarization, not an operation performed on every tool response or every round.
It runs after summary maintenance and the bundled retention transition, before the
rebuilt conversation request. A marker-based guard also excludes pending retained
results and any retained-content references that remain in mixed results.
Merely restoring a summary or compacting an oversized existing summary does not
trigger it.

Both compaction kinds reuse the same request builder and bounded execution routine:
one attempt and at most one corrective retry. The shared target ratio defaults to
0.5 of the relevant threshold. Only shorter, nonempty successful candidates are used;
there is no hard string truncation to enforce a target. A failed attempt leaves the
original or the best shorter candidate available. Technical completeness takes
priority over reaching the target exactly.

For tool results specifically:

- Never compact a result marked for Verbatim Context Retention, including a mixed batch
  containing protected content or its retained-content reference.
- Inspect other results separately, including multiple results in one message pair.
  A large aggregate does not cause small individual results to be compacted.
- Preserve original `AssistantRequest`, `ToolApiResponse`, and `CompleteMessage`.
  Store context-only replacements in `CompactedToolResults`, keyed by result position.
- Render replacements as explicitly marked compacted results in both text and native
  histories. Preserve roles, function names/arguments, call IDs, and associations.
- Keep structured status, error, and log fields verbatim when present at the result's
  top level. The compaction instruction also requires relevant execution outcomes,
  exact technical identifiers, error details, and ongoing debugging information.
- Do not compact ordinary user or assistant messages or the assistant side of a pair.
- Rebuild selection using the smaller projections. If more recent unsummarized
  entries now fit, inspect those too without pulling summarized entries back in.
- Persist projections alongside the originals and reuse them in later requests and
  after restore. Further changes are allowed only during another successful-summary
  pass, which rechecks the active result against the threshold.

## Verbatim Context Retention

**Verbatim Context Retention** is the shared token-protection mechanism for reusable,
static tool content. Repeated retrieval is treated as a signal that the summary or
selected history did not preserve enough usable detail. Retaining the full content
in system messages avoids further retrieval attempts and repeated processing of the
same descriptions. Explanations use the same mechanism proactively.

### Explanations: proactive retention on the first retrieval

`LoadExplanation` guidance qualifies on its first successful retrieval. The complete
guidance is immediately available in its tool result and copied into system messages
at the next successful context transition.
Explanations included in the initial bootstrap already reside in the static prefix.

### Type descriptions: retention on the second retrieval

`GetTypeKindsInfo` and `GetManagedObjectKindsInfo` share retention keys per declaring
type, including bases and nested metadata. The first response includes inherited
members. Later derived-type requests return new declarations and reference available
bases through `omitted`, including their history/system location. New overrides remain
included. Each reused declaration counts as another retrieval, so shared base definitions
qualify for retention even when the requested derived types differ.

The initial property list combines declarations across the hierarchy. Repeated names carry
`declaringType`; consumers use the most-derived declaration for the requested concrete type.
Base declarations remain available with their own attributes, including in the per-type cache.
Do not deduplicate declarations by property name across types.

Declared members are retained separately with references to their bases. At the existing
summary transition, repeated declarations and their required bases are published together;
ordinary metadata requests never change the system prefix. Pending definitions outside
selected history are sent again in full. Retrieval counts and declarations survive session
save/restore. Tests cover separate requests, batches, summary transitions and restoration.

### Scoped placeholder discovery

`GetPlaceholders` requires a non-empty `types` array. Supported sources are `Fields`,
`Project`, `Options`, `Vault`, `InputFiles` and `GenerationStrategy`; multiple sources
may be requested together, for example `{"types":["Fields","Vault"]}`. Missing,
empty or unknown sources are rejected. Only selected groups are returned; there is no
unfiltered default. Vault discovery returns reference metadata, never stored values.

### Tool API descriptions: retention on the second retrieval

Each contract returned by `GetToolDefinitions` is counted separately by canonical
tool name. The first retrieval stays in history, and the second qualifies the complete
description and argument schema for system retention. A successful summary alone
does not promote a once-requested contract.

### Shared implementation and lifecycle

All three cases use `AssistantRetainedContent`, `ToolHandlerUtilities` retention
registration/location lookup, and `AssistantHistoryRetention.Promote`. There is no
separate tool-catalog cache or promotion path. The single policy requires one retrieval
for `Explanation` and two for other retained content, including `TypeInfo` and
`ToolDefinition`. Only successful retrievals register markers; duplicate names within
one discovery request count once. Repeated requests in the same round or batch count
as separate retrievals.

Markers persist the key, exact content, kind, and result position. A repeat references
the preserved payload in current history or system messages instead of duplicating it.
Both pending payloads and retained content are protected from compaction.

`GetPendingPromotions` previews this same policy across the complete history, including
retrievals in the latest messages. The authoritative summary inventory includes existing
system content and pending promotions. Original payloads remain in summary input to
preserve prefix identity; the summarizer must omit duplicated static descriptions from
its output while keeping task-specific facts, decisions, errors, and diagnostics.

Eligibility is distinct from publication: eligible content is copied only at the
[bundled context transition](#prefix-preserving-context-maintenance), in event order
without regrouping by kind. In the meantime it remains available in tool history.
Location checks consider actually selected history and retained system content; if a
pending payload has left the active window, retrieval returns it in full again.
Guidance and tool contracts bypass generic type-alias string rewriting, preserving
their exact tested content in history as well as in retained system messages.

No message or payload is extracted from original history. A retained description can
temporarily appear in both system messages and selected history. This deliberately
accepts duplicate context tokens in exchange for stable history and call IDs. Normal
history selection eventually excludes older entries; no retention-specific index repair
or payload replacement is needed, including inside mixed or partially failed batches.

The history document saves that ordered list as well as remaining pending markers;
restore clones both and reconstructs the same content and retrieval counts.
Legacy `RetainOnSummarization` markers remain readable. Restoring local retained content
does not preserve the remote provider's cache lifetime.
Ordinary tool-result compaction still preserves its original transcript plus a
context-only projection; it does not rewrite original history.

Provider-specific cache activation and breakpoint placement are described in the
[provider caching guide](../../FlowBlox.Core/Models/FlowBlocks/AIRemote/Providers/README.md).

## Run control and diagnostics

Pause requests take effect at round boundaries; completed model/tool operations are
preserved. Staged user messages are drained into history before the next request,
including messages received while summary/compaction work is running. Stop uses
cancellation. Optional automatic layout adjustment follows layout-relevant edits at
pause/completion boundaries.

Model, summary, and compaction requests share usage/cost tracking, communication
status, and optional protocol logging. Auxiliary requests contribute to session cost
but do not replace the reported context size of the working conversation request.
Manually cancelled model requests without reported token measurements are excluded from session usage and cost
aggregation; they do not count as unpriced/incomplete requests. Reported usage is retained even when cancellation
occurs, and timeouts or other failures without a manual cancellation still remain explicitly unpriced/incomplete.
Exclusion means that these estimates cover measured requests, not that an aborted provider request was necessarily free.
Previously saved incomplete counters are not reclassified automatically, because aggregate history does not identify
which missing measurements came from cancellation.

The chat footer shows a context-usage ring once positive usage and an effective input
limit are available. It starts with the local request estimate; after the first measurement,
it holds the last measured usage through tool processing and subsequent requests until
new positive usage arrives. Smaller measured contexts, including after compaction, still
reduce the ring. The tooltip shows percentage and input-token counts against the effective budget
after response reserve and known model limits; cached tokens count in full. The arc is
capped at 100%, while the tooltip can show over-capacity usage. A fresh chat hides it;
restoring history restores its saved usage.

Debug/history views retain original messages; context projections determine what is
actually sent. Tests for these flows live in `FlowBloxTest/AIAssistant`, particularly
the service-context, summary-compaction, tool-result-compaction, retention, and
Anthropic serialized-request tests.

### Application diagnostics

Additional tracing is controlled in code by `FlowBlox.Core.Constants.TraceSettings.AiAssistantEnabled`. Enable it temporarily for diagnosis and disable it afterwards.
When enabled, application logs trace model requests by ID/source, duration, input/cache/output counts and output length.
OpenAI-compatible Assistant responses additionally report finish reason and reasoning-token usage when supplied.
Wire tracing additionally pairs HTTP request/response diagnostics by an ID and attempt number. It records the last four
message roles, block types/counts and text lengths, pending/unmatched tool-call counts, text blocks following tool results,
HTTP status, raw response block types/text length, stop reason and measured usage before SDK adaptation. It never logs
HTTP headers, URLs, arguments, message/Thinking text or signatures. This tracing is disabled by default; enable
`AiAssistantEnabled` only temporarily when diagnosing a problem.
Summary merge/compaction traces distinguish attempts, rejected empty results, cancellation, target sizes and committed history checkpoints.
Checkpoint traces include current/target active message counts, configured history limits and active-history token estimates.
All providers reject an otherwise successful response whose answer text is empty or whitespace. The common provider
base marks it as an empty-response failure and retains usage, metadata and the provider stop reason. The Assistant's
shared request boundary raises `AIEmptyResponseException` after accounting for reported usage, for working requests,
summarization and both compaction kinds alike. Empty output never triggers JSON-format correction or a compaction retry,
and never replaces existing content or advances the pending summary checkpoint. Ordinary transport/API failures retain
their existing handling. Error messages are localized and explicitly say when the provider supplied no stop reason.
Pricing traces report available rates, request pricing coverage and cumulative cost/savings, without message bodies or credentials.
Partial cost displays include only priced requests and retain explicit coverage for older unpriced requests.
Displayed cache savings and their percentage have a zero floor. Actual estimated costs still include cache-write
premiums. Savings are calculated from the accumulated session totals before applying that floor, so later cache
reads first offset previous write premiums. Unavailable measurements retain their existing unavailable display.
Tracing does not alter requests, prefix ordering, cache boundaries or the summarization policy.

Anthropic answer text is collected from all raw `text` blocks, independently of thinking metadata. Its `stop_reason`
and Chat Completions providers' `finish_reason` feed the same empty-response diagnostic. There is no separate empty
summary, Anthropic, or output-limit handling. Warnings contain no thinking text, message bodies or credentials.

### Output limits and context reserve

`MaxOutputTokens` is the shared Assistant API output limit for working, summary and
compaction requests. Its configurable default is 32768 tokens, including provider
reasoning and visible text. Known lower model output limits cap the requested value.
All providers receive this explicit limit, including Anthropic, whose API requires it.
`ReservedResponseTokens` remains independent and is used only for local input-context
planning; it is never used as an API output limit. Reasoning effort and measured
cost/token reporting are unchanged. Core request limits remain available to other AI callers.

### Transport retries

`TransportRetryCount` controls additional provider attempts after transient connection,
DNS lookup, or prematurely ended response failures. The Assistant default is 3 retries
(initial attempt plus up to three retries); 0 disables additional attempts. The shared
`AIProviderBase` applies increasing delays of 1, 2, 4, then at most 8 seconds, within the
original request timeout. Cancellation, authentication, invalid requests and exhausted
SDK aggregate retries do not trigger this additional retry loop.

Each retry emits an English status transcript such as `Transport error. Retrying (1/3)...`.
The final failure retains the full exception. Requests keep their original messages and
prefix order; tools are dispatched only after a successful model response. Missing usage
from a disconnected request cannot be reconstructed, and a final failed request continues
to mark the cost coverage incomplete.
