# FlowBlox Portable for Windows x64

Extract the ZIP into a writable folder and start `FlowBlox.exe`. No installation,
administrator rights or separately installed .NET runtime are required. Extract
the complete archive before starting the application.

The package includes the desktop editor, `FlowBlox.CLI.exe`, `FlowBlox.RunnerHost.exe`,
their dependencies, the .NET Desktop Runtime, examples and distributed application data.
It excludes native ONNX runtimes and models, WorkerService and WebServer (including
the speech assistant). It does not install fonts, services or file associations.
Small managed ONNX binding assemblies remain dependencies of the shared Core library;
they do not provide ONNX execution. ONNX blocks and local ONNX embeddings report that
ONNX functionality is unavailable in the portable edition. Remote AI providers remain usable.
The AI Assistant's stable system context includes a compact portable capability hint,
so it can choose remote providers or explain when the installed edition is required.

## Quick execution

```powershell
.\FlowBlox.CLI.exe run --project "C:\Flows\example.fbprj" --non-interactive
```

The examples under `data/example_project` can also be opened in the desktop editor.
Individual flows may require external tools or services that are not bundled.

## Data and manual updates

Preferences, recent projects, workspace layout, logs and default project/input/output
directories live under `userdata` next to the executable. Default paths are stored
relative to the package and resolve independently of the shell working directory.
Explicitly configured external paths and project references remain as configured.
The installed edition's preferences are not imported.

The application checks the latest stable GitHub release for a Windows x64 portable ZIP.
When a newer package exists, a notification links to that release and disappears after
15 seconds. Help's update check can show it again. No installer is downloaded or run.
Background check failures are logged silently; a manual check reports failure.

To update, close the desktop, CLI and runner processes, extract the new ZIP into a
fresh folder and copy `userdata` from the old folder. Keep any projects stored elsewhere.
Windows-protected credentials remain bound to the Windows user/machine; sign in again
after moving to another computer. The portable folder can contain sensitive user data.

## Build locally or for a GitHub release

```powershell
./scripts/Build-FlowBloxPortable.ps1
# Use a validated release version without editing project files or creating a tag:
./scripts/Build-FlowBloxPortable.ps1 -Tag v1.2.3
```

The script publishes all three hosts as self-contained `win-x64` applications, merges
identical dependencies and rejects conflicts or unwanted hosts/native ONNX payloads.
It produces `artifacts/portable/FlowBlox_<version>_win-x64_portable.zip` and a SHA-256
checksum. A fresh staging folder is retained for local checks. Nothing is published.

`FlowBloxPortable=true` is the single build switch. It stamps Core assembly metadata
read by `ApplicationStateService`, disables ONNX postbuild/publish copying and disables
implicit WebServer/CLI publishing. The packaging script publishes CLI and RunnerHost
explicitly. Neither local portable packaging nor the portable CI job runs
`Sync-OnnxRuntimes.ps1`. Normal builds default to `FlowBloxPortable=false`.

Pushing a release tag runs the portable and MSI jobs independently. Publication waits
for both packages and attaches both ZIP/MSI files and their checksums to one release.
