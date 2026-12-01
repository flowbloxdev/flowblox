# Providing WhatsApp as a Knowledge Source – Concept

Status: December 1, 2026. Research and design only; not implemented or verified with a real account.

## Goal and scope

- Use WhatsApp backups as an additional data source for knowledge processing.
- Import backups automatically at regular intervals. Manual chat exports and their processing are outside the scope of this concept.
- Initially target Android backups stored in a Google account. A locally available backup can serve as input for the technical prototype.
- Data freshness depends on the latest WhatsApp backup; importing backups does not provide live access to messages.

## Research findings and prerequisites

- WhatsApp backups are not ordinary files that can be downloaded through the Google Drive file browser.
- [WhaGoDri from the Whapa project](https://github.com/B16f00t/whapa) provides a technical approach to retrieving Google backups, including database-only downloads. It uses an unofficial interface; reliable operation with a real account still needs to be demonstrated.
- Google credentials alone do not guarantee automated access. Initial interactive sign-in and occasional reauthentication may be necessary. Available backup metadata and its suitability for detecting changes must be assessed.
- Downloading and decrypting are separate steps. Disabling end-to-end encryption for cloud backups does not establish that a downloaded database will be directly readable.
- Determine the actual backup format and required keys using a test case. `crypt14` typically requires a protected key file; depending on the backup configuration, `crypt15` may involve a 64-digit key. Google authentication does not replace this key.
- Candidate tools: [Whapa/Whacipher](https://github.com/B16f00t/whapa) and [WhatsApp Chat Exporter](https://github.com/KnugiHK/WhatsApp-Chat-Exporter). The latter is relevant here solely as a reader/parser of native backup databases. No tool has been selected; check format support, licensing and redistribution requirements before integration.
- Background on backup encryption: [WhatsApp Engineering](https://engineering.fb.com/2021/09/10/security/whatsapp-e2ee-backups/).

## Proposed processing pipeline

1. Check periodically whether a new or changed backup is available.
2. Skip unchanged backups. Download new data completely into a temporary directory before promoting it to the valid local cache.
3. Decrypt the database and read chats and messages. Retrieve media separately only when needed.
4. Filter messages and normalize them into local text documents grouped by chat and calendar day.
5. Pass stable source identifiers and local file paths to the shared hashing, conversion and indexing layer.

The download cache remains usable independently of indexing status. Failed indexing must not force another download of the same backup. `ReloadExisting` should allow a fresh download; the knowledge layer continues to control indexing and updates.

## FlowBlox architecture

- Prefer reusable subflows for retrieval, decryption and normalization, backed by an appropriate external tool. Introduce a dedicated FlowBlock only if existing components are insufficient.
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

1. **Prove automated retrieval:** Using an explicitly provided test account, verify sign-in, backup enumeration, database download and repeated unattended retrieval. Do not reuse account credentials from existing configurations without authorization.
2. **Prove decryption:** Identify the actual backup format and legitimately available keys, then successfully open a real database. A missing required key is a blocker for this access path.
3. **Evaluate the parser:** Use a small controlled dataset to inspect chat IDs, display names, groups, timestamps/time zones, message IDs, media references and changed or deleted messages.
4. **Define incremental behavior:** Cover unchanged backups, additional messages on an existing day, filter changes and forced reloads. Decide the update policy for daily documents.
5. **Build a small subflow prototype:** Implement the download/normalization contract and local cache first; add the XLSX sheet and knowledge integration afterward.
6. **Test periodic operation:** Cover repeated runs, expired authentication, incomplete downloads, missing keys and failed indexing. Failures must be visible; a failed run must not appear to be a completed import.

**Decision gate:** Implement the full integration only after successful retrieval and decryption. If this approach cannot provide sufficiently reliable automation, document that as a blocker. Manual chat exports are not a substitute for the requested feature.
