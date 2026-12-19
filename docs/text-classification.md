# ONNX text classification

`OnnxTextClassificationFlowBlock` assigns one label to text without generating an answer.
It uses a natural language inference (NLI) model: the input text is the premise and each
configured category description is a complete hypothesis. The largest entailment logit
selects the result label. Equal scores select the first configured category.

Configure `Categories` as a JSON object mapping stable output labels to hypothesis sentences:

```json
{
  "positive": "This text expresses a positive opinion.",
  "negative": "This text expresses a negative opinion."
}
```

The result is the label string, suitable for a Decision or branch activation condition.
Categories and descriptions belong to the flow configuration; the block contains no
domain-specific keyword rules. Phrase competing hypotheses with comparable specificity.
NLI is a semantic estimate, not a guarantee of correct intent recognition. Evaluate the
categories against representative questions before depending on automatic routing.

## Model setup

Use the existing Local AI setup action to add the bundled
`download_multilingual_minilmv2_l6_nli_onnx.py` startup script. It downloads pinned, SHA-256-verified
[multilingual MiniLMv2 L6 NLI](https://huggingface.co/MoritzLaurer/multilingual-MiniLMv2-L6-mnli-xnli)
weights from the [ONNX conversion](https://huggingface.co/onnx-community/multilingual-MiniLMv2-L6-mnli-xnli-ONNX),
plus the original SentencePiece model. The six-layer encoder uses about 107 MB of CPU INT8
weights or 428 MB of portable FP32 weights for CUDA, DirectML and OpenVINO.
The Python script uses only the standard library and reuses verified files.

Setup passes the global provider through `--provider "$Options::AI.Onnx.Provider"` on every
execution. The script downloads the selected variant into the global model cache and links
`$Project::InputDirectory/text-classification-model` to that directory, using a junction on
Windows and a symbolic link elsewhere. It reuses verified files after provider changes and
never replaces an ordinary existing directory with a link. No project-local model copy is needed.

Inference and native runtime loading both follow the global provider, using the shared session
options factory. CPU prefers INT8 when both variants are cached; GPU providers always select
the portable FP32 graph and never fall back to a retained CPU quantized graph. The classifier
needs ordinary ONNX Runtime, not ONNX Runtime GenAI.
Sessions use the shared runtime model cache, cancellation and configured model eviction policy.
Loading another model can therefore release this session or an ancestor's retained model.
No latency claim is made without measurements on the target machine.

The model directory needs `config.json` with an `id2label` entailment entry, compatible
tokenizer assets and `onnx/model_int8.onnx`, `onnx/model_quantized.onnx` or `onnx/model.onnx`.
This is an NLI classifier, not an adapter for arbitrary supervised classification heads.
Each hypothesis is evaluated once per input. The complete text/hypothesis pair must fit
`MaximumTokens` and the tokenizer's model window; oversized inputs fail without truncation.
Invalid configuration, missing model files and inference failures emit a scoped error
notification and an empty result under the normal result-block execution contract.

## Optional GenAI branches

`OnnxGenAIFlowBlock.PreloadModel` defaults to `true`, preserving existing project behavior.
Disable it on optional branches to initialize the model only when the block actually executes.
This avoids loading a generative model at runtime startup merely because a later branch might
need it. It does not change model caching or the handling of an executed GenAI block.

For comparison, keyword rules avoid model dependencies but do not provide semantic matching.
A trained lightweight classifier, such as
[SetFit](https://huggingface.co/docs/setfit/main/en/conceptual_guides/setfit), can be useful
when representative labeled training examples are available. Zero-shot NLI permits
configurable categories without adding a task-specific training pipeline.
