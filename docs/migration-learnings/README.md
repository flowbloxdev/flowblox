# Avalonia migration learnings

Read this index, relevant entries and the
[migration concept](../concepts/platform-neutral-avalonia-migration.md) before each migration run.
Follow repository conventions. These files are persistent implementation knowledge for
subsequent Codex/developer iterations; do not rely on conversation memory.

## Workflow

1. Select the smallest remaining view by behavior and dependency closure. Keep property
   rendering, PropertyWindow and AvalonEdit integration in the final UI group.
2. Define baseline behavior and UI acceptance before editing. Port one bounded view/group.
3. Run meaningful UI tests and real desktop checks where required. Correct differences
   until behavior and appearance meet the defined parity criteria.
4. Create an entry using [the template](_template.md), then add its link to this index.
   Record failures and their confirmed fixes, not speculative framework advice.
5. Mark acceptance complete only when the required tests and parity checks pass. An
   incomplete attempt remains explicitly open and records the next action.

Use filenames such as `001-view-name.md`. Keep an entry concise, specific and useful to
the next implementation. Prefer a failing scenario and its solution over a work diary.
Separate confirmed repository behavior from hypotheses requiring verification. Do not
include private projects, credentials or user-specific project-space identifiers.

## Implementation entries

No implementation iteration has been completed yet. The initial concept does not constitute
a tested migration learning. Add entries here as views are actually migrated and verified.

## Agreed guardrails

- New native UI lives in `FlowBlox.UICore.Avalonia`, without referencing WPF UICore.
- The Windows host owns temporary WPF/native switching and interop.
- Reuse domain and AI services; keep shared UI logic single-sourced where practical.
- Follow the small-to-large view order and the UI-test/parity completion gate.
- Preserve FlowBlox look and feel, localization, shortcuts and model-change behavior.
- Select only reviewed dependency versions/licenses; package names do not prove compatibility.
- Keep Windows working at every accepted step; Linux support requires real Linux validation.
