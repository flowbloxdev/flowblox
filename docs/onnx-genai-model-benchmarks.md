# ONNX model benchmarks

These are session measurements on an Intel Core Ultra 7 155H using the CPU provider. All times are local (CET, UTC+01:00). The comparisons use fixed evidence and questions within each workload. Coverage counts and runtimes are specific to those inputs.

## GenAI evidence extraction

The GenAI runs used ONNX Runtime GenAI 0.14.1, greedy generation and a 240-token output limit. Elapsed times exclude model loading. Prefill is included in elapsed time.

| 18 Dec 2026 | Workload | Model | Elapsed | Prefill | Input / output tokens | Result |
|---|---|---|---:|---:|---:|---|
| 18:05 | Extract and sum | Qwen3 4B Instruct 2507 | 296.21 s | 259.01 s | 6,947 / 135 | 6/6 facts, valid JSON, incorrect sum |
| 18:08 | Extract and sum | Phi-4 Mini Instruct | 174.01 s | 138.96 s | 5,637 / 240 | Output hit the limit without valid JSON |
| 19:24 (approx.) | Extract and sum | SmolLM3 3B | 156.41 s | 139.84 s | 6,360 / 167 | Malformed JSON |
| 19:27 | Simplified extraction | SmolLM3 3B | 144.70 s | 131.86 s | 6,407 / 128 | Valid JSON, 4/6 facts in the requested array |
| 20:11 | Calculation Flow operands | Qwen3 4B Instruct 2507 | 248.17 s | 205.73 s | 7,167 / 220 | Valid schema, 6/6 facts and six distinct keys |
| 20:13 | Calculation Flow operands | SmolLM3 3B | 158.84 s | 135.15 s | 6,575 / 240 | Output hit the limit without a complete operand list |
| 20:27 | Calculation Flow operands | Granite 4.1 3B | 211.81 s | 178.05 s | 6,708 / 240 | Output hit the limit without a complete operand list |

Qwen3 4B is the default in general Project Space flows because it returned all requested operands in the production schema. The Calculation Flow then computes the sum deterministically. Each smaller model processed the prompt faster on this machine. The SmolLM3 probe used a test copy of the model configuration with unsupported optional token metadata removed.

## ONNX context selection and compression

| Local time | Experiment | Result |
|---|---|---|
| 17 Dec 21:22–21:29 | BGE CPU threading and batching, 67 sources | Runtime-managed threads took 73.76 s. Four, six and eight threads took 100.45, 79.29 and 75.77 s. Batches of four with eight threads took 83.56 s and kept 7/12 expected amounts at 32k versus 8/12 in the comparison. |
| 18 Dec 14:31–14:42 | Original versus compact windows, 67 sources, 80k | Both rerankers kept 12/12 amounts. With original windows MiniLM took 10.07–13.08 s and BGE 73.76 s. See the [full context-selection comparison](onnx-context-selection.md#cpu-benchmark). |
| 18 Dec 15:26 | Original windows, 73 sources | At 32k, MiniLM kept 8/14 in 13.34 s and BGE 7/14 in 84.07 s. At 80k, both kept 13/14. MiniLM took 10.63 s and BGE 80.60 s. |
| 18 Dec 15:28 | MiniLM, highest relevance first, 73 sources | At 32k it kept 7/14 in 10.21 s. At 80k it kept 11/14 in 12.09 s. Prefer source coverage retained more in this comparison. |
| 18 Dec 15:31 | Original windows, 73 sources, 64k | MiniLM kept 12/14 in 13.81 s. BGE kept 10/14 in 117.51 s. |
| 18 Dec 15:33 | Horizon reranker, 73 sources | Scoring 457 windows took 71.14 s. Source coverage kept 3/14 at 32k, 4/14 at 64k and 11/14 at 80k. |
| 18 Dec 15:35 | BGE output followed by text compression, 73 sources, 32k | Coverage stayed at 7/14 after expanding references. Compression took about 20 ms and reduced 32,493 characters to 22,246. |
| 18 Dec 16:04 | LLMLingua precompression to 128k, followed by MiniLM at 64k | Kept 2/14 in 43.65 s. The direct MiniLM control in this run kept 12/14 in 22.53 s. The separate 128k selection trial was stopped before a result. |
| 18 Dec 17:50 | Qwen tokenizer on fixed selection output | Original 10,620 tokens. Deduplication alone 7,017. With whitespace collapse 7,000, with line breaks replaced 6,662, and with both 6,641. |

mMARCO MiniLMv2 is the context-selection preset for these flows. It ran substantially faster than BGE on this CPU and retained comparable or better coverage at the tested budgets. A smaller output budget trades evidence coverage for a shorter GenAI prompt.

## Intel Arc

Qwen3 14B is already available in ONNX Setup, including a DirectML package. This machine's integrated Arc shares system memory. Earlier OpenVINO measurements showed slower GenAI execution than CPU on this machine. The observations about the compiled-model cache and causal-LM graph requirements are recorded in the [runtime update concept](concepts/onnx-runtime-update.md). There is no measured speedup here for moving to a larger Qwen on Arc.
