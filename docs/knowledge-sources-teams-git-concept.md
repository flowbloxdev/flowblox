# Knowledge sources: shared subflows, Teams and Git

Status: architecture concept, not yet implemented. Updated: 3 December 2026.

## Decision

- The next new sources are **Git repositories on GitHub and Bitbucket** and **Microsoft Teams**.
- Complex sources receive dedicated reusable Function subflows. This also applies to IMAP,
  Website Scan/Download and Confluence. Both search variants use the same source subflows.
- A shared SQLite contract separates discovery, raw data, conversion, the work queue and index state.
  The main flow processes only the queue entries assigned to its run and index target.
- Full-text and vector indexing retain separate index adapters and profiles. A global `Processed` flag is insufficient.
- Git also receives read-only Core components with a shared connection association. The Git knowledge subflow remains in place.

The previously mentioned "LM25" variant refers here to the existing ONNX/full-text variant using SQLite FTS5/BM25.

## Integration review findings

The review is based on the current definitions of both Search Knowledge Functions, their recursively resolved
Execute Project dependencies from Project Space, and the local Core implementation. It covers
interfaces, SQL, conditions and cache behavior; no runtime migration or live indexing was performed.

| Area | Existing behavior | Implication for the shared architecture |
| --- | --- | --- |
| Function inputs | Both hubs have `DatabasePath`, `CacheDirectory`, `SourcesFile` and `SourceLoadingMode`. | Shared source processing is possible without changing the fundamental invocation model. |
| Discovery | File, directory, website, Confluence and IMAP results enter `hub_sources`. | This collection is the starting point for a shared catalog/queue contract. |
| Source policy | `SourcePolicy` checks known sources, `RefreshExisting` mode and per-source `ForceUpdate`; the fingerprint includes the title and file content. | Policy and conversion can be shared, but known state must be tracked per index target. |
| Vector index | `VectorSourceTable` reports sources for the current embedding/chunking profile. The adapter manages `knowledge_sources` and `knowledge_chunks`. | The vector adapter retains ownership of its index schema and profile calculation. |
| Full-text index | `fts_documents.Processed` marks processed documents. Successful conversions without text may still be discoverable by filename. | Full-text state must not treat missing vectors as completed work. |
| Empty documents | The vector variant also records successful empty conversions in `hub_empty_sources`. | Shared conversion state needs an explicit `Empty` status, separate from `Failed`. |
| IMAP | Normalization is already delegated. Range planning and commits of indexed date coverage still reside in both hubs. | Delegate planning; completion must still depend on successful processing by the relevant index target. |
| Website | Both hubs call Website Download, which uses Website Scan. | Retain both existing subflows and give them a shared knowledge integration layer. |
| Confluence | Vector indexing uses ConfluencePages for individual requests; the full-text variant also contains its own retrieval/text logic. | Define shared normalization before extraction and review differences in the results. |
| Search | All modes search the stored knowledge base, independently of the current source selection. | Queue selection limits indexing work, but does not automatically limit search scope. |

**Assessment:** Discovery, materialization and conversion can be unified effectively. The existing
hub tables provide a suitable migration baseline, but are not yet a complete shared contract:
explicit index targets/profiles, revision-bound jobs and a reliable completion protocol between subflow and consumer are still missing.

### Cache and mode: preserve existing semantics

| Mode | Discovery and loading | Indexing work |
| --- | --- | --- |
| `IndexOnly` / Fast | No discovery, remote queries or source-file repairs. | Search the existing index only. |
| `LoadMissing` / Medium | Discover sources; reuse successfully processed sources unless their `ForceUpdate` flag is set. | Complete missing processing for the target/profile; update known content only when explicitly requested per source. |
| `RefreshExisting` / Slow | Also check or retrieve existing sources again. | Reprocess only when content or the processing profile has changed. |

- `ForceUpdate` is an optional Boolean workbook column for file, directory, URL and Confluence sources.
  Missing or empty values mean `false`. A directory flag applies to its discovered files; a URL flag also
  propagates to website scanning and download caches. It requests a fresh read during loading modes,
  while unchanged content still reuses its conversion and index. `IndexOnly` takes precedence and never loads sources.
  IMAP has no per-source flag and retains its date-range coverage policy.
- Selecting Git or Teams must not silently turn `LoadMissing` into change synchronization.
  Use `RefreshExisting` to incorporate changes to existing files or threads.
- If only the new vector index is missing, existing raw/text artifacts from the full-text run can be reused.
  Another remote download is generally unnecessary.
- A new conversion profile, for example after OCR changes, invalidates text artifacts. A new embedding profile
  invalidates vectors, not already compatible text artifacts. This must also apply to previously empty documents.
- The current website cache has several layers: completed downloads keyed by scan configuration,
  artifacts per URL, and the URL/link graph in `scan.sqlite`. A valid completed download with all files present
  can bypass the scanner entirely. Otherwise, the scanner can traverse known links without navigation.
  A missing file may require another fetch. "Medium" therefore does not guarantee zero network requests in every case.
- IMAP continues to plan missing days plus the last requested calendar day. A completed empty scan
  is valid; a failed scan or failed indexing must not produce successful coverage.

## Target structure within the Knowledge Function ecosystem

```mermaid
flowchart TD
    V[Search Knowledge Sources: Vector] --> P[Prepare Knowledge Sources]
    F[Search Knowledge Sources: Full-text / BM25] --> P
    P --> FS[Normalize File / Directory Sources]
    P --> W[Normalize Website Sources]
    W --> WD[Website Download]
    WD --> WS[Website Scan]
    P --> M[Normalize IMAP Sources + Range Planning]
    P --> C[Normalize Confluence Sources]
    P --> G[Normalize Git Sources]
    P --> T[Normalize Teams Sources]
    FS & W & M & C & G & T --> Q[(Catalog and Run-scoped Queue)]
    Q --> D[Prepare Knowledge Document / File2Text]
    D --> IV[Vector Adapter]
    D --> IF[Full-text Adapter]
```

The arrows to both adapters show reuse of the contract. An invocation processes only its selected
index target; it does not automatically start both engines.

| Function | Responsibility |
| --- | --- |
| `Prepare Knowledge Sources` | Validate requests, apply the mode, invoke subflows, deduplicate candidates and plan jobs for the requested target. |
| `Normalize ... Sources` | Source-specific discovery, revisions, selective loading, raw artifacts and completion state. No knowledge of internal FTS/vector tables. |
| `Prepare Knowledge Document` | Load the revision, calculate the fingerprint, check the conversion profile, invoke File2Text and return a text artifact or Empty/Failed state. |
| Existing search hubs | Run the index adapter, acknowledge processing, then perform their respective search and return their existing matches. |

Separate discovery and loading logically: metadata/candidates first, then policy, then only the required content.
Existing materializing Functions such as Website Download and Normalize IMAP can initially be integrated through adapters.
A later Discovery/Materialize split enables earlier filtering; it is required before guaranteeing
that even an initial remote scan never downloads already known content unnecessarily.

### Shared Function interface

- `CatalogDatabasePath`: SQLite file for the catalog, run state and queue; initially it may use the same path as `DatabasePath`.
- `CacheDirectory`: caller-selected storage for raw data, text artifacts and source-specific cache files.
- `Collection`, `RunId`, `TargetId`, `IndexProfile`: explicit processing and target context.
  `TargetId` identifies the concrete index target, including backend/endpoint and database, without containing secrets.
- `SourceLoadingMode` and `SourcesFile` or normalized source requests. Source credentials are supplied per row in the sources workbook (`ConfluenceSources.UserName`/`Password`,
  `ImapAutoSources.Password`, `ImapManualSources.Password`), preferably as local `$Vault::...` references.
  They are no longer inputs of the knowledge solution/base flows; resolve references when opening the connection.
- Result: `RunId`, candidate/job counts, `DiscoveryCompleted` and error state. An optional small `Sources` output
  supports standalone use; large document contents are not transported as ResponseJson collections.

`DatabasePath` remains the existing public parameter for the respective knowledge index. The additional catalog path
is an advanced setting. Existing callers therefore remain compatible, while intentional catalog sharing is possible.
Full-text and vector indexing do not need the same physical index file to share the same raw data.

Subflows write only to predefined tables/views in the contract. Do not accept arbitrary SQL table names.
Sharing a SQLite file does not share a connection context: use persistent tables isolated by `RunId`;
the current TEMP tables cannot be reused unchanged across separate Execute Project invocations.

## Shared data model

Logical schema v1; concrete DDL and migrations follow during implementation. All key columns are NOT NULL.
`Namespace` separates tenants/permission contexts; access tokens must never be part of a key.

| Table | Key | Main data and purpose |
| --- | --- | --- |
| `ks_schema` | `Version` | Controlled contract version and migrations. |
| `ks_sources` | `Namespace, SourceId` | Kind, OriginalLocation, Title, latest discovered revision. No global index-completion status. |
| `ks_source_artifacts` | `Namespace, SourceId, RevisionId` | RawPath, RawHash, FetchState; immutable raw revision. |
| `ks_text_artifacts` | `Namespace, SourceId, RevisionId, ConversionProfile` | TextPath, TextHash, status `Ready/Empty/Failed`, error. |
| `ks_runs` | `RunId` | Namespace, ScopeKey, Mode, DiscoveryState, Cursor/Generation, timestamps. |
| `ks_run_sources` | `RunId, SourceId` | Candidate, desired revision, request association and discovery state. |
| `ks_index_state` | `Namespace, TargetId, Collection, SourceId, IndexProfile` | Successfully applied revision, ConversionProfile, TextHash, status `Indexed/Empty/Failed`. |
| `ks_jobs` | `RunId, TargetId, Collection, SourceId, IndexProfile` | Desired revision/ConversionProfile, status `Pending/Processing/Succeeded/Failed`, lease, attempts. |
| `ks_scan_checkpoints` | `Namespace, ScopeKey` | Successfully persisted discovery coverage or cursor. |
| `ks_index_checkpoints` | `Namespace, TargetId, Collection, IndexProfile, ScopeKey` | Coverage/generation successfully processed by the respective consumer. |

- `ScopeKey` contains normalized source configuration: for Git, repository, resolved branch, path, recursion
  and filters; for Teams, tenant, team/channel and selection; for IMAP, connection, account, folder and attachment policy.
- `SourceId` is stable and independent of the local cache path. Different selection filters may discover the same source.
  Overlapping requests are deduplicated within a run. Revisions are fixed per job.
- Only relevant candidates become jobs: matching source selection, readable/materializable content, and missing
  processing or processing to be refreshed according to the mode for the requested target/profile. Known unchanged sources need no index job.
- A discovery checkpoint may advance after successful materialization if all discovered data has been persisted.
  Index checkpoints advance only after all associated jobs have been processed successfully. One consumer does not acknowledge another's work.
- The main flow reads only `ks_jobs` for its `RunId`, `TargetId`, `Collection` and `IndexProfile`.
  Jobs belonging to other consumers or old catalog rows do not expand the run's scope.
- Jobs are claimed atomically with a lease. Writes are serialized per Target/Collection/Source/Profile;
  obsolete revisions must not overwrite a newer index state. Aborted jobs remain retryable.
- Index upsert and status ACK are not always part of the same transaction. First complete the idempotent adapter write,
  then acknowledge it. A crash between these steps causes a retry instead of incorrectly marking the source as complete.
- During refresh, old index content remains available until its replacement succeeds. Successfully empty new content needs
  an explicit adapter action: remove/replace old vectors and acknowledge `Empty`; full-text may continue to index metadata.
  Failures must not trigger this clearing behavior.
- Removed sources and changed filters do not initially delete stored index content, matching existing behavior.
  Permission revocation, however, requires a blocking/removal policy before shared multi-user operation.

RawHash alone does not determine whether vectorization must run again. The decision uses at least
`TargetId + Collection + SourceId + IndexProfile + ConversionProfile + TextHash`.
The current vector profile already includes the embedding profile, chunking and backend/endpoint; its calculation remains in the Core adapter.
For full-text indexing, the profile includes conversion and index-schema/tokenization versions. The search-keyword extraction model
belongs to query processing and is not a reason to reindex every document.

## Git: shared knowledge subflow

### Scope and transport

GitHub and Bitbucket provide repository-file APIs, but their REST endpoints, authentication and pagination
differ. They share the Git protocol. Therefore, the plan uses **one `Normalize Git Sources` subflow**,
with provider-independent Core components for Git content. Issues, pull requests and comments can become separate API sources later.
The existing REST capabilities are documented by [GitHub Contents](https://docs.github.com/en/rest/repos/contents)
and [Bitbucket Source](https://developer.atlassian.com/cloud/bitbucket/rest/api-group-source/).

- Preferred initial implementation: an installed Git client behind a Core service, a dedicated local cache,
  exactly one branch and limited history. Never check out or reset a user's working directory.
- `--filter=blob:none`/partial clone and reading selected blobs minimize downloads of unrelated file content.
  Check server support; unsupported servers may transfer more data. This does not guarantee
  that every transferred byte belongs to selected content. Only selected files are materialized and indexed in all cases.
  See [git clone](https://git-scm.com/docs/git-clone).
- Sparse checkout is a possible local optimization, but does not replace content filtering or transfer verification.
  Initially, prefer reading pinned Git objects directly without a complete working tree.
- An API transport can implement the same Core contract later. GitHub tree responses may be truncated;
  Bitbucket directories are paginated. Incomplete listings must never be acknowledged as complete scans.
  See [GitHub Trees](https://docs.github.com/en/rest/git/trees) and the Bitbucket reference above.

### User interface

Use one row per selection in the optional `GitSources` workbook sheet; the same parameters apply to Function invocations.

| Input | Proposal |
| --- | --- |
| `RepositoryUrl` | Required; repository/clone URL. GitHub and Bitbucket use the same source definition. |
| `Path` | A single file or directory relative to the repository root; blank means the root. Use multiple rows for multiple selections. |
| `Recursive` | Defaults to `true`, matching FSDirectoryIterator. For directories, `false` includes direct files only. Has no effect on a single file. |
| `FilterExpression` | Reuse FS wildcard semantics: `;` separates patterns, `!` excludes. Example: `*.md;*.txt;!vendor/*`. |
| `Branch` | Optional advanced setting. Blank means resolve the actual remote default branch. |
| `ConnectionReference` | Optional local reference for private repositories; never put tokens in the workbook. |

- `Path` first limits the search space; `Recursive` limits its depth; the filter selects files within that space.
  A filter cannot enable subdirectories when `Recursive=false`.
- Existing FS semantics support `*`, `?`, `;` and `!`, matching against relative paths or filenames.
  This is not a complete gitignore/glob standard. Git must not introduce a second similar pattern language;
  extract shared filtering logic from the FS iterator. Do not promise special `**` semantics.
- Git paths remain case-sensitive and normalized to `/`; the current FS filter is case-insensitive.
  The shared filter helper must explicitly support this option without changing FS behavior.
- Skip excluded directories during traversal where possible. Include binary files only when a suitable
  converter exists; use selection/size limits to constrain dependencies, build output and large files.
- Initially, do not follow symlinks or submodules. Do not index Git LFS pointers as actual file contents;
  explicitly report unsupported LFS content. Never execute repository hooks or build scripts.

Examples:

| RepositoryUrl | Branch | Path | Recursive | FilterExpression | Result |
| --- | --- | --- | --- | --- | --- |
| `https://github.com/example/product.git` | blank | `docs` | `true` | `*.md;*.txt` | Documentation including subdirectories. |
| `https://bitbucket.org/example/product.git` | blank | `README.md` | `false` | `*` | Exactly this file. |
| `https://github.com/example/product.git` | `release/2.x` | `src/api` | `false` | `*.cs` | Direct C# files from the specified branch only. |

Retain branch support without complicating the default case. Do not hard-code `main` or `master`:
the default branch is repository configuration, not a freshness guarantee. An explicitly requested missing branch is an error;
there is no silent fallback. Resolve the branch to a commit ID once per discovery run, then read all files
from exactly that commit. This prevents mixed revisions during concurrent pushes.
[Git ls-remote](https://git-scm.com/docs/git-ls-remote) supports resolving symbolic remote references.

`SourceId` is derived from the namespace, normalized repository identity, resolved branch name and file path.
The commit ID is revision metadata, not part of the stable SourceId. The blob identifier allows refresh runs
to reuse unchanged files despite a new commit. Switching branches creates separate sources;
a new commit on the same branch updates the existing source under `RefreshExisting`.

### Read-only Git FlowBlocks and a shared session

**The Git subflow remains the Knowledge Function.** Two reusable Core components are planned beneath it:

| Component | Contract |
| --- | --- |
| `GitRepositoryConnection` | ManagedObject for RepositoryUrl, optional branch configuration, authentication reference and a local Git cache. |
| `GitListFilesFlowBlock` / "Git List Files" | Association `RepositoryConnection`; Path, Recursive, FilterExpression. Returns Path, FileName, CommitId, BlobId and available size metadata per file. No file contents. |
| `GitReadFileFlowBlock` / "Git Read File" | The same `RepositoryConnection` association; CommitId and Path or a validated BlobId. Returns a ByteArray result value named `FileContent`. |

- Both FlowBlocks are read-only against the remote repository. They may maintain a dedicated local cache.
  Avoid the name `GitFlowBlock`, which communicates neither the operation nor the read-only restriction.
- A shared runtime-bound repository session encapsulates fetches, the object database, credential access and locking.
  `GitReadFileFlowBlock` uses the CommitId returned by the listing; it does not resolve the branch again for each file.
- The association references configuration, not serialized open handles or tokens. Runtime resources
  are released at run completion or cancellation. The persistent object cache may survive across runs.
- Git itself does not require a persistent login session like a browser. Reuse credentials/token lifecycle
  and repository objects. Requiring a new user login for each file would be incorrect.
- Interactive OAuth connections already have `OAuthUserConnection` with a token store, refresh and sign-in gates.
  Reuse this infrastructure for suitable provider flows. For Git HTTPS, explicitly implement the provider-specific
  credential handoff to Git; a Graph/REST bearer token does not automatically work as a Git credential.
- Initial transport scope: public HTTPS repositories and private HTTPS repositories with a protected credential reference
  or existing credential management. Add SSH and other login methods only through an explicit transport extension.
- Cache/session keys include the repository and permission context. Parallel invocations must not accidentally share
  branch state or credentials. Never store secrets in process arguments, remote URLs, SQL or logs.
- Process invocations use argument lists and Git path boundaries instead of shell interpolation. Validate Git paths before
  writing locally; NUL-separated file lists protect spaces and special characters.
- The list block uses a suitable multi-result contract; the read block, with exactly one ByteArray output field,
  can use the single-result contract. Additional metadata remains in the listing.

`Normalize Git Sources` connects the blocks to the catalog and policy: listing, selection, stable SourceIds,
mode decisions, targeted reads of required blobs, raw artifacts and the queue. The blocks do not depend on knowledge-specific tables.
With Execute Project, the connection is resolved in the subflow through a stable local reference or supported scalar settings;
do not assume that a live ManagedObject can cross ResponseJson project boundaries.

## Teams: dedicated knowledge subflow

`Normalize Teams Sources` starts with **selected channels**, not every personal chat in a tenant.
Requests contain ConnectionReference/Tenant, TeamId, ChannelId and an optional date range. Dedicated `TeamsSources` rows
keep this source type independent of Git, URL and IMAP configuration.

- Microsoft Graph v1.0 provides channel posts and replies. Fetch replies separately or through expansion, with their own pagination.
  The endpoint does not support arbitrary server-side date filters; selection and scan coverage must account for this.
  See [channel messages](https://learn.microsoft.com/en-us/graph/api/channel-list-messages?view=graph-rest-1.0)
  and [replies](https://learn.microsoft.com/en-us/graph/api/chatmessage-list-replies?view=graph-rest-1.0).
- A root post and its replies form one knowledge document. Content includes the title/subject, authors, timestamps, message text
  and original link. Sort replies deterministically; edits/removals contribute to the thread revision.
- Stable SourceId: Tenant + Team + Channel + RootMessageId. Changed replies must not create a new logical thread.
  Date filters must account for changes/replies to older roots instead of filtering solely by root creation date.
- Discovery may already return message text; Graph does not provide a completely separate metadata API here.
  However, the subflow can exclude unchanged known threads from further reply retrieval, conversion and queuing
  when a reliable revision indicator exists. ETags/timestamps must not be treated as proof of completeness without verification.
- `LoadMissing` imports new threads but does not automatically update known ones. `RefreshExisting` checks
  the selected range, including relevant reply changes. User-facing instructions must explain this distinction.
- Follow all pagination, honor `Retry-After`/throttling, and advance cursors only after persistent storage.
  An empty channel is a successful scan; missing read permission or an interrupted page is not.
- Polling is sufficient for the first version. Later,
  [Graph change notifications](https://learn.microsoft.com/en-us/graph/teams-changenotifications-chatmessage)
  can report new/changed/deleted messages; subscriptions need renewal and a reconciliation strategy.
- Reuse the existing OAuth/WebRequest infrastructure for connections and token lifecycle. Delegated and
  app access require different permissions; configure channel access explicitly, including RSC where appropriate.
  Do not repeat login inside the message-loop subflow.
- Files in messages are separate linked sources. Fetching them may require SharePoint/Drive permissions;
  therefore start with message text and add attachments separately later. Personal chats also come later, with explicit selection.
- Initially, use one catalog per consistent permission context. The existing search across the entire index
  must not accidentally return another user's content. Multi-user search requires ACL filtering, including
  permission revocation; a discovery filter alone does not protect already indexed content.

## Migration and next steps

1. **Contract and adapters first:** Define schema v1, target/profile identity, run/job ACKs and text artifacts.
   Extract shared collection/policy/conversion steps from both hubs. Preserve existing inputs and matches;
   do not artificially equate BM25 and vector scores. A shared result schema is optional, not a prerequisite for the first refactoring.
2. **Integrate existing sources:** Integrate file/directory, Website Scan/Download, IMAP with coverage and Confluence as dedicated
   Function branches. Conservatively migrate missing catalog entries from existing index/raw-cache state.
   Existing successes apply only to demonstrably compatible targets/profiles. No automatic deletion or global rebuild.
3. **Deliver Git:** Implement GitRepositoryConnection, Git List Files, Git Read File, Normalize Git Sources and the GitSources sheet.
   Support GitHub and Bitbucket through the same Function contract; optional branch, path/filter/recursion from the start.
4. **Deliver Teams:** Channel/thread normalization, connection reuse, pagination, raw/text artifacts and a target-specific queue.
   Then evaluate attachments/Drive integration, personal chats and event processing.
5. **Further sources:** SharePoint/OneDrive, Jira/Azure DevOps/helpdesk tickets, Slack and other wikis.
   They use the same contract; the logical document unit remains source-specific.

### Acceptance scenarios

- Both hubs consume the same synthetic candidates; known sources are loaded/skipped correctly according to the mode.
- Full-text first, then vector: reuse compatible files and conversions while still generating missing vectors.
- A profile change with an unchanged RawHash triggers the required work; a previous `Empty` state does not prevent new conversion.
- Two targets or overlapping runs do not acknowledge each other's jobs; cancellation between index upsert and ACK remains retryable.
- Website: valid complete download without scanning, missing-artifact repair, increased depth with URL-graph reuse.
- IMAP: missing days plus the final day, empty scans, partial failures and correct coverage commits per target.
- Git: single files, recursive/nonrecursive folders, include/exclude patterns, case-sensitive paths, branches with slashes,
  the default branch and missing branches. A push during a run does not change its pinned commit.
- Git: no content retrieval for excluded blobs when partial clone is supported; clear status when the server does not support it.
  Credential reuse, token expiration, parallel reads and clean release of the runtime session.
- Teams: paginated posts/replies, changes to old threads, throttling, cancellation, empty results and separate permission contexts.
- Filter changes limit new queue work without silently changing the existing global search scope.

Implementation uses synthetic projects, local Git repositories and simulated HTTP/IMAP endpoints.
External live accounts and published Function contents are not test prerequisites.

## Decisions required before implementation

- Final serializable connection reference between caller and subflow, based on the existing credential/OAuth model.
- Exact schema DDL, migration and adapter ACKs, especially successful empty refresh results and missing artifacts.
- Minimum supported Git version, partial-clone behavior of target servers, and size/LFS policy.
- Teams authentication model for the first deployment, plus date-range and reply coverage during polling.
- If catalogs are intentionally shared: the tenant/ACL model and permitted concurrent writers. Without this model,
  existing isolation per caller/permission context remains the default.
