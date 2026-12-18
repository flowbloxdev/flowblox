# Concepts

Proposals, architecture designs and implementation plans live here. Each document states its implementation status;
being listed here does not establish that the feature exists. Keep current behavior, reference documentation and
operational guides in the parent `docs` directory. When a concept is implemented, update its status and publish the
resulting behavior in the appropriate reference document. Keep stable filenames; maintain status here and at each document's start.

| Concept | Status | Scope |
| --- | --- | --- |
| [Project changes and conflict protection](project-change-tracking.md) | Open; API foundation implemented locally | Local changes, PS status, baselines and conditional publication. |
| [FieldElement subtypes](field-element-subtypes.md) | Open | Runtime, memory and input field separation with compatible migration. |
| [Knowledge sources: shared subflows, Teams and Git](knowledge-sources-teams-git-concept.md) | Open | Shared discovery/conversion/indexing contracts and additional sources. |
| [ONNX Runtime and GenAI update](onnx-runtime-update.md) | Open | Shared native runtime for CPU, CUDA and OpenVINO, with DirectML migration as a follow-up. |
| [Platform-neutral Avalonia migration](platform-neutral-avalonia-migration.md) | Open | Incremental native UI and cross-platform migration. |
| [WhatsApp as a knowledge source](providing-whatsapp-as-knowledge-source.md) | Paused, open | Automated backup retrieval, conversion and incremental indexing. |
