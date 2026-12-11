# Project state and conflict protection

Status: open; API revision foundation implemented locally, FTP deployment pending. Client changes are deferred.
Updated: 2026-12-11. Resume client work after confirmed FTP deployment; state/history/UI implementation requires approval.

Extends [project opening and saving](../flowblox-projects.md). First delivery: independent local/PS save indicators,
central change tracking and asynchronous remote checks. Atomic server-side overwrite protection follows separately.

## Decisions

- Use one Core `IProjectStateService` / `ProjectStateService` with state scoped to the active project session.
  It exposes observable state through `INotifyPropertyChanged`; UI adapters marshal notifications onto their UI thread.
- Keep local save state, PS save state and PS remote comparison independent. A single mutable `IsDirty` cannot represent all three.
- Use action history as the main change trigger, with explicit notifications for external edits and Assistant operations.
  Clearing history is not saving. Undoing back to a saved content state clears the corresponding dirty indicator.
- Use the server-owned positive integer `Revision` as the PS concurrency token. New and migrated workings start at 1;
  unknown client state is null, never 0. `UpdatedAt` remains ordinary display metadata and is not compared as a revision.
- Put status groups at the left of the Project Panel footer; keep connection legends on the right. Use a compact window-title
  marker for pending saves. Failure to check PS never blocks opening or editing.

## Reviewed implementation baseline

- [ProjectChangelist](../../FlowBlox.UICore/Models/ProjectChangelist.cs) raises `Changed` for Add, Undo, Redo and ClearChanges.
  The event carries no reason; CanUndo/ChangeIndex do not establish whether current content has been saved.
- [FlowBloxActionHistoryService](../../FlowBlox.Avalonia/Services/FlowBloxActionHistoryService.cs) registers actions through the
  current changelist. It is the host adapter, not a Core-wide persisted-content change service.
- [AiAssistantChatViewModel](../../FlowBlox.UICore/ViewModels/AiAssistantChatViewModel.cs) captures before/after snapshots for a
  completed prompt. Normal completion does not explicitly clear editor history. Assistant Undo/Redo restores the project;
  the component provider creates a fresh changelist when the registry is replaced. Read-only and failed prompts need separate handling.
- The sibling FlowBlox API implements optional ExpectedRevision, row-locked conditional updates and exact Revision/UpdatedAt
  responses. Content responses carry their matching working Revision too. Timestamp-based revision logic has been removed.
  This is local source only, not deployed. Legacy clients remain unconditional.
  [UpdateProjectAsync](../../FlowBlox.Core/ExternalServices/FlowBloxWebApi/FlowBloxWebApiService.Projects.cs) has not yet been adapted
  to send the condition or read returned revisions. The PS save window fetches metadata afterward for display; project/local-data models
  do not yet retain that revision as a baseline. The cache reads metadata but returns content bytes, not a project revision contract.
- Installer-check failures use the application notification service. Reuse this infrastructure and semantic warning styling,
  not a new message mechanism. [UI feedback](../ui-feedback.md) and [DarkStyle](../ui-style-manifest.md) remain authoritative.

## Observable state

| Property | Values | Meaning |
| --- | --- | --- |
| `LocalSaveState` | NotApplicable, Saved, Unsaved | Current state versus the last successful local save; only applicable when a local path exists. |
| `ProjectSpaceSaveState` | NotApplicable, Saved, Unsaved, Unknown | Current publishable content versus the last successfully loaded/published PS content. |
| `RemoteComparisonState` | NotApplicable, Checking, Current, Outdated, Conflict, Unknown | Newer server content versus the remembered PS baseline and own changes. |
| `IsNewProject` | Boolean | Neither a local path nor a PS binding exists. Show Unsaved even before the first edit. |
| `IsDirty` | Derived Boolean | New project, or pending changes at an applicable local/PS destination. Unknown alone is not proof of edits. |

Expose the project-facing `IsDirty` as a read-only, nonserialized projection of service state. Destination-specific properties
remain authoritative; do not reset global dirty state on every save. Current/Outdated/Conflict are comparison states, not save states.
`PS Saved + Outdated` means the local content matches its remembered PS baseline, but the server has advanced.

Use these rules for working projects with a known baseline:

| Current server Revision | Own changes since PS baseline | Comparison |
| --- | --- | --- |
| Equal to baseline | Either | Current; PS save state independently indicates Saved or Unsaved. |
| Greater than baseline | No | Outdated. |
| Greater than baseline | Yes | Conflict; conflict implies a newer remote revision. |
| Less than baseline | Either | Unknown with a warning about inconsistent server metadata; never downgrade the baseline. |
| Missing/unavailable or baseline missing | Either | Unknown; retain last successful observation/time as explicitly stale information. |

Compare revisions numerically for status and by exact equality for uploads. UpdatedAt is only for display; date format,
precision and clock changes must not affect conflict detection. Metadata-only and content-only saves both increment the
working revision once; a combined publication still increments only once. Stable version numbers are a separate contract.
A baseline-less legacy project must not be labeled Current or Saved just because its file opened successfully.
Pinned stable snapshots are immutable: show Stable and compare against that pinned snapshot, not the mutable working Revision.

## Presentation

The Project Panel footer contains two groups when both destinations exist:

`[HDD icon] Saved/Unsaved    [PS icon] Saved/Unsaved [Outdated/Conflict/Unknown when applicable]`

- Local-only: HDD group. PS-only: PS group. New, unbound project: document/new-project icon with Unsaved.
- Use the existing PS icon and an appropriate HDD icon. Small status glyphs/labels communicate changes without requiring hover.
  Tooltips explain destination, path or PS binding, baseline/server time and last-check result. Accessible names carry the same meaning.
- Saved and Current are quiet/neutral; Unsaved and Outdated use amber, Conflict uses error red; Unknown uses a warning glyph
  and subdued text. Checking uses a subtle progress indicator. Do not rely on color alone or add a permanent success banner.
- Omit the routine Current comparison label from the footer to limit clutter; keep it in the tooltip. The PS Saved label does not
  claim freshness while comparison is Unknown or Checking. Stable gets an explicit label rather than a misleading update action.
- Window title: append `*` if an applicable destination is Unsaved, or `Unsaved` for a new project. Destination details live in the
  footer. A local save removes the marker only if no PS changes remain; remote Outdated alone does not add the dirty marker.
- The footer belongs to project content, not the global menu bar. Its presenter observes the central service; no duplicated state logic.

## Expected transitions

| Operation | Local save state | PS save state | Remote comparison |
| --- | --- | --- | --- |
| New project | NotApplicable | NotApplicable | NotApplicable; show new-project Unsaved. |
| Open local-only file | Saved | NotApplicable | NotApplicable. |
| Open PS working with coherent revision/content | NotApplicable | Saved | Current, then asynchronous refresh if needed. |
| Open hybrid | Saved | Compare content with persisted PS baseline | Checking, then compute result. |
| Create first PS project / PS Save As | NotApplicable | Saved | Current for the submitted content and returned revision. |
| Save PS-only project locally | Saved | Preserve PS state | Preserve comparison; now hybrid. |
| Edit hybrid project | Unsaved | Unsaved for publishable changes | Current stays Current; Outdated becomes Conflict. |
| Save hybrid locally | Saved | Preserve PS state | Preserve comparison; saved local changes can still conflict. |
| Successfully update hybrid in PS | Saved if its automatic local write also succeeds | Saved for submitted content | Current at returned revision. |
| PS update succeeds, local persistence fails | Unsaved | Saved for submitted content | Current; report the local failure independently. |
| Local Save As | Saved under new internal GUID | NotApplicable; clear former PS binding/baseline | NotApplicable. |
| PS Save As | NotApplicable; clear active path, preserve original files | Saved under new internal/PS GUIDs | Current. |
| Server advances while client content is unchanged | Preserve local state | Saved relative to baseline | Outdated. |
| Server advances with own changes already present | Preserve local state | Unsaved | Conflict. |
| Undo / Redo / Assistant Restore | Recompare with local save checkpoint | Recompare with PS checkpoint | Recompute against last known remote revision. |
| Cancel or failed save/upload | Preserve previous checkpoints | Preserve previous checkpoints | No successful save implied. |

A save acknowledges only the exact content submitted. Edits made while saving remain Unsaved. Read-only requests, notifications,
selection changes and clearing undo history must not mark content dirty. Local input overrides affect local persistence only;
they do not make publishable PS content Unsaved. Metadata-only local changes must still be written even when no content marker is shown.

## Changes, checkpoints and Assistant integration

The Core service owns independent local and PS checkpoints; history events trigger recomputation, not arbitrary timestamp edits.
Use content fingerprints/savepoints to detect returning to a saved state, history branching, and saved-but-unpublished edits after reopening.
Do not hash the entire graph on every property event: coalesce changes and calculate once per committed action/batch or save/check operation.
A new action invalidates affected fingerprints and announces state changes promptly; complete content comparison resolves Undo equality.

Extend the existing action/change boundary with typed reasons such as ContentChanged, Undo, Redo, HistoryReset and ContentReplaced.
The UICore changelist adapter sends these to Core; Core must not depend on UICore types. Audit property edits, fields, input files,
connections, layout, imports and Assistant tools for missing action registration. Do not claim universal coverage until this audit passes.
Keep transaction-debug history separate: opening/closing a registry transaction is not proof that persisted content changed.

Assistant project edits form an external change batch. Track whether at least one successful write to the active project occurred;
do not depend on existing editor actions, which do not cover Assistant writes reliably. After the run finishes, clear the editor's
undo/redo history once if any such write occurred, even if later writes restored the original content. On cancellation or failure,
apply the same rule to already committed writes. No-write/read-only runs do not clear user history. A denied or rolled-back write
does not count; unrelated file/service writes do not clear the active project's history. Component edits count for the containing project.
Notify the state service about committed project writes and compare content against the unchanged save checkpoints after the batch.
Clearing history never labels content Saved, resets a checkpoint or advances the PS revision. Keep the Assistant's own whole-operation
Undo/Redo; content comparison determines whether its writes leave pending changes, independently of whether history was cleared.
Snapshot restore replaces content and clears stale editor actions, then recomputes dirty state against the actual latest save checkpoints.
Preserve checkpoints, PS revision and binding state across registry replacement; restoring a snapshot must not pretend to undo a real disk
save or server publication. A stale snapshot with a different project identity must not rebind the active project's saved destinations.

## Persistence and server revisions

Persist PS binding, `BaselineRevision`, PS baseline fingerprint/hash format and required checkpoint metadata in `.fblocaldata`.
PS-only sessions retain this state in memory until a local save. Do not put personal/tracking metadata in uploaded project content.
No local last-modified timestamp is required for dirty management. Local Save preserves the remembered PS revision and never
advances it to a newly observed server value. Preserve distinct `ObservedRevision` and `BaselineRevision` in service state.
Keep UpdatedAt separately for display only. Do not derive Revision from it or store a client-generated revision on SaveContent.

Fingerprint the deterministic published project definition and extension payload, excluding local overrides, credentials, runtime data
and tracking state. Normalize formatting/generated serialization references while preserving identity, references and meaningful array order.
Persisting a PS fingerprint is necessary: an IsDirty flag reset at local file load would lose previously saved but unpublished changes.
Local checkpoints also cover local-only data. Ordinary Save advances only its successful destination checkpoint.

Implemented API foundation: create and content-update responses return the exact committed `Revision` and `UpdatedAt`.
The server stores Revision in the working row in the same transaction as SaveContent; it is not embedded into uploaded project JSON.
Next, retain the successful revision in project session state before writing a hybrid sidecar and notify dependent state.
CLI and Assistant publication must use the same path. Working downloads already return content, Revision and UpdatedAt together;
the client/cache must preserve that association instead of taking a baseline from an unrelated metadata fetch.
If a future compatibility fallback reads metadata after upload, it must verify the submitted content before adopting that revision.
Without a coherent result, show publication succeeded but comparison Unknown. Never invent or increment a client-side revision.

## Asynchronous checking and notifications

Start the check after opening any PS-bound project, without blocking UI or running it on the UI thread. Reuse existing login/session
credentials without unexpected interactive background prompts. Apply timeout/cancellation, coalesce duplicate requests and marshal state updates.
On close, project replacement, rebinding or reload, cancel old work and reject late results using a session/binding generation.
Never swallow failures: log a technical error and publish a localized Warning through the existing AppNotification service with a stable
per-project notification ID and Retry action. Expected close/switch cancellation is silent. Missing access/baseline and lower server revisions
are explicit Unknown cases, not Current. Retain the last known observation for details; do not clear a proven divergence merely on timeout.
A successful retry updates the comparison and dismisses/replaces its warning. Deduplicate repeated failures; no modal opening error.

In the local-working versus PS opening dialog, show candidate state and require an explicit choice on divergence or Unknown.
Keep opening the local file possible offline. Ordinary local execution remains offline unless the caller explicitly requests a PS check.
Later CLI/Assistant status responses use the same states and structured failure reasons. No background reload, merge or upload.

## Delivery boundary and acceptance

1. API-only work is complete locally in `C:\Projekte\other\flowblox-api`: optional `ExpectedRevision`, committed/conflicting
   Revision responses, working content/revision reads, a default-1 BIGINT migration, row-locked comparison, tests and
   `docs/project-revisions.md`. UpdatedAt remains display metadata; timestamp concurrency logic is removed. No deployment was performed.
2. Deploy the API by FTP first. After deployment is confirmed, resume the client contract and baseline propagation work.
   The initial client transport changes were withdrawn to preserve this sequencing.
3. On approval, implement central observable state, change/history adapters, Assistant write-completion integration, checkpoints,
   footer/title presentation and asynchronous opening checks with existing notifications.
4. Propagate baselines into every application writer and add pre-publication conflict dialogs and rollout requirements.
   Explicit overwrite still checks the newly reviewed revision. Legacy requests without a condition remain unconditional;
   until all writers use conditional publication, status checks alone cannot prevent concurrent overwrites.

Test all local/PS/hybrid transitions above, plus new projects, legacy baselines, stable bindings, offline/lower/missing revisions,
mutation during upload, partial local-write failure, retries, stale async results, revision persistence and date-independent comparisons. Verify save then Undo then Redo,
history clear without mutation, history branching, local-only overrides, Assistant read-only/edit/cancel/partial failure/Restore, and reload
of a locally saved PS-dirty project. UI checks cover icon groups, title markers, tooltips/accessibility and warning reuse/dismissal.
The API tests cover two competing updates against one revision, migration preservation and content-save revision consistency.
Future client integration must retain the successful response token and surface conflicts without partial metadata publication.
External filesystem edits while open require a separate file-set overwrite check; they are not PS revision conflicts.
