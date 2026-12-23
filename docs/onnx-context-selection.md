# ONNX context selection

The selector ranks windows from the original text and returns the chosen excerpts in source order.
The [editable SVG diagram](images/onnx-context-selection.drawio.svg) can be opened in diagrams.net.

![ONNX context selection with original source windows, minimum score and selection strategies](images/onnx-context-selection.drawio.svg)

## Scoring and selection

1. If the input fits the **Target characters** budget (92,000 by default) and no minimum relevance score is set,
   the block returns the input immediately.
2. The linked **Passage reducer**, if configured, prefilters the input according to its own rules.
   The configured source separator divides the remaining text into sources. Each source is split into
   overlapping token windows, with 384 tokens by default. The configured header lines accompany its windows, and each
   window remains within one source.
3. The ONNX cross-encoder reranker scores each window and the question as a pair. It maps
   the model's logit to a relevance score between 0 and 1. Identical scoring requests share
   a score within the current selection. If **Minimum relevance score** is set, windows below
   the threshold are excluded before ranking and budget allocation.
4. **Prefer source coverage** is the default. It considers the highest-scoring window from
   each eligible source first, then favors windows adjacent to those choices. With a single
   eligible source it orders windows by relevance. **Source coverage with neighboring context**
   advances a selected window's direct neighbor when 60% of the neighbor's score exceeds the
   best remaining new source. This gives strong adjacent excerpts room within the same budget.
   **Highest relevance first** orders windows by score across all sources.
5. The selector considers windows in the chosen order until the soft character budget is
   reached. It merges overlapping excerpts, includes configured source headers and emits text
   in original source order. Add **Compress text** downstream when the next consumer benefits
   from compact output or whitespace normalization.

An upstream GenAI block can reformulate the question for passage retrieval. Pass its short
query as the selector prompt and keep the original question for the final answer. Compare full
evidence coverage and end-to-end latency on representative inputs before enabling rewriting.

## Passage reducers

Link either **Relevance threshold passage reducer** or **Context contribution
passage reducer** to **Passage reducer** in **Select context (ONNX)**. Both use the selector's model,
question, target characters, source separator and header lines. Set the separator to match
the source text. For the email benchmark, use 32,000 target characters, `--- SOURCE ---`
followed by a line break, and one header line per source. ONNX Setup initially selects
the MiniLM preset.

Both reducers look for exact repeated passages in source bodies, including individual lines.
They count each source once when measuring how widespread a passage is. By default, a passage
must occur in at least five sources and 5% of all sources, and take up at least half the
average budget per source.

The average budget per source is `target characters / source count`. A candidate must reach
`ceil(average budget per source × minimum passage budget share)` characters and occur in at
least `max(minimum source count, ceil(source count × minimum source share))` distinct sources.
Candidates compete in order of `passage characters × occurrence count / target characters`.
This prioritizes passages that could free the most space while leaving the source allocation
to the existing selector.
With the **Relevance threshold passage reducer**, the default removal score is 0.10 and the
total removal limit is `floor(input characters × maximum removed budget share)` (25%
of the input length by default). For example, a 50% share permits removing up to 32,000 characters
from a 64,000-character input.
If all occurrences of a candidate would exceed the remaining limit, the entire candidate is kept.

The model scores each eligible passage against the question. If the score is low, nearby
text in up to three distinct original sources is also checked. Reducer scoring uses the full
excerpt up to the sequence limit declared by the model package, including the question and
special tokens. Without a declared limit it uses the configured scoring window. Longer excerpts
are scored in overlapping windows using the selector's overlap rule. A single score at or above
the threshold, or an unavailable score, keeps the passage. The selection window itself still
uses the block's configured size. Qualifying passages are replaced with empty reference blocks.
The text is expanded before ONNX scores its context windows, so the selector receives the
remaining source text in its original order.

The **Context contribution passage reducer** compares the same surrounding text with and without
the repeated passage at each occurrence. A higher score with the passage keeps it in every
source. Both excerpts may use the declared model limit. If either requires multiple windows,
the passage is kept because maxima from different window splits do not measure its contribution. This reducer uses
the same frequency and length settings for finding candidates. It has no removal score
threshold or removal budget and can require more model calls than the threshold-based reducer.

Other callers can invoke a `PassageReducer` with a `ContextSelectionConfiguration` and the
current runtime. Handle `PassageScoreRequested` synchronously and set the event argument's
score when the excerpt can be evaluated. The ONNX selector runs the linked object in the
calling runtime and uses its existing master connection for relevance scores.
An isolated CPU replay with MiniLM and a 32,000-character target counted expected order
amounts only when the matching order identifier was also present in the source.
The times include passage reduction and ONNX selection. Historical runs with a capped reducer
used the former target-based removal limit.

| Corpus | Window | Relevance threshold | Context contribution |
|---|---:|---:|---:|
| 73 emails | 256 tokens | 12/14 in 15.1 s | 10/14 in 15.2 s |
| 73 emails | 384 tokens | 11/14 in 12.0 s | 10/14 in 12.9 s |
| 74 emails | 256 tokens | 9/14 in 6.7 s | 10/14 in 6.8 s |

On the 73-email corpus, the comparison removed only 70 additional characters and
changed which excerpts fit in the output. On the 74-email corpus, it kept both
candidate passages. The threshold-based reducer remains the starting point for this workload.

## Choosing a budget for the answer model

The measurements below used mMARCO MiniLMv2 on Windows x64 with the ONNX CPU provider
on an Intel Core Ultra 7 155H (22 logical processors).

| Answer model | Target characters | Scoring window | Benchmark observation |
|---|---:|---:|---|
| Local GenAI on CPU | 32,000 | 256 tokens | At the same character budget, 256 tokens kept 12/14 expected order amounts versus 11/14 at 384 on the 73-email corpus, and 9/14 versus 8/14 on the 74-email corpus. |
| Cloud AI | 96,000 | 256 tokens | In a technical email fixture, 256 tokens kept all 12 API facts and the complete request example. At 384 tokens, the two HTTP header facts fell below the selection budget in both the single-email and thread cases. |

These are starting points for the two workloads. Local GenAI prefill accounted for most of the
[measured extraction time](onnx-genai-model-benchmarks.md#genai-evidence-extraction). A larger budget can improve
coverage when that local cost is absent, subject to the downstream context limit. Treat a match as complete only
when the fact and its source identifier survive together. On the 74-email corpus, a 128-token replay selected all
source headers but retained no expected amount together with its order identifier.

The technical fixture used the original question with up to two ranked evidence phrases. The 256-token
single-email run spent 7.2 s in ONNX selection versus 6.8 s at 384. For the thread, the corresponding
times were 8.5 s and 6.7 s. Both windows contained the complete header facts, but the wider window
included more surrounding text and dropped from rank 6 to rank 132 in the single-email run.

When tuning selection or passage reduction, count the same reference facts in the input, after the reducer and
after selection. Record the final compressed size and the characters stored in shared blocks. A smaller output
does not establish that the removed text was irrelevant.

### Comparing the 73- and 74-email exports

The newer export shares all 73 original source headers, but 71 of the corresponding bodies differ
even after whitespace normalization. Both inputs contain all 14 reference amounts and corresponding order identifiers.

| Input and question | Target characters | After reduction | After selection | After downstream compression |
|---|---:|---:|---:|---:|
| Original 73, original question | 32,000 | 14/14 | 12/14 | 25,252 characters |
| New 74, original question | 32,000 | 14/14 | 10/14 | 23,517 characters |
| New 74, rephrased question | 32,000 | 14/14 | 9/14 | 23,435 characters |
| New export with extra email removed, rephrased question | 32,000 | 14/14 | 9/14 | 24,317 characters |
| New 74, rephrased question, reducer disabled | 32,000 | 14/14 | 10/14 | 23,820 characters |
| New 74, rephrased question | 40,000 | 14/14 | 11/14 | 28,166 characters |
| New 74, rephrased question | 48,000 | 14/14 | 11/14 | 33,525 characters |

All runs used MiniLM, source coverage and 256-token windows. At 40,000 and 48,000 characters, the
reducer left the input untouched. The selector budgets excerpts before downstream
compression. Compared with the 32,000-character run without reduction, 40,000 retained one more amount and
still produced fewer than 32,000 characters for the next block. This suggests testing how many additional
already scored excerpts fit after deduplication, using the final character budget and preserving source order.
The local profile remains at 32,000 characters and 256 tokens.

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
