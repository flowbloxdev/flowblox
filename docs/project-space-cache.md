# Project Space content cache

For project states and the complete opening/saving matrix, see [FlowBlox projects](flowblox-projects.md#saving-and-opening).

`FlowBloxProject.FromProjectSpaceGuidAsync` shares downloaded definitions between desktop, CLI and runner processes.
The default `cacheOnly=false` checks project metadata and downloads content only when its timestamp fingerprint changes
or no valid cache exists. Missing timestamps trigger a download rather than silently trusting stale content.

Entries live under `Paths.LocalAppDataDir/project-space-cache/<endpoint hash>/<Project Space GUID>/<version or working>/project.json`.
An omitted version selects working content, not the newest stable version. Legacy `latest` entries remain readable,
including cache-only loads, and are copied into `working` after successful metadata validation without downloading again.

Desktop PS opening, GUID-only Execute Project references, runner requests, scheduled tasks and subflow references all use
working when their version is omitted. A supplied positive version number selects that fixed stable snapshot.
Assistant inspection and execution follow the same rule through optional `projectSpaceVersion`.
Discovery returns available `stableVersions` and the newest stable number as `projectSpaceVersion`; callers must pass
a number explicitly to select stable content. Execution approval retains that number or the working selection.
Saved Execute Project dependencies can pin the chosen stable number; a GUID-only dependency continues to mean working.
The GUID is the Project Space GUID, not the internal `FlowBloxProject.ProjectGuid`. Stable versions have separate entries;
editing a version comment does not invalidate immutable content. Each load creates a fresh project instance.
Writes are atomic, downloads are locked across processes and cached payloads are verified using SHA-256.

Desktop confirmation for a PS dashboard shortcut lists only local working copies, with paths relative to the project
directory. Local stable files do not trigger this confirmation. Local **Save as** creates a new internal project GUID
and clears the PS GUID, version and endpoint in memory and in the copy's `.fblocaldata`; the original files remain unchanged.
Regular **Save** preserves the binding. Creating a new project in the PS save window creates a new internal GUID for
an existing project and binds it to the new PS GUID as working content, without retaining the source's stable version.
PS **Save as** clears the active local file path and leaves the original local files unchanged; it creates no local copy.
The next local **Save** opens the file picker because the new project exists only in PS.
Failed local saves or content uploads preserve the previous internal identity and source version.

Execute Project preloads its referenced project in `RuntimeStarted`, reports success or failure in the runtime log and
aborts startup if loading fails. Its metadata cache is cleared at runtime start and finish. Runner requests from this block
set `ProjectSpaceCacheOnly=true`: the runner reads existing cached content without API calls or automatic login.
A missing or corrupt cache causes an error; cache-only execution never falls back to downloading.
Local child projects are also preloaded, but runners continue opening their local project file.

Normal loads still check server access, including authentication for private projects. Cache-only loading is intended for
the local runner after successful preload. Cached definitions reside in the current operating-system user's AppData directory;
credentials and live runtime state are not part of the cache entry.
