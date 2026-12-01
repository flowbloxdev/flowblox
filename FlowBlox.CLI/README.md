# FlowBlox CLI

CLI commands live in this project, each with a separate options class. Shared mechanisms belong to Core;
the desktop only launches commands and presents their results. Commands never initialize Avalonia.

```text
FlowBlox.CLI.exe run --project Example.fbprj --non-interactive
FlowBlox.CLI.exe project-space --list-ps-projects --query IMAP
FlowBlox.CLI.exe project-space --download-ps-project <guid> --directory <directory>
FlowBlox.CLI.exe download-update --installer-url <url> --target-version <version> --directory <cache>
FlowBlox.CLI.exe prepare-update --installation-directory <directory> --parent-process-id <pid>
```

Use `--help` to list command groups, or `<command> --help` for their individual options.
The previous execution syntax starting with `--project` or `-p` remains supported.

`download-update` is a detached background operation when launched by the desktop. It keeps running
after the desktop closes, uses Core cache locking and publishes metadata only for complete downloads.
Exit codes are `0` for success, `1` for failure, `2` for invalid arguments and `3` for an active download.
Neither Python nor PowerShell is required. Installer format and installation/shutdown integration
currently target Windows MSI; the download mechanism uses platform-neutral .NET APIs.

`prepare-update` requests cooperative shutdown of the selected installation's processes and services.
It leaves the calling desktop process running and never force-kills another process.
The desktop requests elevation when stopping Windows services requires it.

See [Project Space commands](../docs/project-space-cli.md) for authentication and project editing workflows.
