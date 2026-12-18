# Reversible text compression

`TextCompressionFlowBlock` and `TextDecompressionFlowBlock` are text pipes that use the same
reference format. Configure the minimum match length and whitespace output options directly on the
compression block.

## Line deduplication

Compression replaces repeated exact line sequences with readable references.
It indexes original line positions, extends matching sequences and conservatively selects non-overlapping
occurrences. Definitions contain original text, never other references. Source ordering and every occurrence
remain represented, including when identical values occur in different source records.

- `MinimumMatchCharacters` defaults to 160. It supports normal field references.
- Matching is ordinal and preserves capitalization, punctuation, whitespace and line endings.
- Short or unprofitable matches remain inline. The complete envelope must be smaller than the input.
- No model call, external service, embedding model or additional package is required.
- Compression state is local to one invocation. Another instance can decompress the result.

The self-contained `TEXT-COMPRESSION/1` envelope carries its reference prefix, exact-length block definitions,
interpretation instructions and text body. A prefix absent from the source avoids collisions with literal
reference-like text. Input starting with the reserved envelope header is escaped when necessary.
Decompression validates lengths and reference identifiers and rejects truncated or nested references.
With both whitespace options disabled, decompression restores the exact original .NET string,
including mixed line endings and trailing whitespace. Output whitespace normalization runs after matching.

## Placement in a retrieval flow

**Select context (ONNX)** scores windows from the original source text and returns the selected
excerpts in source order.

To compact selected evidence before answer generation, add **Compress text** downstream.
Pass its complete result, including definitions and instructions, to the answer
model. Do not truncate or separately filter the reference dictionary. Keep raw search matches separately
when other consumers need them.

The encoding is reversible, but correct interpretation by a language model is a separate property. Validate
source attribution and calculations with the actual answer model. Measure its tokenizer, including the
envelope and instructions; character savings do not imply the same token savings.

For deterministic verification, connect both pipes in sequence, disable the whitespace options and compare
the decompressed result with the original input. Unit tests cover compact synthetic data, source-specific
values, partial matches, Unicode, mixed line endings, marker collisions, cancellation and malformed input.
