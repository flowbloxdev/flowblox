# ONNX master and inference clients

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
answering, embeddings, context selection, context compression and text classification.
The existing model download scripts still provision weights and tokenizer files.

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
- Existing GenAI preloads use the same client. Disable `PreloadModel` on a GenAI block to load
  its model on first execution. If a child is the first caller, the model still opens at the root.

## Provider selection and prompt prefill

- On the first provider initialization, FlowBlox prefers a usable CUDA installation. On Windows x64,
  it selects OpenVINO for an enabled Intel Arc adapter when the OpenVINO provider is bundled.
  Otherwise it uses CPU. Saved selections apply on subsequent starts.
- CPU, DirectML, CUDA and OpenVINO each have a separate GenAI prefill chunk size in application
  options. The default is 512 tokens, and 0 disables chunking for that provider. CPU appends chunks
  from managed code. GPU providers pass the chunk size to native GenAI.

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
