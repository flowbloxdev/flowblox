# FlowBlox projects

## Saving and opening

This chapter covers local, Project Space (PS), and hybrid projects together. The destination of a save operation
determines the resulting project type. A download cache is an implementation detail, not a local editing path.

Proposed change indicators and conditional-upload protection are described separately in
[Project changes and conflict protection](concepts/project-change-tracking.md); they are not implemented behavior.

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

The local-choice dialog lists working copies only, without badges or a stable warning. Paths are relative to the
configured project directory; tooltips show absolute paths. The working action is the default, and PS is on the right.
The Close button cancels opening, just like closing the dialog window.
Explicit local-file opening and explicit PS stable selection remain available.

`ProjectOpenSelectionService` owns local discovery and the choice dialog. The central desktop PS-opening boundary uses
it for dashboard/favorites, recent PS entries, File > Open from Project Space, Tools > Manage PS projects, unpinned subflows
and interactive PS startup requests. The two PS menu commands share one picker flow. If a project is active, the existing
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

Opening or canceling the PS dialog does not change the source identity. A failed content upload must not change the
internal GUID or source PS binding, clear the local path, or rewrite local files. Server project creation and content upload are separate
requests: a failed upload can leave an empty server project that can be retried; they are not one atomic transaction.
After a successful upload, a later metadata-refresh failure does not undo the uploaded project.

### Reload, dependencies, and CLI

- Reload a hybrid project replaces local changes with its bound online content. The UI confirms discarding edits.
  An explicit stable binding is retained. CLI overwrite rules are described in [Project Space CLI](project-space-cli.md).
- An Execute Project reference without a version selects working. Explicit positive versions pin stable dependencies.
- The shared PS cache never becomes the destination of local Save merely because content was read from it.
- CLI upload uses an explicit input filename and intentionally writes its resulting PS binding to that file.
  `--new` creates a new PS project; this CLI transfer command differs from desktop PS Save As, which clears the local path.
- Distributed examples/skills have protected source paths; ordinary Save is disabled. Save As is the explicit way to
  create an editable local project.

See [Project Space content cache](project-space-cache.md) for cache/access behavior and
[Project Space CLI](project-space-cli.md) for download/edit/upload workflows.

### Verification

- `FlowBloxProjectSaveTests`: internal GUID changes, local/hybrid/PS sources, working/stable bindings, original-file
  preservation, reload from sidecars, normal-save behavior, and identity restoration on failed saves/uploads.
- `ProjectSpaceContentCacheTests` and `ProjectLauncherTests`: working/stable selection, cache and local matching.
- Desktop `--project-space-save-only`: own/foreign/stable save modes, missing-GUID recovery, and PS Save As clearing
  the model and desktop local paths while preserving the original files.
- Desktop `--dashboard-local-variant-only`: working-only choice, relative paths/tooltips, actions and cancellation.

Tests use temporary files and synthetic API responses. They do not publish real projects or execute inference models.
