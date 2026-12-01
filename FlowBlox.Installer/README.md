# FlowBlox Windows installer

The WiX installer packages the main Avalonia desktop application together with
CLI, RunnerHost and WorkerService. It no longer builds the obsolete WinForms
application. The Start menu shortcut and `.fbprj` file association launch
`FlowBlox.exe`, built from `FlowBlox.Avalonia`; the product name and upgrade identity remain FlowBlox.

For automatic GitHub builds and publishing through version tags, see
[how to create a release](../docs/releases.md). The existing commands below remain
available for local packaging; CI reuses these scripts.

From the repository root:

```powershell
# Set release versions in the active application and library projects:
.\scripts\update-version.ps1 -Version 1.0.0

# Publish all four applications and build the Windows x64 MSI:
.\scripts\Build-FlowBloxMsi.ps1
```

Requires .NET 10 SDK and access to the configured NuGet feeds for WiX and application
packages. Prepare the ONNX runtimes with `FlowBloxResources/Sync-OnnxRuntimes.ps1`
before building. These packages are framework-dependent: the destination machine
needs the .NET 10 Desktop Runtime.

The MSI registers JetBrains Mono Regular system-wide in the Windows Fonts folder
through the native Windows Installer Font table. This font component is permanent:
uninstalling FlowBlox does not remove a font that other applications may use.
The copy under `data/fonts` remains available for builds distributed without MSI.
Application startup skips per-user installation if the font family is already
installed system-wide or for the current user. The Avalonia application does not
restart after its startup font check.

The build publishes each application into a separate staging directory, merges
identical shared files and rejects conflicting files. Data and ONNX runtime files
come from the shared `FlowBlox.Build` targets. Output locations:

- Combined payload: `artifacts/installer/publish/win-x64`
- MSI: `artifacts/installer/msi/FlowBlox_<version>_x64.msi`

`-NoRestore` uses already restored packages. `-NoPublish` reuses the combined payload
and verifies that all four application executables exist. An old WinForms payload
must be republished before packaging.

`Publish-FlowBloxMsiRelease.ps1` is a separate release step that copies the MSI into
the configured web directory and writes the update manifest. Building an MSI does
not publish a release or install the application.

The desktop application checks the configured update manifest at startup.
`Updates.AutoDownload` defaults to `true`: new updates are downloaded in the background,
with a localized notification showing the target version. Disabling this option offers
a download button instead; manual downloads show the same background notification.
Failed downloads can be retried from the notification. A completed MSI is cached under
`%LocalAppData%\FlowBlox\updates\<version>`. If it still matches the latest manifest
version on the next launch, the application offers installation directly. A newer
manifest version requires a fresh download. After a successful replacement download,
older cached version directories and legacy MSI downloads are removed.

The download runs in a separate, non-elevated `FlowBlox.CLI.exe download-update` process.
It uses shared Core download/cache logic and requires neither PowerShell nor Python. It continues after the desktop app closes
or crashes. A cache lock prevents concurrent transfers; a reopened desktop session
observes the active download. The downloader publishes metadata only after completing the
package, then the desktop offers installation. Download diagnostics are recorded in
`%LocalAppData%\FlowBlox\updates\download.log`.

`Updates.InstallOnExit` defaults to `true`. A downloaded update can be installed
immediately or automatically on exit. When FlowBlox processes or services are still
running, a confirmation lists each process or service separately. Accepting stops
services through Windows Service Control and requests cooperative shutdown from the
Web App, CLI, RunnerHost and other desktop instances. The application waits for their
exit and checks again before installing. It never force-kills a process to install an
update. A failed shutdown keeps FlowBlox open and prevents installation; declining
exits without installing and keeps the package. Without a pending installation, the
normal web-server exit dialog is unchanged.

When stopping Windows services needs administrator rights, FlowBlox elevates the CLI
`prepare-update` command before closing the desktop UI. Once preparation succeeds,
an information dialog identifies the target version and explains possible Windows
security prompts. After the desktop lifetime and WPF shutdown complete, FlowBlox starts
`msiexec.exe` directly with `/quiet /norestart`; no installation PowerShell script is
used. Windows may request administrator permission. MSI diagnostics are recorded
beside the package as `<installer-name>.install.log`.
