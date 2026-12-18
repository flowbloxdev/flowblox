# ONNX context selection

The selector ranks windows from the original text and returns the chosen excerpts in source order.
The [editable SVG diagram](images/onnx-context-selection.drawio.svg) can be opened in diagrams.net.

![ONNX context selection with original source windows, minimum score and selection strategies](images/onnx-context-selection.drawio.svg)

## Scoring and selection

1. If the input fits the **Target characters** budget and no minimum relevance score is set,
   the block returns the input immediately.
2. The configured source separator divides the text into sources. Each source is split into
   overlapping token windows. The configured header lines accompany its windows, and each
   window remains within one source.
3. The ONNX cross-encoder reranker scores each window and the question as a pair. It maps
   the model's logit to a relevance score between 0 and 1. Identical scoring requests share
   a score within the current selection. If **Minimum relevance score** is set, windows below
   the threshold are excluded before ranking and budget allocation.
4. **Prefer source coverage** is the default. It considers the highest-scoring window from
   each eligible source first, then favors windows adjacent to those choices. With a single
   eligible source it orders windows by relevance. **Highest relevance first** orders windows
   by score across all sources.
5. The selector considers windows in the chosen order until the soft character budget is
   reached. It merges overlapping excerpts, includes configured source headers and emits text
   in original source order. Add **Compress text** downstream when the next consumer benefits
   from compact output or whitespace normalization.

## CPU benchmark

The test used 67 email sources, the same search question, **Prefer source coverage**, a
512-token model window and an 80,000-character output budget. Coverage checks required all
12 expected order amounts, a refund and a cancellation.

| Model and method | Time | Model evaluations | Coverage |
|---|---:|---:|---|
| BGE reranker v2 M3 INT8, original windows | 73.76 s | 234 | 12/12, refund and cancellation |
| BGE reranker v2 M3 INT8, compact windows with original-context verification | 59.98 / 78.87 s | 219 | 12/12, refund and cancellation |
| mMARCO MiniLMv2 INT8, compact windows with original-context verification | 16.88 / 18.26 s | 223 | 12/12, refund and cancellation |
| mMARCO MiniLMv2 INT8, original windows | 10.07 / 13.08 / 11.32 s | 234 | 12/12, refund and cancellation |

The compact-window experiment formed fewer first-pass windows, scored shared blocks separately
and verified shortlisted occurrences against the original text. It produced variable elapsed
times with BGE and took longer in both MiniLM runs. The 11.32-second run verified the current
selector after removal of precompression.
These results measure one corpus and question. A smaller output budget or a different workload
can change which evidence is selected.
