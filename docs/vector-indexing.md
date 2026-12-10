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
Small embedding windows are useful search units but are not necessarily sufficient answer context, especially
for tables and schemas. Context expansion cannot recover text missing from conversion or guarantee completeness
when the relevant section was not retrieved.

`SourceFilter` is optional. When configured, it accepts an `IReadableTable`; `SourceIdColumn`
selects the column containing allowed source IDs and defaults to `SourceId`. Empty filter results
allow no sources. Without a filter, retrieval searches the stored collection/profile without an
additional source-ID restriction. Filtering results does not delete stored documents.

These components can be composed with existing readers, converters and collectors without depending
on a particular local or Project Space project.

## Local ONNX model variants

`OnnxTextEmbeddingProvider` reads the global `AI.Onnx.Provider` option. Its distributed bootstrap
`download_embedding_model.py` requires the same resolved value through `--provider`. CPU uses the pinned
AVX2 INT8 export; CUDA and DirectML share the portable FP32 export. Both exports coexist under a stable
model folder. GPU model selection rejects a cache containing only the AVX2 export. The bootstrap verifies
pinned SHA-256 checksums before reusing a file and publishes a replacement only after download validation.

The embedding profile hashes the selected weights and tokenizer files. A CPU/GPU export change therefore
invalidates previous source/index profiles, while switching between GPU providers using identical weights
can reuse that profile. Reindex before querying a different profile; `IndexOnly` does not rebuild sources.

## Local evidence compression

`OnnxContextCompressionFlowBlock` accepts the question and one retrieved passage, and returns a shorter
extract for an answer model. Apply it before joining passages in the local knowledge-answering flow.
It does not change the stored chunks, embedding profile or index.

The block first extracts matching method sections and XML schema definitions. Simple schema sequences
share repeated field attributes while retaining field names, order, casing and differing constraints.
Definitions containing annotations or nested restrictions remain verbatim. Other long passages use
LLMLingua-2 token importance together with question terms to select original lines. Citation headers,
XML lines, parameter rows and numeric lookup mappings receive additional protection. This is extractive compression, not a
generative summary; it can still omit relevant prose and should be validated against representative questions.

`SelectTechnicalSections` defaults to `true` for question-focused evidence retrieval. Disable it for an
overall summary of a document or message collection: the model then ranks lines across the complete
input instead of first narrowing it to a matching method or schema section.

`TargetCharacters` defaults to 2000 per passage and is a soft target: protected evidence can exceed it.
Other passages below the target pass through unchanged. Compression failures preserve the original passage and report a
warning, so downstream context limits still need to account for this fallback.
Check referenced key tables as well as request schemas when evaluating technical answers. A complete
field list alone does not establish that an illustrative lookup value is valid for this source.

Use the block's local AI setup action to configure the shared setup window, or package
`FlowBlox.Build/data/python/download_knowledge_compression_model.py` as an input file executed before runtime.
Pass the resolved global `AI.Onnx.Provider` through `--provider` and set `--model-directory-link` to the
block's model folder. The bootstrap pins the model revision and SHA-256 hashes, validates cached files,
and replaces downloads only after validation. CPU uses INT8 weights; DirectML, CUDA and OpenVINO use
portable FP32 weights. Both variants can coexist in the shared cache. GPU selection rejects a folder
containing only the CPU export. The tokenizer and license files are provisioned with the selected weights.

The compressor and answer model participate in the runtime's shared ONNX residency policy; see
[execution environment prerequisites](execution-environment-prerequisites.md#onnx-model-residency).
