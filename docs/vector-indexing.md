# Vector indexing and retrieval

`VectorStore` provides a generic document-indexing contract: `SourceId` identifies a document,
`Title` is display metadata, and `Content` is indexed text. The storage adapter owns its database
schema. Source discovery, conversion, caching policies and application-specific tables belong to
the consuming flow, not the storage contract.

`VectorSourceTable` exposes indexed source IDs and content hashes for the selected collection and
embedding/chunking profile. Consumers can use this information to decide which documents need updates.

`VectorTable` embeds `Question` with its configured `Embeddings` provider and retrieves up to `TopK`
matching chunks from `Store`. It reuses the store's collection and profile configuration.

`ContextMode` controls retrieval without changing stored chunks or embeddings:

| Mode | Retrieval | Target characters per passage |
| --- | --- | ---: |
| MatchOnly (default) | Original vector-only ranking and individual chunks | Stored chunk length |
| Compact | Hybrid ranking with neighboring text | 2,000 |
| Balanced | Hybrid ranking with neighboring text | 4,000 |
| Detailed | Hybrid ranking with neighboring text | 6,000 |

Context modes combine chunk cosine similarity (40%), BM25 term relevance of the expanded passage (30%)
and BM25 relevance of its source document (30%). Identifier tokenization retains compound names and their
component words. When no query terms match, ranking falls back to cosine similarity. `Score` remains the
matched chunk's cosine similarity; hybrid ordering can therefore differ from descending `Score` order.
Expanded results additionally expose `RetrievalScore`, `FirstChunkIndex` and `LastChunkIndex` for diagnostics.
When lexical evidence is available, each source is compared using its highest-scoring passage. Sources below
the configured fraction of the best hybrid score are excluded. Passages from retained sources still compete for the context
budget. Vector-only ranking remains available when the question has no lexical matches.

Each passage includes the preceding chunk and following contiguous chunks of the same source and profile,
within the mode's character target. The original matched chunk is never truncated. Stored overlap is removed
when joining text, and passages with substantial shared chunk ranges are suppressed before applying `TopK`.
Remote backends oversample vector candidates; context comes exclusively from current local revisions.
Source filters also apply to all context chunks. A mode change requires no conversion or reindexing.
Changing `ChunkSize`, `ChunkOverlap` or the embedding profile still requires rebuilding the affected index.

`TopK` is an upper limit. `MaxContextCharacters` defaults to 16,000 and caps the combined text of expanded
passages, excluding citation metadata. Retrieval stops before adding a passage that would exceed this budget,
so complete high-ranking passages are preserved and fewer results can be returned. A stored chunk larger than
the per-passage target remains intact but must fit the total budget. Keep `MatchOnly` as the generic default
for compatibility; knowledge-answering flows can explicitly select `Balanced` and tune their total budget.

`MinimumSimilarity` optionally filters matched chunks by cosine similarity before context expansion. Empty
preserves the unfiltered behavior. Neighbors may score below the threshold because they provide context rather
than independent matches. A fixed high threshold is unsuitable without calibration: correct detail passages
can have lower similarity than unrelated prose about the requested output format.

`MinimumRelativeSourceScore` is a field-bindable `VectorTable` setting for expanded context. When hybrid
scores are available, a source must reach this fraction of the strongest passage score with its own best
passage. The default is `0.75`, and `0` disables the relative cutoff. Existing flows use the default unless
the table configures another value or binds the property to a flow input.
Small embedding windows are useful search units but are not necessarily sufficient answer context, especially
for tables and schemas. Context expansion cannot recover text missing from conversion or guarantee completeness
when the relevant section was not retrieved.

`SourceFilter` is optional. When configured, it accepts an `IReadableTable`; `SourceIdColumn`
selects the column containing allowed source IDs and defaults to `SourceId`. Empty filter results
allow no sources. A question that explicitly names a folder, such as `in the folder "Project Notes"` or
`im Ordner Projektunterlagen`, also limits retrieval to that folder and its descendants. Folder names match
complete path components of stored source IDs. This scope intersects any configured source filter and the
  cosine threshold still applies. Scoped searches skip the relative source cutoff to preserve coverage within
  the requested folder. A single unquoted word is treated as a folder name only when it matches a stored
  directory. Use quotes or a path to explicitly scope a search to a folder with no indexed sources.
  Without a source filter or folder scope, retrieval searches the stored collection/profile. Filtering results
  does not delete stored documents.

These components can be composed with existing readers, converters and collectors without depending
on a particular local or Project Space project.

## Storage backends and interoperability

`EmbeddedSqlite`, `Qdrant`, `Pinecone` and `Chroma` are supported backend selections. Remote adapters use
the respective vendors' JSON APIs; there is no shared REST endpoint format across these products.

| Backend | Endpoint/configuration | Search contract |
| --- | --- | --- |
| Qdrant | Server root; unnamed vector collection with matching dimensions and Cosine distance | Query Points API, payload filters and bounded `limit` |
| Pinecone | Existing dense-vector index host; matching dimensions and cosine metric; collection maps to namespace | Vector query/upsert APIs, metadata filters and bounded `topK` |
| Chroma | Database API root including `/api/v2/tenants/{tenant}/databases/{database}`; cosine collection | Collection query/upsert APIs, metadata filters and bounded `n_results` |

Embedding model, dimensions, chunking profile and source revision must agree. Chroma cosine distances are
converted to similarity; final public scores are recomputed from the current local vectors as cosine similarity.
Consequently, a minimum similarity such as 0.4 has the same mathematical meaning across these adapters,
although approximate candidate retrieval can still return different neighbors.

Remote backends currently retain a required local SQLite sidecar containing document text, vectors, profiles
and revisions. It provides revision verification and neighboring context; remote results alone do not supply
answer text. This is a hybrid implementation, not a fully remote document store or an import adapter for
arbitrary pre-existing third-party collections. SQLite-independent storage requires a separate implementation
of document/revision/context persistence. Backend API review does not replace live integration tests against
the chosen server version and configuration.

API references: [Qdrant query/filtering](https://qdrant.tech/documentation/search/),
[Pinecone vector queries](https://sdk.pinecone.io/python/how-to/vectors/upsert-and-query.html),
[Chroma API](https://api.trychroma.com/docs/).

## Local ONNX model variants

`OnnxTextEmbeddingProvider` reads the global `AI.Onnx.Provider` option. Its distributed bootstrap
`download_embedding_model.py` requires the same resolved value through `--provider`. CPU uses the pinned
AVX2 INT8 export; CUDA and DirectML share the portable FP32 export. Both exports coexist under a stable
model folder. GPU model selection rejects a cache containing only the AVX2 export. The bootstrap verifies
pinned SHA-256 checksums before reusing a file and publishes a replacement only after download validation.

The embedding profile hashes the selected weights and tokenizer files. A CPU/GPU export change therefore
invalidates previous source/index profiles, while switching between GPU providers using identical weights
can reuse that profile. Reindex before querying a different profile; `IndexOnly` does not rebuild sources.

## Local context selection and compression

`OnnxContextSelectionFlowBlock` accepts `Prompt`, `Context`, `TargetCharacters` and `ModelFolder`.
New blocks default to a 16,000-character selection budget. This is a general starting point, not a token
limit or a completeness guarantee. Tune it for the downstream model and verify that representative answers
retain their supporting evidence. Existing projects keep their explicitly configured budgets.
Its setup action offers BGE-reranker-v2-m3 and multilingual mMARCO MiniLMv2 profiles.
The model scores overlapping tokenizer windows together with the prompt. `ContextWindowTokens` controls the
window size. Identical scoring inputs reuse their scores within one invocation, without removing source occurrences.
Each invocation creates its own cache, which is not retained after selection. Its keys hash the model/provider, prompt,
complete window including its source header, and window limit; text is not retained in the cache.
Runtime logs report model evaluations and reused scores. This avoids repeated inference
for exact duplicates; it does not change the selected text budget or replace reference compression downstream.
`ContextWindowTokens` remains subject to the model's limit and the space needed for the prompt and optional source headers.
Windows preserve neighboring content and never cross a configured literal `SourceSeparator`.
`SourceHeaderLines` repeats each source's leading metadata lines when scoring its windows and retains those
headers in the selected output. Configure these boundaries to match the upstream source-record format.
The highest scoring windows fill a soft character budget; overlapping ranges are merged and emitted in source order.
No keywords, language word lists, schema patterns or domain-specific score adjustments are added.
`MinimumScore` optionally filters model relevance probabilities before applying the output budget. Its scale is
model-dependent and separate from the embedding similarity threshold. Without a minimum score, short inputs
within the output budget pass through unchanged without loading the selection model.

Join source records before selection to allocate one shared answer-context budget. Keep complete source content
in the index: a later question may need different passages. Selection is lossy and does not guarantee complete
evidence for aggregation, counting or a full procedure. Evaluate coverage separately from relevance, including
retrieval filters. The local search function projects use bounded `TopK=100`; vector retrieval additionally
uses optional `MinimumSimilarity`, initially 0.4. Calibrate this value with representative questions and documents.
Neighbor expansion remains available across supported backends; there is no SQLite-only unlimited retrieval mode.
Raw `Matches` outputs remain available separately from the globally selected `Evidence` output. Callers that
only need file matches can disable `IncludeEvidence` to skip model loading and body selection.

`OnnxContextCompressionFlowBlock` is separate, query-independent LLMLingua-2 compression.
It accepts context and a soft character budget, scores token importance and selects original complete lines.
There is no question, preserve mode or technical-section extraction. Existing compression blocks are never
automatically migrated to selection blocks; changing a project pipeline requires an explicit project edit.
Inference failures retain the original input with a warning; downstream model limits must account for that fallback.

After selection, use the generic **Compress text** pipe with a **Line deduplication** managed strategy
to factor repeated exact line sequences into self-contained reference definitions. Keep the complete result
for answer generation; relevance scoring itself still requires expanded text. The companion **Decompress text**
pipe restores the exact original selection. See [reversible text compression](text-compression.md).

Use the **HTML to text** modifier (`HtmlToTextModifier`) at HTML source boundaries, before text is mixed with
converted PDF, Office or other plain-text sources. Mail bodies and Confluence HTML are suitable boundaries.
For multipart IMAP messages, `BodyPreference=Html` selects the HTML alternative before applying the modifier;
plain-text bodies remain the default. Keep raw HTML for DOM/link analysis and preserve existing browser `innerText` extraction for rendered web pages.
Do not attach the modifier indiscriminately to generic converted text or attachment outputs.
It extracts readable HTML content, decodes entities and keeps paragraphs, lists and table values.
Scripts, styles, document head content and explicitly hidden elements are excluded. Plain text and non-HTML
markup such as XML schemas pass through unchanged. Escaped markup inside a code example is decoded once.
The extractor does not execute JavaScript or evaluate external stylesheets; it is not a browser renderer or
a semantic article detector. Visible navigation and footer text remain available for downstream relevance selection.
For IMAP sources, opt into `ExcludeFooters` independently of `ExcludeQuotedHistory` to remove explicitly
marked HTML footer, contentinfo, disclaimer and signature regions before text extraction. Plain-text signatures
are removed only after a separate `-- ` delimiter line. Unmarked legal paragraphs and numbered footnotes
remain; the cleaner does not infer their relevance. Both options leave `OriginalMessage` unchanged and
require no additional generation call. Savings depend on the source markup and should be measured on
representative messages before reducing the downstream evidence budget.
Attach the modifier to a field directly, or use a Field Copy block with the modifier on its copied output
when a separate processing step is useful. File2Text conversion can stay upstream for binary documents.

`NonHtmlBehavior` selects `KeepOriginal` (default) or `ReturnEmpty` when HTML is not detected.
Recognized HTML with no readable content always returns empty text. The optional `ContentType` accepts a
source MIME type: known HTML/XHTML is parsed as HTML, and known non-HTML types such as `text/plain` or
`application/xml` bypass extraction. Empty or generic binary types use `HtmlContentDetector`.
Detection uses leading [WHATWG HTML signatures](https://mimesniff.spec.whatwg.org/#identifying-a-resource-with-an-unknown-mime-type)
and additionally recognizes HTML fragment elements. This is conservative detection, not HTML validation or
a complete MIME sniffer. A literal tag mentioned in the middle of plain text does not trigger extraction;
ambiguous leading markup still requires source-type information for a reliable distinction.

Use the block's local AI setup action, or package its bootstrap under `FlowBlox.Build/data/python`:
`download_bge_reranker_model.py` or
`download_context_selection_model.py` for selection, and `download_knowledge_compression_model.py` for compression.
Pass the resolved global `AI.Onnx.Provider` via `--provider` and set `--model-directory-link` to the block's model folder.
The scripts pin model revisions and SHA-256 hashes, validate cached files and replace downloads atomically.
CPU uses a quantized INT8 export; GPU providers use portable FP16 or FP32
weights according to the profile. Both exports coexist in a shared cache.
GPU execution rejects CPU-only exports. Tokenizer and license information are provisioned with the selected weights.

The selection, compression and answer models participate in the runtime's shared ONNX residency policy; see
[execution environment prerequisites](execution-environment-prerequisites.md#onnx-model-residency).
