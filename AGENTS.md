# Repository instructions

Read and follow [AGENT_CONVENTIONS.md](AGENT_CONVENTIONS.md) before changing this repository.

When building or modifying flows at a developer's request, also follow
[Building FlowBlox flows](docs/building-flows.md).

## FlowBlox project changes

- Save flow changes to the local working copy by default. Check in to Project Space only on explicit request.
  Tell the developer when the changed flow is available locally and has not been checked in.
- Keep the saved `Execute Project` references and version settings intact during local testing, including
  `ProjectSpaceGuid`, `ProjectFile` and `VersionSource`.
- To test an edited Project Space subflow through its solution flow, ask the developer first. After confirmation,
  use `subflows update <solution.fbprj> --key <call-key> --source prefer-local-working` to apply
  **Prefer local working copy** to that call in the solution flow's local metadata.

For any release/tag request, first read [docs/releases.md](docs/releases.md).
Default to a **minor** increment and create **only a local annotated tag** with
`scripts/New-FlowBloxReleaseTag.ps1`. Increase major or patch/hotfix only when
explicitly requested. Never push a tag or publish a release unless the user
explicitly requests that separate action.
