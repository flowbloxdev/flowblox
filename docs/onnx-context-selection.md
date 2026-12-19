# ONNX context selection

The selector ranks windows from the original text and returns the chosen excerpts in source order.
The [editable SVG diagram](images/onnx-context-selection.drawio.svg) can be opened in diagrams.net.

![ONNX context selection with original source windows, minimum score and selection strategies](images/onnx-context-selection.drawio.svg)

## Scoring and selection

1. If the input fits the **Target characters** budget (92,000 by default) and no minimum relevance score is set,
   the block returns the input immediately.
2. The configured source separator divides the text into sources. Each source is split into
   overlapping token windows, with 384 tokens by default. The configured header lines accompany its windows, and each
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

## Repeated passage reducer

Create a **Repeated passage reducer** managed object and link it to **Passage reducer** in
**Select context (ONNX)**. The selector supplies the model, question, target characters,
source separator and header lines. Set the separator to match the source text before using
the reducer. For the email benchmark, use 32,000 target characters, `--- SOURCE ---`
followed by a line break, and one header line per source. ONNX Setup initially selects
the MiniLM preset.

The reducer looks for exact repeated passages in source bodies, including individual lines.
It counts each source once when measuring how widespread a passage is. By default, a passage
must occur in at least five sources and 5% of all sources, and take up at least half the
average budget per source. The removal score is 0.10 and the total removal limit is 25%
of the target budget.

The average budget per source is `target characters / source count`. A candidate must reach
`ceil(average budget per source × minimum passage budget share)` characters and occur in at
least `max(minimum source count, ceil(source count × minimum source share))` distinct sources.
Candidates compete in order of `passage characters × occurrence count / target characters`.
This prioritizes passages that could free the most space while leaving the source allocation
to the existing selector.
The total removal limit is `floor(target characters × maximum removed budget share)`.
If all occurrences of a candidate would exceed the remaining limit, the entire candidate is kept.

The model scores each eligible passage against the question. If the score is low, nearby
text in up to three distinct original sources is also checked. The passage remains if any
check reaches the removal threshold or cannot fit the model window. Qualifying passages
are replaced with empty reference blocks. The text is expanded before ONNX scores its
context windows, so the selector receives the remaining source text in its original order.

## Choosing a budget for the answer model

The measurements below used mMARCO MiniLMv2 on Windows x64 with the ONNX CPU provider
on an Intel Core Ultra 7 155H (22 logical processors).

| Answer model | Target characters | Scoring window | Benchmark observation |
|---|---:|---:|---|
| Local GenAI on CPU | 32,000 | 256 tokens | At the same character budget, 256 tokens kept 12/14 expected order amounts versus 11/14 at 384 on the 73-email corpus, and 9/14 versus 8/14 on the 74-email corpus. |
| Cloud AI | 92,000 | 384 tokens | A separate cloud email run recovered all 14 reference amounts. The local machine still ranks and compacts excerpts, while the remote service handles GenAI prefill. |

These are starting points for the two workloads. Local GenAI prefill accounted for most of the
[measured extraction time](onnx-genai-model-benchmarks.md#genai-evidence-extraction). A larger budget can improve
coverage when that local cost is absent, subject to the downstream context limit. Treat a match as complete only
when the fact and its source identifier survive together. On the 74-email corpus, a 128-token replay selected all
source headers but retained no expected amount together with its order identifier.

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

### Repeated-passage filtering at 32,000 characters

The CPU comparison used MiniLM, 73 sources and 512-token scoring windows. The evaluator
checked 14 expected amounts, including whether the original order confirmation was present,
and tracked cancellation and refund evidence separately.

| Variant | Characters removed before selection | ONNX evaluations | Expected amounts | Original confirmations | Cancellation and refund |
|---|---:|---:|---:|---:|---|
| Standard selection | 0 | 254 | 8/14 | 6 | Both |
| 30% passage threshold and 25% total removal limit | 7,631 | 252 | 8/14 | 6 | Both |
| 50% passage threshold and 25% total removal limit | 7,631 | 252 | 8/14 | 6 | Both |
| 30% passage threshold and 50% total removal limit | 15,624 | 248 | 8/14 | 6 | Both |
| 50% passage threshold and 50% total removal limit | 15,030 | 250 | 7/14 | 6 | Both |

With the 25% limit, seven of the eight baseline amounts remained and a different amount
filled the eighth place. An uncapped experimental variant removed about 49,000 characters
and selected nine amounts, five original confirmations and the refund. Cancellation evidence
fell outside the resulting selection. Removing repeated text changes window boundaries and
therefore can change which sources receive space. The target is a soft character budget, and
the results describe one corpus and one question.

Smaller scoring windows changed the evidence mix at the same target. The capped variants
used the 50% passage threshold and the 25% total removal limit.

| Scoring window | Variant | ONNX evaluations | Expected amounts | Original confirmations | Cancellation | Refund |
|---|---|---:|---:|---:|---|---|
| 384 tokens | Standard | 370 | 8/14 | 6 | Yes | No |
| 384 tokens | Capped filtering | 372 | 11/14 | 8 | Yes | Yes |
| 256 tokens | Standard | 625 | 11/14 | 11 | Yes | No |
| 256 tokens | Capped filtering | 612 | 12/14 | 11 | Yes | No |

The 384-token capped run selected excerpts from 31 sources, compared with 24 using
standard selection at the same window size. The smaller 256-token windows recovered
another amount at the cost of more model evaluations and omitted the refund evidence.
