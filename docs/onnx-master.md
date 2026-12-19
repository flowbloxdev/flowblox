# ONNX master and inference clients

See the [ONNX Runtime and GenAI update concept](concepts/onnx-runtime-update.md) for the planned provider and packaging changes.
The [ONNX model benchmark record](onnx-genai-model-benchmarks.md) documents the measured basis for the Qwen and MiniLM presets used in Project Space flows.

The root FlowBlox runtime owns one ONNX master for its execution tree. The root and every
descendant use the same `OnnxInferenceClient` to submit typed requests to the master over a local
named pipe. The master runs independently of the flow scheduler, so it can serve a child
request while the root is waiting for that child.

```mermaid
flowchart LR
    Root[Root flow] --> Client[ONNX inference client]
    Child[Child or grandchild RunnerHost] --> Client
    Client -->|Named pipe| Master[ONNX master in root process]
    Master --> Models[Resident models and inference adapters]
```

The calling flow resolves fields, prompts and model paths. The master owns the native model
instances and runs the inference. The client delivers the result to the calling flow, which
updates its fields and continues execution. Adapters cover GenAI, extractive question
answering, embeddings, context selection and text classification.
Open **Set up local AI** in the properties of an ONNX block or the local embedding provider. Setup creates a
managed reference to the bundled Python script, sets the model folder and provisions the model at the next
run using the global ONNX provider. To add a script independently, use **Add distributed script** in
**Manage input files**. The project keeps the source script name separately from its editable local path.

## Model lifetime

- The master starts on first use or when the root hands its endpoint to a child.
- A request reuses the resident instance for the same model kind, execution provider, resolved
  model directory and package metadata. Directory aliases such as junctions are resolved before
  lookup. Each GenAI request still uses a fresh generator.
- `AI.Onnx.MaxResidentModels` applies to the whole execution tree. It defaults to `2`. Higher
  values keep more models loaded, and `0` means unlimited. At capacity, the master disposes
  the least recently used model before loading another. This is a count, not a memory budget.
- Inference runs one request at a time regardless of the residency limit. Finishing a child
  disconnects its client. Finishing the root stops the master and disposes its retained models.
- GenAI models load on first execution by default. Enable `PreloadModel` on a block to load
  its model at runtime startup through the same client. If a child is the first caller, the model still opens at the root.

## Provider selection and prompt prefill

- New installations leave `AI.Onnx.Provider` empty. Local ONNX execution requires an explicit selection.
  A saved `Default` option from an earlier release resolves to `CPU`.
- Standard installations offer the ONNX provider benchmark at startup and under Tools. Opening the dialog
  starts the benchmark. Stop requests a cooperative shutdown of the current Runner Host, and Start runs the
  comparison again. The dialog displays all four providers, including unavailable candidates, and marks the one
  with the lowest total time. Users can select any provider that completed both workloads and apply it with or
  without an immediate restart. `AI.Onnx.ProviderBenchmarkStatus` records a completed benchmark or a skipped
  reminder. A provider change takes effect after a restart.
- The benchmark passes the provider as a runner option override and opens a fresh Runner Host for each
  candidate. Each candidate runs the same utility project with the bundled classification and GenAI workloads.
  Runner Host passes the model location from the distributed data directory as a project input field.
  Each branch measures its workload, including the initial model load, with UTC timestamps and a date-time
  difference in fractional seconds. The project output contains both durations and the recommendation uses
  their sum. Small synthetic models can rank providers differently from production models.

The original synthetic classifier exposed a null read in the OpenVINO 1.23.0 execution provider
while creating its session. The failing graph included a separate attention-mask branch that cast
and expanded an all-ones mask. The fixture uses unpadded input and omits that redundant branch.
An isolated `Unsqueeze` test initialized successfully with the same provider.
- CPU, DirectML, CUDA and OpenVINO each have a separate GenAI prefill chunk size in application
  options. The default is 512 tokens, and 0 disables chunking for that provider. CPU appends chunks
  from managed code. GPU providers pass the chunk size to native GenAI.
- `AI.Onnx.OpenVinoCacheEnabled` defaults to `true` and stores compiled OpenVINO models and GPU kernels for
  reuse by new sessions, including GenAI, embeddings, QA and classification. Cache files can use several
  gigabytes per model. Set the option to `false` to disable caching. `Paths.OpenVinoCacheDir` defaults to
  `$Options::Paths.LocalAppDataDir\onnx\openvino-cache`. The cache can reduce compilation time on later
  model loads. Its contents can be removed between runs and OpenVINO will recreate them as needed.

## Context selection strategies

**Select context (ONNX)** uses **Prefer source coverage** by default. When several sources supply
eligible windows, the block considers the highest-scoring window from each source first, ordered
by relevance. It then considers windows directly adjacent to those first choices within the same
source, followed by any remaining windows in score order. With only one eligible source, it sorts
all windows by relevance. **Highest relevance first** sorts all windows together across sources.

Configure **Source separator** to identify boundaries such as a marker between emails or attachments.
Both strategies honor the minimum score and the soft character budget, retain the configured source
headers, and return selected text in its original order. A character budget can still omit sources
or passages, so selection cannot guarantee complete evidence for totals and counts.

The reranker scores overlapping windows from the original text. Add **Compress text** downstream
if the next consumer needs compact output or whitespace normalization.

See the [context selection diagram](onnx-context-selection.md)
for scoring, source boundaries and benchmark results.

FlowBlox leaves ONNX Runtime session thread counts at their runtime defaults. GenAI model
packages can also declare session settings in their own configuration.

## Requests, logs and errors

The master listens on a private same-user pipe. Each child inherits the root endpoint and a
run-scoped registration token. RunnerHost receives the token via its process environment.
The protocol uses versioned, length-prefixed JSON messages with explicit request and response
types. Disconnecting a client cancels its request. Native operations release the execution
gate after they return or finish cancellation.

The calling runtime receives progress and diagnostic messages. The root also records messages
from child processes. Inference errors return the original exception type and diagnostic
details, including the remote stack. Setup failures use the caller's existing prerequisite
notification handling.

To confirm reuse across processes, find a `Loaded model` entry whose `client` PID differs from
the master PID. Compare its instance ID with the later `Reused model` entry. A `Closed model`
entry with that ID identifies disposal. A capacity eviction can close a model earlier.

The synthetic tests cover root and child requests, reuse, eviction, progress, errors, cancellation
and root shutdown. The separate-process test sends the first request from another PID and
verifies that the root reuses the same instance after the child exits.
