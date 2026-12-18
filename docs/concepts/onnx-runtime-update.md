# ONNX Runtime and GenAI update

**Status: Open.** Package versions and the runtime layout still follow the existing synchronization path.
The first implementation phase covers CPU, CUDA, and OpenVINO. DirectML migration is a separate follow-up.
The distribution goal includes all four providers.

## Current packaging and compatibility

[FlowBlox.Core.csproj](../../FlowBlox.Core/FlowBlox.Core.csproj) currently selects ONNX Runtime (ORT) **1.23.0**
and ORT GenAI **0.14.1**. [Sync-OnnxRuntimes.ps1](../../FlowBloxResources/Sync-OnnxRuntimes.ps1) reads those
versions, restores native packages from NuGet, and writes separate `onnxruntimes` and `onnxruntimesgenai`
directories and manifests. The GenAI directories contain another copy of the ORT binaries. The script compares
the GenAI package's declared minimum ORT version with the selected version for equality. See the [bundling reference](../../FlowBloxResources/README.txt).

For each provider and runtime identifier (RID), pin the managed ORT binding, native ORT runtime, managed and
native GenAI bindings, provider, and native dependencies as a tested set. Keep the GenAI bindings on the same
release. Read NuGet requirements as version ranges and use runtime tests to verify the selected combination.

| Provider | First candidate or follow-up | Compatibility to verify |
| --- | --- | --- |
| CPU | ORT **1.32.0** and GenAI **0.20.0**. | Verify native package coverage for the existing RIDs, including the current gap in GenAI coverage on macOS x64. The GenAI package declares ORT 1.32.0 as its minimum. [ORT package](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime/1.32.0) · [GenAI package](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntimeGenAI/0.20.0#dependencies-body-tab) |
| CUDA | ORT GPU **1.32.0** and GenAI CUDA **0.20.0**. | The standard NuGet CUDA builds use CUDA 13 and cuDNN 9. Verify the actual binaries and driver requirements for each shipped RID, and update the [CUDA hardware probe](../../FlowBlox.Core/Util/LocalAI/OnnxHardwareProbe.cs), which currently checks CUDA 12. Check CUDA 12.8 packages separately if that compatibility is needed. [GenAI CUDA package](https://packages.nuget.org/packages/Microsoft.ML.OnnxRuntimeGenAI.Cuda/0.20.0#dependencies-body-tab) · [CUDA requirements](https://onnxruntime.ai/docs/execution-providers/CUDA-ExecutionProvider.html#requirements) |
| OpenVINO | ORT **1.32.0**, GenAI **0.20.0**, and Intel OpenVINO plug-in **1.9.0**. | Pin the Intel plug-in independently. Its package advertises ORT 1.23.0 or later and includes the OpenVINO libraries. Verify device selection and both inference paths on the chosen set. [Intel plug-in package](https://packages.nuget.org/packages/Intel.ML.OnnxRuntime.EP.OpenVINO/1.9.0) · [Intel Quick Start](https://github.com/onnxruntime/onnxruntime-ep-openvino/blob/main/docs/QuickStart.md) |
| DirectML | Retain the current integration for now. Evaluate GenAI WinML **0.20.0** in a follow-up. | The standalone packages currently reach ORT DirectML 1.24.4 and GenAI DirectML 0.14.1. Windows ML ships its own ORT and includes DirectML. Verify explicit DirectML selection and compatibility with the actual WinML ORT and managed bindings. [ORT DirectML package](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime.DirectML) · [GenAI DirectML package](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntimeGenAI.DirectML) · [GenAI WinML package](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntimeGenAI.WinML/0.20.0) · [ORT versions in Windows ML](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/onnx-versions) |

The versions above are candidates based on published package metadata, reviewed on 2026-12-17. Check the package
contents, declared dependencies, and shipped RIDs when changing a pin.

## First phase for CPU, CUDA, and OpenVINO

1. Make the native ORT loader the single owner of the selected ORT binary in each process. Load GenAI on demand
   against that same binary. Use an explicit dependency-loading order and verify the loaded module paths, since
   copying identical binaries into both output directories gives each loader a different physical path.
   Microsoft's GenAI 0.20.0 C# tests register plug-ins through the shared `OrtEnv` before creating GenAI models.
   [FlowBlox inference backend](../../FlowBlox.Core/Util/LocalAI/Master/OnnxInferenceBackend.cs) · [Microsoft GenAI C# test](https://github.com/microsoft/onnxruntime-genai/blob/v0.20.0/test/csharp/TestOnnxRuntimeGenAIAPI.cs#L2357)
2. Update the sync script, runtime manifests, and build copy rules together. Validate the package and RID inputs
   before replacing generated binaries. Include provider versions and native dependencies in the manifest so an
   update invalidates the corresponding output. Preserve the existing DirectML bundle until there is a tested way
   to run it with compatible managed and native bindings in the full distribution.
   [Sync script](../../FlowBloxResources/Sync-OnnxRuntimes.ps1) · [Post-build copy script](../../FlowBlox.Build/postbuild_onnx.ps1)
3. Bundle the Intel OpenVINO plug-in. Register it with the shared `OrtEnv` and select the Intel GPU through the
   plug-in device API before creating sessions. Update the hardware probe to recognize the new package layout.
   Pass the OpenVINO cache directory through the plug-in's `load_config` when caching is enabled. Confirm the
   GenAI device selection independently of the ordinary session selection. ONNX Runtime recommends the plug-in
   for new OpenVINO integrations and marks the built-in provider as deprecated.
   [ONNX Runtime OpenVINO guidance](https://onnxruntime.ai/docs/execution-providers/OpenVINO-ExecutionProvider.html) · [Plug-in registration and options](https://github.com/onnxruntime/onnxruntime-ep-openvino/blob/main/docs/QuickStart.md)

ORT **1.24.1** with legacy OpenVINO **2025.4.1** is an available intermediate comparison point. It uses the
existing provider architecture and can help isolate runtime changes from plug-in changes. A retained GenAI
0.14.1 combination still needs validation, including the current sync script's exact-version check.
[Intel legacy package](https://www.nuget.org/packages/Intel.ML.OnnxRuntime.OpenVino/1.24.1) · [Legacy version matrix](https://onnxruntime.ai/docs/execution-providers/OpenVINO-ExecutionProvider.html#requirements)

## Resident models and OpenVINO performance

Keep the [ONNX master](../onnx-master.md) as the owner of resident models across the root flow and its descendants.
Each model instance retains its provider, model kind, and package identity. The registry continues to control
reuse, eviction, and disposal. GenAI creates a new generator per request.

The OpenVINO compilation cache persists compiled artifacts to disk for later session creation. It is separate
from both the resident registry and the per-generation KV cache. An isolated Qwen3 4B ONNX test with the existing
OpenVINO bundle created approximately 7.5 GiB of cache artifacts. Its warm load time was within the observed
uncached range. Measure loading, prompt prefill, and generated tokens per second separately.
[OpenVINO model caching](https://docs.openvino.ai/2025/openvino-workflow/running-inference/optimize-inference/optimizing-latency/model-caching-overview.html)

`enable_causallm` selects Intel's stateful KV-cache path. With the current CPU-exported Qwen3 4B ONNX graph and
legacy provider, it failed at prefill with a missing `beam_idx` port, both with and without prefill chunking.
Test a compatible decoder export before enabling this path. An OpenVINO IR export paired with native OpenVINO
GenAI is another performance comparison and uses a different model backend.
[Stateful OpenVINO plug-in options](https://github.com/onnxruntime/onnxruntime-ep-openvino/blob/main/docs/QuickStart.md) · [Native OpenVINO GenAI export and inference](https://docs.openvino.ai/2026/openvino-workflow-generative/inference-with-optimum-intel.html)

## Workload-specific provider selection

**Status: Proposed follow-up.** FlowBlox now offers a user-initiated synthetic benchmark and an explicit provider choice.
For workload-specific selection, use hardware checks to find eligible candidates and local measurements to rank
them for a model and workload. Include CPU in the comparison. GPU vendor, memory capacity, and theoretical
compute are useful for shortlisting. Operator placement, quantization, and CPU fallback can change the ranking
for a specific export. Vendor benchmarks can help choose candidates and suitable test workloads.
[Bundled provider benchmark](../onnx-master.md#provider-selection-and-prompt-prefill) · [ORT guidance on operator placement and CPU fallback](https://onnxruntime.ai/docs/performance/tune-performance/troubleshooting.html) · [Intel benchmark methodology](https://docs.openvino.ai/2025/about-openvino/performance-benchmarks.html)

1. **Check eligibility and memory headroom.** Verify the shipped runtime, device, and dependencies. Estimate
   memory for the model weights, activations, and any co-resident models. For GenAI, include the KV cache at the
   intended context length and batch size. Use measured peak usage when available because cache layouts and
   precision vary by backend. On Windows, query the OS-provided video memory budget and current usage with
   DXGI. Account for shared system memory on integrated GPUs. Treat an uncertain estimate as a reason to run
   a bounded probe and treat a confirmed out-of-memory failure as ineligible for that workload.
   [DXGI memory budgeting](https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_4/ns-dxgi1_4-dxgi_query_video_memory_info) · [D3D12 memory strategies and UMA](https://learn.microsoft.com/en-us/windows/win32/direct3d12/memory-management-strategies) · [GenAI KV-cache allocation](https://onnxruntime.ai/docs/genai/reference/config.html)
2. **Measure the same workload locally.** Run each eligible provider in a fresh worker process, sequentially,
   using existing local model packages and synthetic inputs. Compare the same model revision, context size,
   request type, and output budget. If a provider requires a different export, record the export and precision
   and check that output quality is comparable. Measure model load with an empty and populated compilation cache
   where applicable. Then measure time to first token, steady-state decode tokens per second, and memory with
   the model resident. For embeddings and other regular ONNX workloads, measure inference latency at representative
   input sizes and batch sizes. Repeat short runs to account for timing noise and apply a timeout per probe.
   [Windows ML benchmark metrics and explicit provider selection](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/command-line/commands/perf) · [OpenVINO GenAI performance metrics](https://docs.openvino.ai/2025/api/genai_api/_autosummary/openvino_genai.PerfMetrics.html)
3. **Choose for the expected workload.** For GenAI, estimate total time as
   `model load if needed + time to first token + remaining output tokens / decode tokens per second`.
   Use measurements at representative prompt and response lengths. Account for repeated requests that reuse
   one resident model and for model loads caused by eviction or a new root run. Rank successful candidates that
   fit the memory budget. Treat timings within normal run-to-run variation as a tie and prefer the candidate
   with more memory headroom. Use CPU when automatic mode has no usable measurement.
4. **Reuse the result until the configuration changes.** Store measurements locally against the device and driver,
   runtime and provider versions, model package, and workload profile. Recalibrate when those inputs change
   or the user requests it. Preserve explicit provider selections. For the first implementation, choose one
   provider before starting the root execution and use it throughout that execution. A separately managed
   worker would be needed to run different runtime combinations for different model kinds in the same flow.

This gives a fast CPU, a weak discrete GPU, and an integrated GPU the same opportunity to win on the workloads
they can actually execute. The first calibration candidates are CPU, CUDA, and OpenVINO. Add DirectML after
its runtime migration is verified.

## DirectML follow-up

Keep DirectML available as an explicitly selectable provider. Evaluate a self-contained Windows ML bundle with
GenAI WinML and a compatible ORT binding. Verify the selected device and provider, offline startup, and existing
DirectML model exports. If the Windows ML ORT and the common bindings require different versions, isolate the
DirectML runtime in a separate process before shipping both combinations together. Microsoft continues DirectML
security and compliance maintenance and develops new Windows ONNX features through Windows ML.
[DirectML maintenance policy](https://github.com/microsoft/DirectML#directml) · [Self-contained Windows ML deployment](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/distributing-your-app) · [Explicit provider selection in Windows ML](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/select-execution-providers)

## Verification for the update

- Sync twice. Verify that every supported provider/RID combination has its expected binaries and manifest and
  that an unchanged combination reuses its output. Check a clean packaged installation in addition to the build output.
- Run a regular ONNX model and a GenAI model in both load orders in a fresh process for each candidate provider.
  Verify the native ORT module path, the selected provider/device, and successful inference on both paths.
- Run the existing ONNX master tests and a root/child smoke test. Verify that the same model instance is reused,
  the configured resident limit still triggers eviction, and root shutdown disposes the models.
- Compare output quality and cold/warm model load, prefill, and decode with fixed prompts and generation settings.
  Before shipping a complete distribution, also run the retained DirectML path and check provider selection when
  CUDA dependencies or the OpenVINO plug-in are unavailable.
