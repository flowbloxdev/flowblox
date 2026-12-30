# 008 - Input files, account and diagnostic dialogs

Date: 2026-12-03
Status: Windows workflows verified for the groups below; remaining migration inventory stays open

## Native scope and reuse

- InsightWindow retains the original column discovery model, current-dataset position and
  single-line value projection. Native GenerationView runs the original Core executor;
  its original model is shared with small WPF/native editor, error and dispatch adapters.
  The generation UI action and ProjectPanel inspection routes now select native windows.
- Assistant execution confirmation is native, including parameter inspection and the
  existing once/remembered/Project-Space policy. Review launches the current app process
  with ArgumentList, supporting an apphost or dotnet instead of assuming FlowBlox.exe.
- LocalAISetupWindow uses the shared original five-step model and Core setup logic.
  Setup prepares project configuration; it does not download or execute an AI model.
  Use the existing async message service, including its awaited success message.
- Assistant debugging uses one native data-driven card surface for messages, usage and
  system messages, replacing the WPF presentation-only subviews. Snapshot/filter/token
  logic remains shared. Dynamic resource keys use the small ActionImage image adapter;
  distinct native visuals share DrawingImages and original MDI SVGs. Diagnostic-specific
  images live in AssistantDebugIcons; existing identical SVGs are referenced once.
- ManageInputFiles retains its original model operations in a shared base. WPF/native
  adapters own source selection, storage dialogs, desktop navigation and messages.
  Native storage uses streams. The existing Core command executor already selects
  cmd.exe on Windows and bash on Unix; command text remains the user's shell-specific
  configuration. Execution now yields the UI and prevents edits/closing until it finishes.
  Removing managed rows still preserves materialized files.
- Login, Registration, PasswordReset and EditUserProperties use the original shared
  models with completion callbacks. Captcha bytes are decoded by thin WPF/native image
  converters. Existing account and project-service code is retained. Project Space and
  Extensions callers use IAccountDialogs. Reset advances its default button with its stage.
- Project metadata, project-version creation and version-metadata editing use their
  original shared models. IProjectSpaceDialogs selects the native windows; version creation
  returns the original backend number. ProjectSpace callers use the native routes.

## Confirmed findings

- Capture a WPF dispatcher when constructing a shared model's dispatch callback. Looking
  up CurrentDispatcher inside a callback invoked by a background event creates/selects
  the wrong thread's dispatcher.
- DataGrid columns do not generate code-behind name fields like native controls. Bind
  visibility declaratively rather than relying on an x:Name-generated column member.
- When testing an action inside a grid, locate its visible row/DataContext. The first
  Button in a grid's visual tree may be a header button; clicking it does not test the cell.
- A generation fixture must attach its test definition to the block's TestDefinitions,
  as well as registering it. Merely registering the definition gives that executor no test.
- System.Windows.Input.ICommand is portable and remains valid in the shared assembly;
  WPF Window, image and Dispatcher types are not.
- Account captcha-dependent commands stay unavailable until their response is loaded.
  Reset revalidates after its code-sent transition. Login ignores a stale metadata response
  after endpoint selection changes; initialization no longer sends the same metadata call twice.
  The original registration username-conflict key is UsernameExists, not Message_UsernameExists.
- GlobalPaths uses SpecialFolder.LocalApplicationData with DoNotVerify, plus a user-profile
  fallback, instead of assuming LOCALAPPDATA exists. UseUserDataDirectory still overrides it.
  DesktopFileSystem centralizes explorer/open/xdg-open; portable Linux reveal opens the parent
  directory. These Linux branches compile but still require a real Linux desktop run.

## Evidence and limits

Windows real-host runner, sequential suites:

- `--native-views-only`: 46 passing assertions, including the existing 34, plus inspection,
  generation, execution approval/parameter inspection, input-file operations and Local AI setup.
  Input execution copies synthetic CSV content entirely below TestResults. Local AI configures
  the bundled Phi4 script/provider in memory, verifies busy/completed state and never executes it.
- `--native-hosted-only=assistant`: 13 passing assertions, including native usage icons,
  combined history selection, background snapshot refresh preserving selected keys and filter popup.
- `--native-hosted-only=accounts`: 11 passing assertions against a loopback synthetic API:
  account/reset/registration/profile workflows plus metadata Cancel/Save and version Create/Edit.
  No production account, email, credentials or provider request is used. Option overrides restore
  in finally and credential persistence remains unchecked.

Reports/screenshots: TestResults/remaining-native-small, remaining-native-assistant-debug
and remaining-native-accounts. Reviewed compact ManagedObjects and native diagnostic/reset
screenshots. OS picker interaction, physical gestures, DPI and Linux acceptance remain open.
Task management, full Project Space/Extensions lists and publishing, custom property/assistant
and execution dependencies are still outstanding. Do not equate these passing groups with
completion of the remaining-view port or the final legacy/Shared source-tree handoff.

Follow-up: [iteration 009](009-catalogs-and-dialog-layout.md) completes the native Project Space
list/publication and extension groups, expands the account/catalog suite to 37 assertions and
records the central WPF-compatible dialog header/footer and width policy. The counts above
remain the evidence for this earlier bounded group.
