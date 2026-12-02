# Providing WhatsApp as a Knowledge Source – Concept

Status: December 2, 2026. Research and design only; not implemented or verified with a real account. Work paused at the user's request.

## Goal and scope

- Use WhatsApp backups as an additional data source for knowledge processing.
- Import backups automatically at regular intervals. Manual exports, manual file transfers and UI automation of chat exports are excluded as integration approaches and fallbacks.
- One-time setup of backup settings, sync permissions and secure key provisioning is acceptable. Normal operation must not require a person to trigger backups, copy files or supply keys for each run.
- Initially target Android local backups uploaded automatically to a dedicated OneDrive or other supported storage location. Retain direct Google backup retrieval only as a secondary candidate.
- Data freshness depends on the latest WhatsApp backup; importing backups does not provide live access to messages.

## Research findings and prerequisites

- Prefer automatic local backup creation followed by one-way upload of completed encrypted database backups. This removes the dependency on unofficial Google backup retrieval, but device access and unattended sync still need verification.
- Mirroring shared WhatsApp storage does not expose the live database or protected key files in the private app directory. Import freshness is limited by successful backup creation and upload.
- OneDrive is a possible transport destination, not a WhatsApp backup reader. Its documented [Android camera backup](https://support.microsoft.com/en-us/onedrive/use-onedrive-on-android-and-ios-devices) covers photos and videos; verify a file-sync client that also uploads database files and survives background restrictions and device restarts.
- WhatsApp backups are not ordinary files that can be downloaded through the Google Drive file browser.
- [WhaGoDri from the Whapa project](https://github.com/B16f00t/whapa) provides a technical approach to retrieving Google backups, including database-only downloads. It uses an unofficial interface; reliable operation with a real account still needs to be demonstrated.
- Google credentials alone do not guarantee automated access. Initial interactive sign-in and occasional reauthentication may be necessary. Available backup metadata and its suitability for detecting changes must be assessed.
- Downloading and decrypting are separate steps. Disabling end-to-end encryption for cloud backups does not establish that a downloaded database will be directly readable.
- Disabling cloud end-to-end backup encryption does not make local `crypt14` files plaintext. Google or OneDrive authentication does not replace a database decryption key.
- Prefer a newly created `crypt15` backup with the user-managed 64-character hexadecimal backup key secured during setup. [wa-crypt-tools](https://github.com/ElDavoo/wa-crypt-tools) documents using this key instead of extracting a protected key file. Verify that the actual local backup decrypts with it before building the integration. A new key does not unlock older backups encrypted with another key.
- For `crypt14`, the usual key file is `/data/data/com.whatsapp/files/key`; for `crypt15`, the protected file alternative is `/data/data/com.whatsapp/files/encrypted_backup.key`. These are not available through ordinary folder sync; accessing them normally requires root. Root extraction is not the preferred setup path.
- A backup password is not itself the database encryption key. Do not design unattended decryption around supplying that password directly to a database parser.
- Reference tools: [wa-crypt-tools](https://github.com/ElDavoo/wa-crypt-tools), [Whapa/Whacipher](https://github.com/B16f00t/whapa) and [WhatsApp Chat Exporter](https://github.com/KnugiHK/WhatsApp-Chat-Exporter). Prefer direct SQLite queries in the flow after decryption/decompression; external parsers remain reference implementations for understanding the schema. No decryption backend has been selected; check format support, licensing and redistribution requirements before integration.
- Background on backup encryption: [WhatsApp Engineering](https://engineering.fb.com/2021/09/10/security/whatsapp-e2ee-backups/).

## Automatic alternatives and selection

- **Approach 1 — preferred candidate for private Android chat history:** keep daily WhatsApp Google Account backups enabled initially,
  automatically upload the preceding local backup to OneDrive, then decrypt/decompress and query SQLite in the flow.
  This is a technical integration using an unofficial backup-format implementation, not an officially supported WhatsApp data API.
- **Secondary candidate:** automatic Google backup retrieval with WhaGoDri. Pursue only if the local-backup transport cannot meet the requirements and repeated unattended retrieval is proven.
- **Business accounts:** the official [Cloud API with Coexistence](https://developers.facebook.com/documentation/business-messaging/whatsapp/embedded-signup/onboarding-business-app-users) provides message webhooks and an initial sync of up to six months of individual chat history. Existing group chats are not synchronized through this path; it is not a replacement for full private history ingestion.
- No universally supported automatic interface for complete private WhatsApp history has been established. If the requirement is an official, maintenance-free integration for all private chats, stop this workstream.

### Approach 1: initial Android setup and verification

1. In WhatsApp, open **Settings > Chats > Chat backup** and keep Google Account backup frequency set to **Daily** initially.
   A switch to local-only operation is not required: the [WhatsApp help page](https://faq.whatsapp.com/481135090640375/?cms_platform=android&locale=ml_IN)
   states that daily Google backups take place after the local backup. Continued automatic local backup creation with Google backup
   disabled has not been verified and must not be assumed.
2. During one-time setup, enable end-to-end encrypted backup using the **64-digit encryption key** option and store the key securely.
   Verify that the actual local backup is `crypt15` and decrypts with this key; the configuration alone is not proof.
3. Check the usual local backup directory, `Internal storage/Android/media/com.whatsapp/WhatsApp/Databases/`, for `msgstore.db.crypt15`
   or dated variants. Confirm the actual path and format on the target device rather than assuming they are identical on every phone.
4. Configure a suitable file-sync client to upload the database directory automatically and one-way to a dedicated OneDrive folder.
   OneDrive camera backup is insufficient. Verify directory permissions and background execution on the target device.
5. Before implementing the flow, observe repeated daily runs: local backup modification times must advance automatically,
   completed files must reach OneDrive and the processing PC, and decryption must succeed without recurring manual intervention.

Do not disable the existing Google backup as part of this initial approach. Local-only scheduling is a separate, unverified variant.
The next step after resuming is to verify this backup/transport/decryption chain; no implementation is authorized by this draft alone.

## Proposed processing pipeline

1. Check periodically whether a new or changed backup is available.
2. Skip unchanged backups. Retrieve new data completely into a temporary directory. Reject incomplete or invalid backups before promoting them to the valid local cache; never import a file that is still being uploaded.
3. Decrypt and decompress the database, then read chats and messages through SQLite queries in the flow. Retrieve media separately only when needed.
4. Filter messages and normalize them into local text documents grouped by chat and calendar day.
5. Pass stable source identifiers and local file paths to the shared hashing, conversion and indexing layer.

The download cache remains usable independently of indexing status. Failed indexing must not force another download of the same backup. `ReloadExisting` should allow a fresh download; the knowledge layer continues to control indexing and updates.

## File format and path-based FlowBlock draft

This section defines the intended flow and proposed blocks only. It does not introduce executable blocks or a `.fbprj`.

- Use file paths for backup, decrypted payload, database and document outputs. Do not pass full backup contents as `FileObject`,
  Base64 strings or byte-array fields between blocks. Path-based contracts avoid those copies, but bounded memory also requires
  streaming inside the selected decryption/decompression implementation; a path argument alone does not guarantee it.
- A typical single-database backup contains a WhatsApp-specific encrypted container around a zlib-compressed SQLite database.
  Decryption alone and decompression are separate operations. The useful final output is one `msgstore.db` file, not a chat folder.
- Multi-file backup variants can contain ZIP payloads instead. Detect the actual decrypted payload rather than treating every
  `.crypt15` as a ZIP or assuming that its extension identifies the payload. Initially support the verified single-database variant;
  report other variants explicitly until extraction is implemented and verified.
- Media files remain separate inputs; a folder structure of normalized chat documents is created later by the flow.
- Format references: [wa-crypt-tools library example](https://github.com/ElDavoo/wa-crypt-tools#use-as-a-library) and
  [decryption implementation](https://github.com/ElDavoo/wa-crypt-tools/blob/main/src/wa_crypt_tools/wadecrypt.py).

### Proposed reusable file blocks

| Proposed block | Inputs | Successful result | Responsibility |
| --- | --- | --- | --- |
| `FSDecrypt` | `SourcePath`, `TargetPath`, format/profile, secure key reference, overwrite policy | Verified output file path | Parse the selected encrypted container, resolve/derive its key, decrypt and verify authentication/integrity. |
| `FSEncrypt` | `SourcePath`, `TargetPath`, supported format/profile, secure key reference, overwrite policy | Encrypted output file path | Reusable counterpart for future file-encryption use cases; not needed by this import. |
| `FSDecompress` | `SourcePath`, `TargetPath`, compression format (`Zlib` for this flow), output-size limit | Decompressed output file path | Separate path-based decompression step; does not parse chats or query databases. |

- These are proposed names, not existing blocks. `FSDirectoryIteratorFlowBlock` and `CopyMoveFlowBlock` already provide path-based
  enumeration and copying and should be reused where appropriate.
- `FSDecrypt` needs an explicit `WhatsAppCrypt15` read profile. Generic AES configuration is insufficient: WhatsApp header parsing,
  key handling and authentication belong in a format-aware implementation, not in SQL or hand-configured offsets in the flow.
- Keep format-specific logic behind the reusable block contract. Start with the one verified profile; do not imply arbitrary file
  compatibility or WhatsApp encryption support in `FSEncrypt`. Its implementation is deferred until a separate encryption use case exists.
- Define `FSDecrypt` output as the authenticated payload before decompression. Some external tools already decompress by default;
  an adapter must honor this contract so the flow does not decompress the same content twice.
- Each block writes to a temporary file beside its target and publishes the target only after all checks succeed. Preserve the source,
  reject identical source/target paths, default to no overwrite, and return no successful path on failure. Remove failed temporary outputs.
- Never expose unauthenticated plaintext as successful output. Use bounded buffers where supported and cap decompressed output size.
  Resolve secrets through the existing Vault; do not put raw keys into process arguments, project files or logs.

### Intended automatic subflow

```text
Periodic invocation
  -> FSDirectoryIterator: enumerate configured synced backup directory
  -> select latest complete candidate; skip unchanged backup hash
  -> CopyMove: copy encrypted input into a local per-run staging directory
  -> verify copied snapshot is complete and consistent with selected source
  -> FSDecrypt [WhatsAppCrypt15]: snapshot -> authenticated payload file
  -> detect payload: Zlib -> FSDecompress -> msgstore.db
                     unsupported payload -> explicit failure
  -> validate SQLite database and supported WhatsApp schema; open read-only
  -> SQL queries: chats/messages/senders, chat/date filters, stable ordering
  -> normalize rows into text documents per chat/day with source metadata
  -> shared hashing/conversion/knowledge indexing subflow
  -> record successful stage checkpoints; clean up temporary files
```

- The phone's backup schedule and automatic upload are configured once outside this flow. The flow starts from a fully downloaded
  local sync directory; cloud placeholders must be hydrated. Keep decrypted files outside the cloud-synced directory.
- Unchanged size/time over an interval is only a readiness heuristic. Prefer a transport completion signal where available,
  verify the local snapshot, and require successful authentication/decompression/database validation before consuming it.
- Track retrieval/decryption/normalization and indexing separately. An indexing failure retries cached documents rather than being
  skipped because the encrypted backup hash was already seen. Prevent concurrent runs from publishing to the same target.

### SQLite processing in the flow

- Query the existing database through the shared SQLite/database infrastructure. Do not use a create-database operation for the input;
  opening a nonexistent path must fail rather than silently creating an empty database. Query the staged database read-only.
- Inspect schema/version before selecting the matching query definitions. Table names, joins and timestamp units remain provisional
  until tested on a real backup; use explicit supported schema variants and fail clearly for unknown ones.
- Use SQL for chat/group selection, message/sender joins, date filters and chronological ordering. Parameterize user-supplied filters.
  Group/day partitioning and text rendering remain flow steps, followed by the existing knowledge ingestion.
- Retain native chat/message identifiers and original timestamps. Normalize time zones explicitly before assigning calendar days;
  deterministic ordering must include a tie-breaker for messages with equal timestamps.
- Begin with text messages. Account explicitly for system events, replies, edits, deletions and non-text messages after inspecting
  the schema. Media transcription/OCR is a separate optional pipeline; SQLite alone does not turn attachments into searchable text.
- `wa.db` contact enrichment is optional and may require another source. Missing contact names must not prevent text ingestion.
  Avoid loading all messages into one flow field; select bounded chat/date batches and write documents incrementally.

## FlowBlox architecture

- Use reusable subflows for retrieval, decryption, SQLite queries and normalization. Add the proposed path-based file blocks only where
  existing components are insufficient; keep WhatsApp query definitions and orchestration in the flow.
- Keep knowledge database logic out of the backup/normalization flow. The Search Knowledge function flows introduce that layer.
- Pass the cache root directory from the calling main project and use a dedicated `whatsapp` subdirectory. This keeps datasets separate and allows a complete reset from one directory.
- Use the existing secure configuration/Vault for secrets. Do not write passwords, tokens or decryption keys into XLSX workbooks, project files or logs.
- Preliminary output contract: `SourceId`, `FilePath`, `Title`, chat identifier and date. Finalize the contract after inspecting the actual parser output.

## Source configuration and identity

- Provide a dedicated `WhatsAppSources` sheet with an English information box matching the other source sheets.
- Candidate fields: backup source or local path, `ChatFilter`, `StartDate`, `EndDate` and optional `IncludeAttachments`. Finalize the schema after proving automated retrieval.
- Contact and group names are display names and may not be unique. Prefer native chat IDs for source identity; use display names or phone numbers for understandable selection.
- Allow at most one start/end pair per backup source and chat filter. Blank boundaries should include all available history or the current day, respectively. Account for overlaps between unfiltered entries and individual chat filters when designing the final schema.
- Offer an additional groups/contacts mode only if the parser can distinguish them reliably.

## Incremental processing: difference from IMAP

- A backup is a mutable snapshot. A previously processed calendar day may contain additional or changed messages in a later backup.
- Do not simply subtract previously processed date ranges using the IMAP model. Detect backup changes first, then compare content per chat/day.
- Daily documents require stable source identifiers and content hashes. Changes to existing daily documents need an explicit update policy.
- If knowledge processing must remain strictly insert-only, investigate stable message IDs or a suitable document partitioning strategy instead. Do not silently change existing loading modes.

## Next steps

1. **Prove automated backup and transport:** Using an explicitly provided Android test setup, verify scheduled local backup creation, sync-client access to database files and repeated unattended one-way uploads. Check background restrictions, device restarts, failed uploads and freshness monitoring. Do not reuse account credentials from existing configurations without authorization. Evaluate direct Google retrieval only if needed.
2. **Prove decryption:** Identify the actual backup format and legitimately available keys, then successfully open a real database. A missing required key is a blocker for this access path.
3. **Verify SQLite queries:** Use a small controlled dataset to inspect schema variants, chat IDs, display names, groups, timestamps/time zones, message IDs, media references and changed or deleted messages. Compare query results with the known dataset; an external parser may assist as a reference.
4. **Define incremental behavior:** Cover unchanged backups, additional messages on an existing day, filter changes and forced reloads. Decide the update policy for daily documents.
5. **Build a small subflow prototype:** Implement the download/normalization contract and local cache first; add the XLSX sheet and knowledge integration afterward.
6. **Test periodic operation:** Cover repeated runs, expired authentication, interrupted sync, incomplete downloads, missing or changed keys and failed indexing. Exceptional reauthentication must be reported as a service interruption; recurring interactive sign-in is not acceptable normal operation. Failures and stale backups must be visible; a failed run must not appear to be a completed import.

**Decision gate:** Implement the full integration only after successful retrieval and decryption. If this approach cannot provide sufficiently reliable automation, document that as a blocker. Manual chat exports are not a substitute for the requested feature.
