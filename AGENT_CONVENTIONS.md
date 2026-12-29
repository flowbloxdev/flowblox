# FlowBlox Agent Conventions

## Purpose
This file summarizes core project conventions for AI/coding agents working in the FlowBlox repository.

## High-Level Architecture
- `FlowBlox.Avalonia` is the active UI host and the main desktop application. Implement and verify host UI changes here, including the real desktop checks in `FlowBlox.Avalonia.IntegrationTests`.
- `FlowBlox` is the retired WinForms host. It is retained only as a knowledge base/reference; it is no longer used. Do not implement UI fixes there unless explicitly requested.
- `FlowBlox.UICore` contains WPF-based UI infrastructure (property rendering, editors, factories, resolvers).
- `FlowBlox.Core` contains execution/runtime logic and the core domain model.
- FlowBlock execution logic belongs to `FlowBlox.Core` (runtime, testing, generation, execution pipeline).
- Before changing UI styling, read [FlowBlox UI Style Manifest](docs/ui-style-manifest.md): DarkStyle covers the outer workspace; LightBlue Style covers content/configuration views. Preserve their use-case boundaries across Avalonia, WPF and native hosts.

## Documentation language

- Write all Markdown documentation in English.
- Store proposals, architecture concepts and unimplemented plans under `docs/concepts`; keep current behavior, reference documentation and operational guides under `docs`. Mark concept implementation status explicitly.

## Code Formatting
- Declare each class in its own file, especially models and DTOs. Use explicit classes rather than records for models and DTOs.
- Avoid local functions (functions declared inside methods). Use separate methods unless a local function provides a substantial, concrete benefit that outweighs the readability and maintenance cost.
- Always put XML documentation `<summary>` and `</summary>` on separate lines, with the summary content on one or more lines between them; never use inline summary tags.
- Prefer open, readable formatting over compressed code: one statement or initializer entry per line.
- Put conditional bodies on separate lines; use braces for multi-line bodies and object assignments.
- Wrap longer signatures and calls with one parameter or argument per line; put LINQ steps on separate lines.
- Use blank lines to group related statements and separate logical steps.
- When a condition spans multiple lines, place logical operators such as `&&`, `||`, `and` and `or` at the end of the line.
- Use descriptive local variables for intermediate results or parts of conditions when they clarify chained expressions or complex checks.
- Add a short comment when the reasoning behind complex logic needs explanation. Let readable code explain routine steps.
- Do not combine type checks and multiple property checks in compound property-pattern guard clauses. Assign the typed value to a descriptive local first, then express the guard with explicit boolean conditions.

See [ProjectSpaceToolClient](FlowBlox.AIAssistant/Tools/Util/ProjectSpaceToolClient.cs) for a compact example of grouping steps and naming intermediate checks.

## AI Assistant Explanation Formatting

- Keep explanation/prompt source text readable in the editor, aiming for roughly 120–160 characters per line as a soft guideline.
- Present separate rules as bullet points. Wrap longer bullets at sentence or clause boundaries and indent continuation lines under the text.
  Keep related statements in the same bullet; avoid long prose blocks and unnecessarily short, fragmented lines.
- Preserve inline code, property paths and JSON examples when wrapping; do not split them just to meet the line-length guideline.

## Tool API Metadata and Token Budget

- Tool descriptions and responses, especially type descriptions repeated per type/property, are token-critical.
  Extend their output only for a concrete consumer need; do not add general explanations, syntax examples or tool/resolver hints.

## AI Provider Prompt Caching

- Use the maximum supported prompt-prefix caching by default, without provider or per-message opt-in flags.
- Keep provider-specific cache activation and breakpoint placement inside the provider implementation.
  Automatic caching needs no additional request setting; Anthropic manages its explicit ephemeral breakpoints.
- Preserve stable prompt prefixes and bootstrap boundaries while respecting the provider's breakpoint limits.
- Cache-critical: ordinary tool/type requests must never insert or promote system messages into the prefix of an active conversation.
  Record pending content and reuse references in history. Publish new retained system content only at the existing atomic
  summary/context transition, where the following history necessarily changes already. Keep the protected latest messages,
  append order and provider cache boundaries intact; never rewrite previous tool replies or regroup the system prefix.
- See [AI provider prompt caching](FlowBlox.Core/Models/FlowBlocks/AIRemote/Providers/README.md)
  for the current implementation, Assistant history retention, and requirements for new providers.
- See [AI Assistant processing and context lifecycle](FlowBlox.AIAssistant/Services/README.md)
  for tool rounds, message construction, explanations, history selection, summarization, and compaction.

## FlowBlock UI Generation Model
- FlowBlock property UIs are generated via attributes (annotation-driven UI).
- Main pipeline:
  - Schema/property resolution in PropertyView
  - Control resolution via resolver classes
  - Concrete controls built via factories
- Key classes in `FlowBlox.UICore`:
  - `Resolver/PropertyControlResolver`
  - `Resolver/TextBoxWithOptionalButtonsCreator`
  - `Factory/PropertyView/DataGridFactory`
  - `Factory/Base/PropertyFactoryBase` (`PropertyViewControlFactoryBase`)

### Enabling field references

- Field selection defaults to `UISelectionButtons.FLD` for supported scalar properties, including properties without `FlowBloxUI`.
  Omit redundant field-only annotations. Disable it explicitly with `[FlowBloxUI(UISelectionButtons.None)]`
  for identifiers, declarations, flow-logic, metadata and UI-control properties. Explicit button flags replace the default.
- Supported types are `string`, `bool`, `int`, `long`, `float`, `double`, `DateTime`, enums and nullable scalar forms.
  Use `FlowBloxFieldSelection.Supports(PropertyInfo)` as the shared eligibility check; do not duplicate type/flag checks.
- Read enabled configuration with `this.Resolve(x => x.Property)` before use, including validation, modifiers,
  lifecycle callbacks and standalone providers. Strings resolve inline placeholders and return `string.Empty` for null;
  scalars resolve their selected field. Keep configured literals unchanged and name locals after the property in camelCase.
- Use `Resolve(..., required: true)` for required values (`ValidationException` on null/blank), or `TryResolve(..., out var value)`
  when the caller decides what to do with an empty value. Zero and false are valid values.
- FlowBlocks can use `if (!this.ResolveOrCreateNotification(x => x.Property, out var value, runtime, notification)) return;`.
  Failure creates the notification and completes the block: result blocks generate an empty result; other blocks execute
  their next blocks. The caller must still return. Preserve intentional optional-value/fallback behavior.
- Use low-level `FlowBloxFieldHelper` methods for arbitrary text rather than property access; preserve existing specialized
  SQL/math resolution. Resolve scalars at consumption time; runtime execution never temporarily overwrites configured properties.
- Scalar assignments use `PropertySelectedFieldMap`; strings keep inline placeholders. No companion properties or
  per-property conversion logic. Preserve selection attributes and flexible runtime conversions.
  Legacy import and AI updates use the central implementation; see `docs/field-references.md`.

## Required Annotation Namespaces
- FlowBlox UI annotations:
  - `FlowBlox.Core.Attributes`
  - Commonly used:
    - `FlowBloxUIAttribute`
    - `FlowBloxTextBoxAttribute`
    - `FlowBloxDataGridAttribute`
    - `FlowBloxListViewAttribute`
    - `FlowBloxUIGroupAttribute`
    - `FlowBloxSupportedTypesAttribute`
    - `FlowBloxUIFileSelectionAttribute`
- Display/localization annotation:
  - `System.ComponentModel.DataAnnotations`
  - Use `DisplayAttribute` with `ResourceType = typeof(FlowBloxTexts)`

## Localization and Logging Conventions (Mandatory)
- Always create localization keys for new user-visible types/properties/tooltips.
- Use plain ASCII hyphens (`-`) for bullets, separators and ranges in UI/resource text; avoid Unicode bullets, middle dots and typographic dashes. Preserve normal localized letters such as German umlauts.
- Preserve Markdown formatting in project notices and popup/Quick Start content, including headings, emphasis, links, code, lists and paragraph breaks. Use Markdown list syntax (`- `); do not flatten Markdown into plain text when normalizing punctuation.
- German localization files must contain real German umlauts (`ä`, `ö`, `ü`, `Ä`, `Ö`, `Ü`, `ß`). Do not use XML character codes for normal text and avoid mojibake such as `Ã¤`.
- Key naming format:
  - Type display name: `ClassName_DisplayName`
  - Property label: `ClassName_PropertyName`
  - Property tooltip: `ClassName_PropertyName_Tooltip`
- Add keys in both:
  - `FlowBlox.Core/FlowBloxTexts.resx`
  - `FlowBlox.Core/FlowBloxTexts.de.resx`
- After changing `.resx` keys, regenerate the strongly typed designer for the neutral/main `.resx` file so `DisplayAttribute(ResourceType = ...)` can find the generated static string properties. Passing a localized file is okay; the script maps it to the neutral file:
  - `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Update-StronglyTypedResourceDesigner.ps1 -ResxPath FlowBlox.Core/FlowBloxTexts.resx`
  - `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Update-StronglyTypedResourceDesigner.ps1 -ResxPath FlowBlox.Core/FlowBloxTexts.de.resx`
- The designer regeneration script uses `StronglyTypedResourceBuilder` with an explicit `.resx` base path so image/SVG `ResXFileRef` entries resolve correctly. It processes only existing strongly typed resource designers and skips WinForms/WPF control designers.
- Encoding requirement:
  - `FlowBlox.Core/FlowBloxTexts.de.resx` must be saved as `UTF-8` **without BOM**.
- Rule: provide tooltip text for explanatory/complex properties (recommended), especially for selectors/patterns (e.g., XPath, CSS selector, regex). Include short examples to improve UX where helpful.

### Application option definitions
- Keep each option definition in `FlowBloxOptions` on one line, including constructor arguments and any object initializer, matching the existing option list.
- English descriptions and display names are sufficient for option metadata; localization keys are not required for these strings.
- This exception applies only to application option metadata. Other user-visible UI labels and tooltips follow the localization rules above.

### WPF/UICore localization
- Localize both the title and message of every message box. Never place user-visible fallback text directly in the call.
- Provide a neutral English `.resx` and a `.de.resx`. In `FlowBlox.UICore`, keep resources scoped to their owner:
  - A view and its ViewModel share the view resource, for example `Resources/PropertyWindow.resx` and `Resources/PropertyWindow.de.resx`.
  - Non-view classes use individual resources in the central `Resources/ClassResources` directory, for example `Resources/ClassResources/UIActionsProviderBase.resx` or `Resources/ClassResources/TestDefinitionViewFactory.resx`.
- Always resolve strings through `FlowBloxResourceUtil.GetLocalizedString(key, typeof(ResourceClass))`. Do not read generated resource properties directly, including for message-box titles and messages.

### Logging
- Log a concise technical English message that identifies the operation and failure location; do not reuse the localized UI text as the log message.
- In `FlowBlox.UICore` and other view/UI code, write to the application logs through `FlowBloxLogManager.Instance.GetLogger()`.
- Select `Info`, `Warning`, or `Error` according to severity. In a `catch` block, pass both the technical message and the caught exception to `Warning(message, exception)` or `Error(message, exception)` as appropriate.
- Inside FlowBlock execution/runtime code, report through the active runtime (`runtime.Report(...)`) so the problem remains associated with that execution. Do not substitute the UICore application logger for runtime reporting.

## Property Declaration Conventions for FlowBlocks/Strategies
- Use `[Display(...)]` on user-facing properties.
- For editable string content with optional code editor/suggestions use:
  - `[FlowBlockTextBox(...)]`
- For association/linkable objects use:
  - `[FlowBloxAssociation(...)]` and `[FlowBloxItemsSource(...)]` where choices are supplied.
- For list/grid rendering use `[FlowBloxDataGrid(...)]` or `[FlowBloxListView(...)]`; both share `ColumnMemberNames` and `IsMovable`.
- Object operations, creatable types and item factories belong to `[FlowBloxAssociation(...)]`, including collection items.
- Resolve general UI defaults through `property.GetFlowBloxUIAttribute()` and editor kinds through `property.GetFlowBloxUIFactory()`
  in `FlowBlox.Core.Extensions`. Attribute initializers are the single source of truth. See `docs/ui-annotations.md`.

## FlowBlock Card Summaries (`GetDisplayableProperties`)
- Every concrete FlowBlock with meaningful user configuration should override `GetDisplayableProperties()`.
- Start with `base.GetDisplayableProperties()` and append only the properties that best identify the configured operation at a glance.
- Prefer primary configuration such as service URLs and paths, source/target providers, associated managed-state FlowBlocks, selectors, patterns, and expressions.
- Omit secondary formatting and tuning details such as separators, indentation, retry values, and similar switches. Also omit credentials, secrets, large payload/content properties, and verbose mapping/result collections unless they are the defining configuration of the FlowBlock.
- Keep the properties in the same logical order in which the user configures the FlowBlock.
- FlowBlocks without meaningful user-facing configuration may rely on the base implementation.

## Unit-Test Scope

- During feature development, use focused tests to pin down new behavior. At feature completion and before
  preparing a commit or a requested Git diff comment, review the affected tests as a suite.
- Consolidate repeated setup and cases that exercise the same behavior. Use a short data table for distinct
  equivalence classes or a readable scenario for closely related steps in one workflow. Keep separate cases for
  materially different failure, compatibility and boundary behavior. Avoid a test-count target.
- Prefer descriptive names, explicit setup and readable assertions. Add a short comment when the reason for
  a fixture or a representative case is easy to miss. Keep complex suites intact when consolidation would
  obscure their guarantees. Run the affected tests and compare coverage when practical.
- Keep tests and developer documentation independent of specific external or Project Space flows.
  Use synthetic projects, identifiers and local fixtures/mock servers. Do not add flow-completion reports,
  deployment inventories, real PS GUIDs, user-specific live-run details or dependencies on published flow contents.
- Apply the same privacy rules to integration-test code and reusable fixtures. Generic questions may mention
  public brands and dates, but never embed credentials, real accounts, mailbox contents or message identifiers.
  Authorized live checks must use ignored private artifacts; remove captured mailbox data after verification.
- Give each test one clear behavioral outcome. Split independent scenarios; do not lock prompt wording or metadata cleanup
  through keyword presence/absence checks. Keep text assertions when the text itself is functional output or protects sensitive data.
- Keep tests for meaningful behavior with at least 3/10 complexity. Do not add trivial baseline, configuration-only,
  localization or display-text checks merely to demonstrate completion of a task.
- A test must protect meaningful FlowBlox-owned behavior such as branching, validation and error handling, state transitions, migrations, serialization compatibility, runtime interaction, or non-trivial orchestration.
- Do not create tests that merely prove framework/BCL or third-party behavior, straightforward property-to-option mapping, or known cryptographic library output. For example, hashing `"abc"` and comparing it with the standard SHA-256 digest does not meaningfully test FlowBlox.
- Do not add tests that only mirror declarations or configuration, such as checking that a constructor assigns a default, an `OptionsInit` method adds an option, or an annotation/resource key exists. These tests add refactoring cost without protecting runtime behavior.
- Do not add unit tests for display names, descriptions, tooltips, or other display-only metadata, including tests that only verify their presence or localization. Verify these changes through resource generation and a successful build instead. Exact text assertions remain appropriate for functional outputs, validation errors, protocols, or other text whose content is the behavior under test.
- Thin wrappers and direct mappings normally require a successful build, not a dedicated unit test.
- Add tests when project-specific logic or a concrete regression risk makes them valuable, even if the implementation itself is small.

## Configuration Validation

- Express business rules and property-value consistency through the standard DataAnnotations validation pipeline.
  Use annotations such as `Required`, `Range`, and `CustomValidation`; use `IValidatableObject` for object-level rules.
- These validators run through the normal component validation before runtime startup. Keep configuration validation
  declarative so the UI and runtime startup use the same rules.
- Do not manually invoke validators from execution code. Calls such as `Validator.ValidateProperty`,
  `Validator.ValidateObject`, `Validator.TryValidateObject`, or direct calls to annotation validators in `Execute`,
  request invocation, or other execution paths are a don't. Do not duplicate a rule already covered by an annotation.
- Validate the configured relationship, not the availability of a runtime resource. For example, an optional OAuth
  connection may be unassigned; when assigned, its annotation can reject conflicting Bearer, Authorization-header,
  or Basic-authentication configuration. Browser sign-in and token acquisition belong to the execution operation.

## Runtime/Execution Conventions
- Runner abort diagnostics use the first abort-triggering report's message and exception as one pair. A null first
  `AbortException` remains null; later reports or notifications never fill or replace it. Pass an available exception
  with the initial detail report. Subsequent diagnostics remain available in the runtime log.
- Possible unresolved field references are diagnostic hints only: report them as warnings, never use their presence to block validation, runtime startup, or FlowBlock execution. Text such as `$ABC::53` may be an intentional literal value. Required fields are missing only when their resolved value is null, empty, or whitespace.
- Keep execution concerns in `FlowBlox.Core`.
- Generation strategies and FlowBlock test/runtime integration must use existing runtime pipeline, not parallel ad-hoc execution paths.
- Prefer passing/using existing runtime context from executors instead of creating duplicate runtime instances.

## FlowBlock Notifications
- For concise, flow-block-local error/warning messages shown directly in the FlowBlock UI, use the Notifications model.
- Define a block-specific enum with `FlowBloxNotificationAttribute` on each entry.
- Register it via `NotificationTypes` override in the FlowBlock.
- Trigger it with `CreateNotification(runtime, ...)`.
- Use `ReportNotificationDetails(runtime, notificationEnumValue, message, exception)` for additional runtime logs tied to a notification.
  It applies the notification's effective level, including `None`, without creating another notification.
- When a path reports its own notification details, pass `report: false` to `CreateNotification` to avoid a second compact log.
  The flag defaults to `true` and affects logging only; notification events and runtime cancellation behavior remain unchanged.
- `CreateNotification` always derives the compact message from `notificationEnumValue.GetDisplayName()` and passes that
  message to `NotifyWarning`/`NotifyError` and the corresponding events. Do not add a message-override overload or substitute
  an exception's message. Pass the exception separately for detailed diagnostics.
- Keep notification enum identifiers and display names in compact English, directly in `Display(Name = "...")`; do not localize them.
- Keep notification display texts short and action-oriented. Put installation instructions and technical details in the exception, not the node summary.
- Extensions can use `ExecutionEnvironmentPrerequisites.RequireExecutable<TQuickStartTarget>` and `ExecutionEnvironmentPrerequisiteException`; see `docs/execution-environment-prerequisites.md`.
- Environment prerequisites cover installed tools, drivers, native runtimes and model files. Missing properties, API keys or associations use standard annotation validation and ordinary exceptions/notifications, never environment-setup exceptions.

## Practical Agent Rules

### Requested diff and commit comments
- When a developer asks for a comment summarizing the current diff or changes, write it in English and separate the individual points with semicolons (`;`).
- Follow the requested length and provide the comment as one copyable line without line breaks.
- Summarize repository code changes only. Omit specific flows, project names and demo configuration.

### Releases and version tags
- Before handling a release or version-tag request, read `docs/releases.md`.
- Use `scripts/New-FlowBloxReleaseTag.ps1` to prepare a local annotated release tag from a clean `main` checkout. It uses existing local version tags, or the active application's version when no version tag exists.
- Default to increasing **minor by one** and resetting patch to zero (`1.2.3` -> `1.3.0`). Increase major (`-Major`) or patch/hotfix (`-Patch`) only on explicit user request; never roll over to a new major automatically.
- Creating a tag does **not** authorize pushing it, creating a GitHub Release, or publishing artifacts. Do not push without an explicit user instruction. The user can push the exact tag later, which triggers `release-windows.yml`.
- Do not change project versions or create a version-update commit just to prepare a release tag. The release build derives its version from the tag through the existing version-update script.

### Legacy migration versions

- When adding a versioned legacy migration, read the highest local stable Git tag and raise an **Important** decision before selecting the migration target. Ask the developer to choose Patch (recommended for a migration-only fix), Minor, or Major. Use an increment already authorized for that migration.
- Use the chosen target for the migration and for `--app-version MAJOR.MINOR.PATCH` in the Avalonia Visual Studio launch profile. Keep the assembly versions at their development defaults. This rule applies when adding a versioned legacy migration.
- Test that older input migrates at the target, an earlier application version skips it, and reopening migrated data does not run it again. The debug override is independent of release tagging and publication.

### General implementation
- Do not automatically migrate existing projects from one FlowBlock type to another when introducing a new block or execution model. Keep existing types and serialized identities separate. Replace project nodes only when explicitly requested; do not add type aliases or import-time replacements for that purpose.
- After manually editing a `.fbprj`, open it successfully in the active Avalonia host, run the Project Panel toolbar's
  automatic layout command, save through the application and close that session before finalizing or uploading.
  The desktop integration runner supports `--layout-save` for this workflow. Do not spend time hand-positioning generated nodes.
- For changes limited to project `Notice`, preserve the original flow configuration and layout. Use the integration runner's
  `--save-only` mode to verify the application save without carrying unrelated normalization changes into the source definition.
  Follow the sequential download/edit/save/upload workflow in `docs/project-space-cli.md`.
- Treat a successful Project Space CLI upload as confirmation. Do not routinely download the project again;
  download only when investigating a concrete synchronization issue or when explicitly requested.
- Reuse existing infrastructure before introducing new patterns.
- Prefer named classes over tuples for related values, especially for method return types. Reuse an existing class when it fits.
- Keep changes consistent with annotation-driven UI architecture.
- Do not introduce user-visible strings without localization keys.
- For new UI-facing properties: label keys are required. Tooltip keys are strongly recommended for explanatory/complex properties (e.g., XPath/CSS selectors) and should include concise examples when useful.
- For changes limited to labels, colors, icons or similar UI presentation adjustments, do not run a build or UI tests
  unless explicitly requested. Do not ask the developer to close the application solely to verify these changes.
  Required resource-designer regeneration still applies when resource keys change. Use normal validation when the
  task also changes application behavior.
- Build and test with `--no-restore` by default, especially after NuGet restore hangs or fails because NuGet cannot be reached.
- If a local build fails because build outputs are locked, the application is already running, or a similar local environment issue is present, do not work around it with temporary output directories. Report the situation to the developer and let them close the app or run the verification locally.
- Run restore only when NuGet package references were newly added or changed. If restore is required and cannot reach NuGet, do not keep retrying; report the restore problem and let the developer handle that verification step.
- Do not use ad-hoc reflection/introspection projects to discover NuGet API shapes; this has proven unreliable in this repository. Prefer the local package XML documentation, installed package docs, existing code usage, and compiler feedback.

## Protecting concurrent developer changes

- Existing developer changes take precedence and must not be overwritten with an earlier state previously read or generated by Codex.
- When editing a file for the first time, record the current file hash in the working context and read the required target section.
- After making a file change, update the stored hash. Before a later edit to the same file, especially after a new user message or a longer work step, compute the hash again.
- If the hash has changed since the last Codex edit, assume an interim developer change, reread the current target section, and treat that state as authoritative. Do not write back an older state previously produced by Codex.
- Preserve interim developer changes. Modify them only when required for the current task or when there is an obvious error; explicitly mention such corrections in the result.
- Full files usually do not need to be reread; a fingerprint and a small context section are normally enough.

## Icon Workflow
- For every new FlowBlock or other component that needs a specific icon, first decide which Pictogrammers Material Design Icons (MDI) symbol best communicates its purpose. Do not browse or reuse `FlowBloxIcons.resx` as the initial source of ideas.
- After selecting the semantic match in the Pictogrammers MDI library, check whether that exact icon is already imported. If so, reuse it.
- Otherwise download the original MDI SVG to `FlowBloxResources/temp`, copy the required SVG to `FlowBlox.Core/Resources`, and import it into `FlowBlox.Core/FlowBloxIcons.resx`.
- Regenerate `FlowBloxIcons.Designer.cs` with `scripts/Update-StronglyTypedResourceDesigner.ps1`, then use the generated resource key in code.
- Keep the FlowBlox icon resources limited to directly downloaded Pictogrammers SVGs that are actually used; do not import speculative alternatives or custom approximations.
- If the icon is not imported yet, use `FlowBloxComponent` icon as temporary compile-safe fallback and switch to the final icon after import.

## FlowBlock Execute Contract
- Result blocks always emit at least one dataset: when no results remain, `BaseResultFlowBlock` supplies one dataset with null own output
  fields. This preserves chaining, including empty selections and transformations. Never suppress successor invocation just because
  a result is empty; each successor owns its execution guards (`ActivationConditions`, `RequiredFields`, etc.). Runtime aborts still stop execution.
- `BaseSingleResultFlowBlock` exposes exactly one output `FieldElement` (`ResultField`). Do not add output fields or override `Fields` to expose multiple outputs. Use a suitable multi-result base class for such contracts.
- Keep notifications scoped to the concrete operation/context of the flow block.
- Do not rely on `BaseFlowBlock` generic unexpected-error notification for expected domain failures.
- In `Execute(...)`, always leave via exactly one flow contract action:
  - non-result blocks: `ExecuteNextFlowBlocks(runtime)`
  - result blocks: `GenerateResult(...)`
- On handled failures, keep the same contract action (continue with next block or emit empty/default result), paired with a scoped notification.
- For iterator-like blocks, consider a dedicated warning notification when no items are found (empty but valid result set).

## ManagedObject UI Operations
- For ManagedObject associations, default to allowing all UI operations unless the domain context requires restrictions.
- In practice this means: if no explicit `UIOperations` are set, treat it as fully enabled (`Link`, `Unlink`, `Create`, `Edit`, `Delete`).
- Only constrain operations when there is a clear functional or security reason in the specific business context.
