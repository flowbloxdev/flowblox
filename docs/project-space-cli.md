# Project Space command line

`FlowBlox.CLI.exe project-space` provides Project Space commands without loading Avalonia or WPF UI.
The desktop application keeps its normal project-opening arguments; CLI execution uses the `run` command.
Downloads use working Project Space content. Reload preserves an existing stable-version binding; other CLI commands do not select versions.
Upload of a local stable version requires `--new` to create a new project instead of updating working content.

See [FlowBlox projects - saving and opening](flowblox-projects.md) for the combined local, PS-only and hybrid behavior,
including the distinction between desktop PS Save As and CLI upload to an explicit local file.

## Commands

```powershell
# Help; no UI and no login.
.\FlowBlox.CLI.exe project-space --help | Out-String

# List public projects anonymously, optionally searching their names.
.\FlowBlox.CLI.exe project-space --list-ps-projects --query "IMAP" | Out-String

# List your private projects using remembered credentials.
.\FlowBlox.CLI.exe project-space --list-ps-projects --private | ConvertFrom-Json

# Include your own public projects as well.
.\FlowBlox.CLI.exe project-space --list-ps-projects --mine | ConvertFrom-Json

# Filter by project purpose; omit this option to include all classifications.
.\FlowBlox.CLI.exe project-space --list-ps-projects --classification Function | ConvertFrom-Json

# Download to the configured project directory.
.\FlowBlox.CLI.exe project-space --download-ps-project <PS-GUID> --private | Out-String

# Choose a different working directory; explicitly replace existing local files.
.\FlowBlox.CLI.exe project-space --download-ps-project <PS-GUID> --private --directory .\work --overwrite | Out-String

# Refresh an existing hybrid project in place from the current online content.
.\FlowBlox.CLI.exe project-space --reload-ps-project .\work\Example.fbprj --overwrite | Out-String

# Reload a private project using remembered credentials.
.\FlowBlox.CLI.exe project-space --reload-ps-project .\work\Example.fbprj --overwrite --private | Out-String

# Inspect the saved local working against server revision metadata; no content download or writes.
.\FlowBlox.CLI.exe project-space --status-ps-project .\work\Example.fbprj --private | ConvertFrom-Json

# Update the PS project bound to a local file. An unbound file creates a new private project.
.\FlowBlox.CLI.exe project-space --upload-ps-project .\work\Example.fbprj | Out-String

# Create a separate private PS project from an existing project.
.\FlowBlox.CLI.exe project-space --upload-ps-project .\work\Example.fbprj --new | Out-String

# Explicitly choose visibility. An existing project's visibility is otherwise preserved.
.\FlowBlox.CLI.exe project-space --upload-ps-project .\work\Example.fbprj --visibility public | Out-String

# Classify a reusable function or a complete solution. Existing classification is otherwise preserved.
.\FlowBlox.CLI.exe project-space --upload-ps-project .\work\Example.fbprj --classification Function | Out-String
```

The CLI writes directly to standard output and standard error.
For scripts that must inspect the exit code, use `Start-Process -Wait -PassThru` with
`-RedirectStandardOutput` and `-RedirectStandardError`. No separate console window is allocated.

Successful commands write UTF-8 JSON to stdout. Listing returns `ProjectSpaceGuid`, `Name`,
`Description` and `Visibility`. Upload, download and reload additionally return `File`.
**Every successful upload returns the resulting Project Space GUID**, including newly created projects.
Errors go to stderr. Exit codes: `0` success/help, `1` operation failure, `2` invalid arguments,
`3` missing remembered authentication. No tokens or passwords are emitted in command output.

## Working revisions

Downloads persist the working revision returned with the content in `.fblocaldata`. Uploads send that remembered
revision as `ExpectedRevision`; they never adopt the latest metadata revision merely to authorize an upload.
A successful update returns and persists its exact committed `Revision` and `UpdatedAt`. List and transfer results
also expose revision metadata. A conflict returns a structured error containing `ErrorCode`, `Revision` and `UpdatedAt`,
with no unconditional retry. Unknown legacy baselines require an explicit reload or a new separate PS project.
Local saves retain unpublished changes and the PS baseline instead of making them appear published.

The status JSON uses `ProjectSpaceSaveState=LocalChanges` for unpublished content and
`RemoteComparisonState=RemoteChanges` for newer remote-only content. The local HDD destination retains
`LocalSaveState=Unsaved`; `Conflict` indicates edits on both sides. Field names remain unchanged.

## Read-only status

`--status-ps-project <file.fbprj>` returns `LocalSaveState`, `ProjectSpaceSaveState`, `RemoteComparisonState`,
`BaselineRevision`, `ObservedRevision`, timestamps, endpoint and stable-version binding as JSON.
It hashes saved local files, reads their checkpoint and makes at most one `project.php` metadata request.
It does not load extensions, materialize inputs, run project hooks, download remote content or modify files.

| RemoteComparisonState | Meaning and Assistant action |
| --- | --- |
| Current | The working revision matches. `ProjectSpaceSaveState=LocalChanges` can still mean unpublished local edits. |
| RemoteChanges | Server working is newer; saved local content matches its PS baseline. Reload explicitly before editing. |
| Conflict | Server working is newer and local content differs from its PS baseline. Preserve local edits and resolve the conflict before uploading. |
| Unknown | No trustworthy comparison: missing/legacy checkpoint, changed files, missing/lower server revision or metadata failure. Investigate; do not assume reload is safe. |
| NotApplicable | No PS binding, or a pinned immutable stable version; no working-revision request is made. |

This describes files on disk; unsaved edits in a running desktop session are outside the CLI's view.
Keep all three project files together and save edits through FlowBlox. External file edits invalidate the stored hashes
and produce Unknown until an application save records the changed content. Unknown never adopts the observed revision.
A successful metadata request sets `RemoteCheckSucceeded=true`; no request leaves it null. Failed requests return
Unknown with `RemoteCheckSucceeded=false`, `Error`/`ErrorCode` and exit code `1`. A missing checkpoint is an expected
Unknown result with exit code `0`. Stable bindings are identified by `ProjectSpaceVersion`.
A verified content checkpoint can still report `ProjectSpaceSaveState=Saved/LocalChanges` when its numeric baseline
revision is missing. In that case `RemoteComparisonState=Unknown` and conditional uploads remain blocked;
the metadata response is never adopted as the saved content revision.
Use `--private` for remembered authentication; the configured endpoint must match the saved binding.

Check status before modifying a downloaded working. Reload only an RemoteChanges working whose local edits can be discarded,
using the existing explicit `--overwrite` confirmation. The later upload still sends its original `ExpectedRevision`:
a status check is advisory and does not remove race protection against changes made after the check.

## Local subflow version overrides

`subflows get <project.fbprj>` returns the saved project's call tree as XML using the desktop graph resolver.
The output includes each call's key, caller and target GUIDs, configured source, local override and resolved source.
Shared subflows and cycles refer to the first occurrence by ID. Add `--private` to read with remembered credentials.
Overrides are applied before reading each called project's definition, so its dependencies reflect the chosen version.
Overrides outside the current tree are reported separately and retained for reuse when switching back.

```powershell
FlowBlox.CLI.exe subflows get .\Solution.fbprj
FlowBlox.CLI.exe subflows update .\Solution.fbprj --key '<call key from get>' --source remote-working
FlowBlox.CLI.exe subflows update .\Solution.fbprj --all --source prefer-local-working
FlowBlox.CLI.exe subflows update .\Solution.fbprj --all --source configured
```

| Source | Behavior |
|---|---|
| `prefer-local-working` | Use the selected matching local working copy when available, otherwise load the working version from Project Space. |
| `remote-working` | Load the working version from Project Space. |
| `latest-stable-or-working` | Use the latest downloadable stable version, with the Project Space working version as fallback. |
| `manual --version <number>` | Use the specified stable version. |
| `configured` | Remove the local override and follow the call's configured source. |

Updates require an explicit call key or `--all`. Setting a source is limited to owned Project Space targets.
Bulk updates report how many calls were updated or skipped. Use individual keys if the graph is incomplete.
The command changes only the root project's `.fblocaldata`, including when the override applies to a nested call.
Close the project in the desktop editor before updating it from the CLI, then reopen it to load the new settings.
Run it only at the developer's request. Saving, downloading or publishing a dependency does not change any override.

## Authentication

Public listing and downloads do not require an account. Add `--private` when listing or downloading
your private projects, or when reloading a private project. `--mine` lists all projects owned by your account, including public ones.
Uploads always require authentication.
Sign in through FlowBlox with **Remember credentials** enabled for the configured Project Space endpoint.
The command restores that session using the existing auto-login and account managers.
There is no interactive login prompt or password command-line option.

## Editing downloaded projects

Downloads create `.fbprj`, `.fbdeps` and `.fblocaldata` files together. Keep these files together:
the local sidecar holds the PS GUID and endpoint used for subsequent updates.
Existing files are protected unless `--overwrite` is passed. Downloads and uploads do not execute
the project, materialize its input files or run startup commands.
To inspect content, open the downloaded `.fbprj` as JSON or open it normally in FlowBlox.
`--query` searches project names; search downloaded content separately when looking for a block or API URL.

### Project notice maintenance

Process one project completely before starting the next:

1. Download the working Project Space project with the Avalonia CLI into the configured FlowBlox project directory.
   Use a separate working subdirectory when local files already contain edits; do not overwrite them implicitly.
2. Keep `.fbprj`, `.fbdeps` and `.fblocaldata` together. Edit only `Notice` for a documentation-only change.
   Use `##` section headings, descriptive `[link labels](https://example.com/)`, lists and inline code for input names,
   paths and literal values. Preserve setup instructions, defaults and legal notices; keep the original language.
3. Open and save the project in the active Avalonia application, then close that editing session.
   For notice-only changes, preserve the existing flow configuration and layout. The desktop integration runner's
   `--save-only` mode saves an application working copy and verifies its notice and graph. It retains the original source
   definition to avoid uploading unrelated defaults introduced when opening older projects.
   Use the normal `--layout-save` workflow when a task includes flow/layout changes.
4. Upload the saved local project with `--upload-ps-project <file>`. Its sidecar retains the existing Project Space identity;
   omit `--new` and visibility/classification overrides when updating documentation.
5. Exit code `0` and the successful upload JSON are sufficient confirmation. Record the returned Project Space GUID,
   then continue with the next project. Do not routinely download the uploaded project again.

If an upload fails, retain the saved working copy and record the update as pending. Retry transient server failures using
that same file; do not claim completion or replace it with another download.

Project Notice, Run Project and Quick Start use the existing Markdown renderer. Plain text remains readable without
Markdown syntax; headings and links require the corresponding Markdown markup.

## Reloading a hybrid project

`--reload-ps-project` requires an existing local `.fbprj` bound to the configured Project Space endpoint.
It fetches current online content, preserves the local filename and replaces the project and its sidecars.
Stable version selection is cleared. Local changes are discarded; `--overwrite` is required explicitly.
Reloading does not execute the project or its startup commands. A failed download leaves the local files intact.

The desktop **Project Space > Pull working version** command performs the same refresh, then closes
and reopens the project. It is enabled only for a saved hybrid project while execution is stopped.
A confirmation through the message-box service explains that local changes will be discarded.

## Required descriptions

Projects store `UseProjectDescriptionForProjectSpace`, which defaults to `true`, including when loading
older projects without this property. The PS upload dialog displays **Use the project description**;
when enabled, the description is read-only and reflects `ProjectDescription`.
An empty name or description prevents upload in both the dialog and command line.

Disable this setting to maintain a separate PS description. Existing projects retain their remote
description unless overridden with `--description`. A new project with automatic transfer disabled
requires `--description`. This option is rejected while automatic transfer is enabled.
New projects are private by default; `--new` on a bound project also assigns a new internal project identity.

When wiring shared PS flows, keep `AbortOnWarning=false` on Execute Project. Errors always abort execution.

## AI Assistant

`GetPSProjects` searches names and descriptions without downloading project content. It accepts
`searchForNames` (contains-OR terms) and `visibility` (`public`, `private`, `all`) and returns descriptions,
GUIDs, available `stableVersions` and the latest stable version number. Private access uses the current account or remembered credentials.
`GetSkillProjects` lists local Skills. `GetExternalProject` inspects the input/output contract of a local Skill or a
Project Space project. `GetExternalProjectJson` can read an example definition with a
`projectSpaceGuid`. For Project Space, both tools and `ExecuteExternalProject` default to `LatestStableOrWorking`.
Use `versionSource=Working` for working content,
or pass a positive `projectSpaceVersion` to select an immutable stable snapshot. Use `private=true` for private access.
The Assistant reads these references in memory and edits the active project. Local checkouts and publication use the
desktop or CLI.

For reusable dependencies, set Execute Project to `LatestStableOrWorking` unless a specific version is required.
When executing an inspected project, pass its returned `projectSpaceVersion` or select `Working` if that value was null.
The `ExecuteExternalProject` confirmation shows the resolved reference before execution.

For example, search for mail/IMAP settings, inspect the shared flow's email/protocol inputs and server outputs,
then offer the user a choice between a shared subflow and a local implementation. Details are loaded through
`explaining_project_space`; the session bootstrap contains only a short discovery hint.
