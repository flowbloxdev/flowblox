# FlowBlox projects

## Saving and opening

This chapter covers local, Project Space (PS), and hybrid projects together. The destination of a save operation
determines the resulting project type. A download cache is an implementation detail, not a local editing path.

Independent save indicators and revision-based conditional uploads are implemented by the central project state service.
See [Project changes and conflict protection](concepts/project-change-tracking.md) for the state model and delivery limits.

### Identity and storage

| State | Active local path | PS binding | Meaning |
| --- | --- | --- | --- |
| New, unsaved | Empty | None | In-memory project with an internal project GUID. |
| Local | `.fbprj` path | None | Independent filesystem project. |
| PS only | Empty | PS GUID, endpoint, optional version | Loaded on demand from PS; no local editing destination. |
| Hybrid | `.fbprj` path | PS GUID, endpoint, optional version | Local project associated with a PS project. Local edits and online content can differ. |

- `ProjectGuid` is the internal identity stored in `.fbprj`. Explicit Save As creates a new internal identity.
- `ProjectSpaceGuid` identifies the server project. It is distinct from the internal GUID.
- `ProjectSpaceVersion = null` means working; a positive number selects an immutable stable snapshot.
- PS GUID, version, endpoint and local input overrides live in `.fblocaldata`, not `.fbprj` or the uploaded content ZIP.
- `.fbdeps` contains extension dependencies. Moving a local project should include its sidecars.
- The active project's file path, the desktop's recent path, and the project manager's active path must agree.

### Opening

| Action | Result |
| --- | --- |
| Open local `.fbprj` | Read the file and sidecars. No PS binding means local; a binding means hybrid. |
| Open PS working | Load the requested GUID with no version; use validated shared cache content where possible. |
| Open an explicitly selected PS stable | Load that fixed version. Do not silently substitute working or the newest stable. |
| Open PS working with matching local workings | Offer current local working or PS through the shared selection service. Match GUID and endpoint, search the configured project directory recursively. |
| Only local stables match a PS working request | Open through the normal PS path without a local-choice dialog. |
| Choose local working in the dialog | Open the most recently modified matching working file, including its local edits. |
| Choose PS in the dialog | Keep the PS shortcut and existing cache/access checks. Do not replace it with a local file. |
| Cancel the local-choice dialog | Cancel opening. |
| Open recent project | Reopen its stored local path or PS reference according to the recent entry. |

The local-choice dialog lists working copies only, without badges or a stable warning. It shows the PS comparison for the
working that the local action opens: RemoteChanges is amber, Conflict is red, and unavailable or unverifiable comparisons are
Unknown. A verified Current result requires a persisted revision and matching file/checkpoint hashes. Paths are relative to the
configured project directory; tooltips show absolute paths. The working action is the default, and PS is on the right.
The Close button cancels opening, just like closing the dialog window.
Explicit local-file opening and explicit PS stable selection remain available.

The Project Space picker defaults to the working version in My Projects and to the latest available stable
version in public search, with a working-version fallback. It remembers the selection separately for each list.
A numbered stable selection is remembered only for its Project Space endpoint and project. The Open button,
double-click and Enter use the same selection. The following opening dialog offers matching local copies.

`ProjectOpenSelectionService` owns local discovery and the choice dialog. The central desktop PS-opening boundary uses
it for dashboard/favorites, recent PS entries, **Project Space > Open from Project Space**, unpinned subflows
and interactive PS startup requests. If a project is active, the existing
project-switch/save-reminder confirmation comes first. It authorizes switching but does not unload the current project.
`ConfirmProjectSwitchAndOpenAsync` continues to the pickers asynchronously. `ProjectOpenService` resolves the final source
and raises its synchronous `BeforeOpen` event exactly once, immediately before invoking the loader. The desktop subscribes
to that event and closes/unloads any active project there. Canceling an earlier picker or working/PS choice emits no event
and preserves the current project. A committed load failure after `BeforeOpen` leaves the dashboard. Explicit stable selections bypass local working resolution. Explicit reload and
headless execution keep their existing source contracts and do not display this interactive chooser.

### Local saving

| Source | Save | Save As |
| --- | --- | --- |
| New, unsaved | Choose a destination; keep the internal GUID; become local. | Choose a destination; create a new internal GUID; become local. |
| Local | Write the current file and sidecars; preserve identity. | Write the chosen destination with a new internal GUID. |
| PS working, no local path | Choose a destination; preserve internal GUID and PS binding; become hybrid. | Write a new independent local project; clear all PS binding. |
| Hybrid working | Write current local file and sidecars; keep PS binding. No upload. | Write an independent local project with a new internal GUID and no PS binding. |
| Stable source | A normal local save materializes/preserves its explicit stable binding; it does not update PS. | Fork an independent local project with a new internal GUID and no PS binding. |

Save As clears PS GUID, version and endpoint both in memory and in the destination sidecar, while retaining local
input values and project content. A distinct destination leaves the original files unchanged. Choosing an existing
destination follows the file picker's overwrite confirmation. Canceling the picker changes nothing.

### Project Space saving

| Action/source | Internal GUID | PS identity | Local files and active path |
| --- | --- | --- | --- |
| Update own working, PS only | Keep | Keep | No local destination is created. |
| Update own working, hybrid | Keep | Keep | Persist current project and binding to its existing local file. |
| Create first PS project from an unsaved project | Keep its initial identity | New PS GUID, working | Remain PS only. |
| PS Save As from an existing local, PS, or hybrid project | New | New PS GUID, working | Clear active local path. Leave original local files and sidecars unchanged. Create no local copy. |
| Stable or foreign PS source | New when creating a project | New PS GUID, working | Update is unavailable; only Create new project is offered. |

Creating from an existing project is the PS Save As operation, even if the UI calls the tab **Create new project**.
After PS Save As, the active project is PS only. The next local Save opens the file picker and creates a hybrid
association with the new PS GUID. It must not reuse the original local path. A subsequent local Save As creates
an independent local project instead.

The desktop dialog, CLI and batch check-in share `ProjectSpaceSaveService`. Creating a project sends its metadata
and definition together. A failed upload preserves the internal GUID, source binding and local files. An update uses
the working copy's remembered revision. After a successful upload, a local persistence failure is reported separately.

### Check in flows

The **Project Space** menu offers opening, pulling the working version, saving one project and checking in flows.
**Check in flows** lists the current flow and its dependencies. Project Space references without an eligible local
working copy and unchanged working copies confirmed current in Project Space appear as **Not applicable** and have
no save action. Rows load asynchronously and use the working copy's project state to check synchronization.
A local project is created as private, with Function classification for a dependency
or Solution classification for the current flow. Enter its description in the list if it is missing.

- **Save to Project Space** publishes the working copy and saves its Project Space binding in local metadata.
- **Save locally** writes the working copy to disk. A caller can keep a new Project Space reference locally before publication.
- **Save to Project Space and link** is the default for new local dependencies with editable callers. After publication,
  it replaces the local path in each caller with the Project Space GUID. It saves detached callers to disk and edits
  the active caller in memory. An active caller with **Do not save** retains this as an unsaved change.
- **Do not save** skips that row. The toolbar can assign the same action to all compatible rows.

Dependencies publish before callers and the current flow publishes last. One working file is published once even if
several blocks call it. If an upload fails, check-in stops at that row and keeps the projects already published.
The actions in this dialog publish working revisions, with stable version creation handled separately.

**Tools > Manage subflow versions** controls local version overrides for Project Space calls. Calls by file path
appear as **Not applicable** in the version column. **Reset all to default** clears those overrides
and rebuilds the graph immediately. Save the project locally to preserve the reset. **Check sync status** in that
dialog compares local working copies with Project Space on demand.

### Reload, dependencies, and CLI

- Reload a hybrid project replaces local changes with its bound online content. The UI confirms discarding edits.
  An explicit stable binding is retained. CLI overwrite rules are described in [Project Space CLI](project-space-cli.md).
- Execute Project defaults to the latest downloadable stable version and falls back to working. Select **Working**
  to follow the working version or **Manual** with a positive version number to pin a stable dependency.
- The shared PS cache never becomes the destination of local Save merely because content was read from it.
  Cache-only execution retains the content baseline but reports its unverified remote comparison as Unknown.
- CLI upload uses an explicit input filename and intentionally writes its resulting PS binding to that file.
  `--new` creates a new PS project; this CLI transfer command differs from desktop PS Save As, which clears the local path.
- Distributed examples/skills have protected source paths; ordinary Save is disabled. Save As is the explicit way to
  create an editable local project.

See [Project Space content cache](project-space-cache.md) for cache/access behavior and
[Project Space CLI](project-space-cli.md) for download/edit/upload workflows.

### Save state and conflicts

Each project session owns a `ProjectStateService`, exposed as `FlowBloxProject.State`. `IsDirty` is a read-only,
nonserialized projection. Local and PS save checkpoints are independent: a local save can leave unpublished changes,
and Undo/Redo compares content with both checkpoints. Clearing editor history does not acknowledge a save.
The local destination uses `ProjectSaveState.Saved/Unsaved`. PS content uses the separate
`ProjectSpaceContentState.Saved/LocalChanges`; server comparison uses `ProjectRemoteComparisonState.RemoteChanges`
or `Conflict` when newer remote content is known. The CLI exposes the same directional enum names.

The Project Panel footer shows applicable HDD and PS groups, or Unsaved for a new project. The HDD group retains
Saved/Unsaved. The PS group combines content and remote comparison into one label: Saved, Local changes,
Remote changes or Conflict. Local changes are not yet published to PS; Remote changes are present in PS but absent
from the local working. Conflict means both sides changed. Saved uses muted petrol blue; local/remote changes use
muted amber, and Conflict uses a restrained rose red. Icon and label share their color. Checking has a progress
indicator, and unchanged pinned versions show Stable. Unknown labels/icons and routine Current status stay in the tooltip. The title appends `*` while any
applicable destination is unsaved. Remote divergence alone does not set this marker.

Working content downloads retain their matching positive `Revision` and `UpdatedAt`, including through the shared
cache. Updates send the remembered `ExpectedRevision`. A 409 leaves the baseline and local files unchanged,
records the conflicting observation and reports the conflict; there is no unconditional retry. Unknown revisions
remain unknown and cannot authorize an update. Reload or create a separate project to recover a legacy binding.
Stable version numbers remain independent of working revisions.

Content checkpoints and server revisions are independent: a project downloaded from an older API without Revision
still has a known content baseline. It displays PS Saved/Unsaved and updates the dirty title when content changes.
Only the remote comparison remains Unknown; conditional working updates remain blocked until a valid revision is available.
If no content checkpoint exists either, the PS save state remains Unknown. Local input overrides do not affect PS status.

The `.fblocaldata` sidecar persists the PS revision, its content fingerprint and fingerprint format. It also stores
the published-content fingerprint of the last local save and hashes of the project/dependency files so the source
chooser can compare a candidate without loading extensions. A local save never adopts a newly observed revision.
A missing or incompatible checkpoint and externally changed files leave comparison unknown; the chooser omits
that status line. When local content is verifiable, the chooser uses the same combined PS label as the footer,
including Local changes even if the server revision is unavailable.

Opening starts an asynchronous metadata check using existing credentials. Failure does not block editing; the
existing application notification service provides a warning and Retry. Closing, replacing or rebinding a session
invalidates pending replies. No background reload, merge or publication occurs.

Runtime warning/error banners change only the displayed node position; model coordinates remain canonical.
Showing, clearing or saving these banners does not create unsaved content, and move Undo restores canonical coordinates.

Editor actions and coalesced component/nested-object notifications trigger content comparison. Project metadata and
input-file dialogs also notify explicitly. Assistant writes are compared independently of action history, including
partial failures. A completed project write batch clears editor history once while preserving save checkpoints.
Read-only requests and canceled component transactions do not clear history. Component writes count only when
the containing transaction reaches the project; Assistant snapshot restoration preserves the latest destinations,
revision and real save checkpoints instead of restoring old storage metadata.

Desktop publication combines changed metadata and content in one conditional update. Only the exact returned
revision and timestamp become the new baseline. A subsequent local-write failure is reported independently:
PS remains Saved while local persistence remains Unsaved. CLI uploads use the same transport/checkpoint contract,
return revisions, and include conflict codes and observed revisions in structured failures.

External filesystem overwrite protection remains separate from PS revision checks. Status does not make project
file writes atomic across all sidecars, and it cannot protect against legacy server clients that omit conditions.

### Runtime and editor transactions

`FlowBloxRuntime.Execute` holds an `AsyncLocal` registry scope bound to its project's registry for the
entire execution, including initialization, error handling and cleanup. Opening a property dialog on
the UI thread must not redirect runtime graph traversal or field resolution to the dialog's working
copies. The editor keeps its own current transaction; disposing the runtime scope restores the
previous execution context without committing or cancelling that transaction.

`BaseRuntime` retains the registry chosen at construction. Regular runtimes explicitly choose the
project registry, including their start block. Transient and unit-test runtimes retain the caller's
registry, which may be an editor working copy. Their lifecycle entry points, test execution and
generation use scoped access to that captured registry; required-input validation reads it as well.
Scopes flow to child tasks through the normal execution context and restore the caller's context on exit.

### Verification

- `ProjectStateTests`: independent checkpoints, history reset and Undo/Redo, revision conflicts, stale replies, local-only overrides,
  partial local persistence failure, rebinding and snapshot restoration against the latest real save checkpoints.
- `FlowBloxProjectSaveTests`: internal GUID changes, local/hybrid/PS sources, working/stable bindings, original-file
  preservation, reload from sidecars, normal-save behavior, and identity restoration on failed saves/uploads.
- `ProjectSpaceContentCacheTests` and `ProjectLauncherTests`: working/stable selection, cache and local matching.
- Desktop `--project-state-only`: destination status/color rendering, source chooser cancellation, delayed snapshot
  restoration and runtime notification/move/save checkpoints.
- Desktop `--project-space-save-only`: own/foreign/stable save modes, missing-GUID recovery, and PS Save As clearing
  the model and desktop local paths while preserving the original files.
- Desktop `--dashboard-local-variant-only`: working-only choice, relative paths/tooltips, actions and cancellation.

Tests use temporary files and synthetic API responses. They do not publish real projects or execute inference models.
