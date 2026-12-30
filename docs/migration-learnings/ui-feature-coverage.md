# Native UI feature coverage

This is the cumulative migration inventory, not a claim that every FlowBlox UI feature is already known.
Expand it when inspecting each view's dependency closure. Keep verified evidence distinct from a planned test.

Status: **Verified** means the listed behavior passed on the stated environment; **Partial** means only its stated subset passed;
**Open** means no native migration evidence has been established here. WPF-only tests do not establish native parity.

Evidence O1: `NativeOptionsWindowChecks.CheckNativeOptionsEditAsync`.
Evidence O2: `NativeOptionsWindowChecks.CheckNativeOptionsInputTypesAsync`.
Both run in the real Windows desktop through `--native-options-only`, using Avalonia 12.1.4 and isolated synthetic configuration.
Iteration 001 baseline on 2026-12-02: 2 workflows, 19 passing assertions, exit code 0.
Updated [iteration 002](002-native-ui-foundations.md): 24 passing assertions, including shared button presentation,
real pointer hover, message ownership and transparent tree hit area. Additional native views use `--native-views-only`.
Updated [iteration 004](004-selection-and-grid-pilot.md): 31 passing native-view assertions; Options rerun remains 24/24.
Updated [iteration 005](005-hosted-views.md): all nine built-in hosted views are native; **92 passing Windows assertions**,
plus **40 unit tests**, **31 small-dialog**, **11 docking**, **6 surface** and **5 graph-state** assertions.
Options retain 23 passing logical assertions; the final physical-hover assertion is blocked by LockScreenBackstopFrame.
System clipboard checks remain failed/open with CLIPBRD_E_CANT_OPEN. Passing synthetic pointer tests is not physical-input proof.
See [iteration 001](001-options-window.md) for commands, reports and differences. Linux is unverified throughout this first entry.

## Verified or partially verified features

Property evidence P6: [iteration 006](006-property-rendering.md),
`--native-hosted-only=properties`: initially **50 passing Windows assertions**, now 88 with P7 dialogs. The separate
`properties-compat` filter passes 20 retained WPF assertions; these are compatibility
evidence only. Generic native parent PropertyWindow routes now pass; custom editors remain open.

Evidence P8: [iteration 008](008-input-account-and-diagnostic-dialogs.md), Windows real-host:
46 small-dialog, 13 assistant and 11 loopback account/metadata assertions pass. The new groups
reuse the existing control coverage and exercise their own workflow transitions.

| Generated property feature | Status | Verified native scope | Still open |
| --- | --- | --- | --- |
| Scalar conversion and validation drafts | Partial | Comma/dot numbers, nullable values, enum/date/Boolean, conversion errors retained, annotation errors block Save | Full culture/keyboard matrix and object-level rule combinations |
| Annotation schema and dependency refresh | Partial | Hidden groups, getter-only, repeated activation/read-only/password, cleanup | Wider grouping/maximization/focus combinations |
| Observable choices and grouped enums | Partial | Value member, source removal without null writes, suggestions, masking, native submenus and nullable choice | Physical popup/search/keyboard and arbitrary grouped source replacement |
| Generated grid editing and virtualization | Partial | Dynamic columns, invalid draft survives scrolling, model remains unchanged on conversion failure, Save blocked then corrected | Image-header/column-width variants and larger mixed editors |
| Collection and association operations | Partial | Reorder, create/staged delete, awaited link reentry protection, before-link substitution, unlink, field-map literal restoration | Full multi-selection/delete-confirmation/error matrix |
| Shared property transactions | Partial | Native deep-copy, parent Apply/fresh copy/Cancel, nested Apply/discard/continue/parent commit | Native parent PropertyWindow routing and closing/focus parity |
| Native code editor | Partial | SQL/JQL, atomic insertion, Undo, fallback presentation/Undo, wrap without model mutation, dynamic single-line mode | Completion/folding/preferences, physical input and larger language matrix |
| File/folder and editor helper actions | Partial | Native StorageProvider implementation, shared path policy; code insertion and scalar unlink exercised | Interactive OS pickers; native FieldSelection/Toolbox and parameter gestures |

| Feature | Status | Evidence and exact scope | Still open |
| --- | --- | --- | --- |
| Native menu-to-dialog route | Verified | O1: real host Options menu opens native window | Other host boundaries and remaining WPF callers |
| Asynchronous owned modal dialogs | Verified | O1/O2: main and child dialogs, result/lifetime completion | OS focus/z-order edge cases |
| Initial and restored input focus | Verified | O1: name input, return to value after picker | Tab traversal, native IME |
| Compiled typed bindings | Verified | O1/O2: tree, details, editor visibility, commands | Dynamic property editors |
| TwoWay text editing | Verified | O1: name/value draft and rename/persistence | Clipboard, multiline keyboard behavior |
| Command enable/disable | Verified | O1/O2: Apply dirty/clean; Delete system/custom | Async command reentry in native views |
| Button invocation | Verified | O1/O2: ButtonAutomationPeer for Apply/Delete; routed Click for prompt actions | Physical mouse/keyboard automation |
| Tree hierarchy/selection | Verified | O1: new nested option selected and expanded | Very large trees, virtualization, drag/drop |
| Tree filtering | Verified | O1: case-insensitive filter retains selected leaf | No-match and dirty-switch behavior |
| Tree scrolling | Partial | Native AutoScrollToSelectedItem enabled; screenshots show selected branch | Explicit viewport assertion for offscreen selection |
| Native ComboBox | Partial | O1/O2: select types and placeholder items | Open popup, keyboard/search, custom item templates |
| Boolean editor | Verified | O2: type switching, native toggle, canonical persisted Boolean | Nullable scalar use in generic UI |
| Password editor | Verified | O2: masked TwoWay value, Windows protected-storage save/round trip | Reveal UI, Linux secure provider |
| Placeholder insertion | Verified | O1: native option picker replaces selected text and updates draft/focus | Other sources, multi-selection, exclusions |
| Validation feedback | Partial | O1: empty name rejected, draft retained, owned error dismissed | Other rules, inline generic editor errors |
| Apply/rename/persist | Verified | O1: key renamed, XML updated, clean command state | Generic nested transactions |
| Dirty-close confirmation | Verified | O2: cancel retains draft; confirm discards it | OS shutdown and repeated close edge cases |
| Metadata read-only states | Verified | O2: system name/type protected, Delete disabled | Dynamic annotation activation/read-only |
| Reset confirmation | Verified | O2: cancel preserves data; confirm clears details and retains custom options | Separate failure injection |
| Delete/persist/clear selection | Verified | O2: custom option removed from model and XML | Association unlink/delete semantics |
| Shared WPF/native logic | Verified | O1: WPF baseline opens with identical draft/command model | Native callers for all other views |
| Localization | Partial | Existing English/German resources reused; German desktop captured | Explicit English runtime, culture switching, long translations |
| SVG/PathIcon | Partial | Existing resources/parser reused; toolbar/tree visible in screenshot | High DPI, transformed/multipath SVGs |
| LightBlue/DarkStyle surfaces | Partial | White form, pale-blue labels, dark messages implemented; screenshots reviewed | All hover/focus/disabled states, native chrome equivalence |
| Shared action-column alignment and left icons | Verified | O1: equal widths and matching icon x-coordinates | Other localized bar layouts |
| Native shared SVG DrawingImages and tint brushes | Verified | O1: DrawingImages rendered at 16 DIP; native screenshots | Full DPI matrix, arbitrary SVG formats |
| LightBlue button default/hover/pressed/disabled | Partial | O1: actual pointer enters the button and changes the rendered presenter to the central hover color | Full physical pressed/focus matrix |
| Existing async application message service | Verified | O2: existing MessageBoxWindow is owned by Options; cancel/confirm complete | Shutdown/reentrant close edge cases |
| Tree expander rectangular hit area | Verified | O1: 20-DIP control, 12-DIP glyph, transparent-corner InputHitTest | Repeated physical clicks under scaling |
| Read-only About dialog and owner-specific logo | Verified | Native views: real About menu, resource resolution, Back and owner restoration | Higher DPI/keyboard matrix |
| Native execution-index editor | Verified | Native views: zero Save, invalid negative input, remove sentinel and Back | Actual ProjectPanel undo/redo integration |
| Dashboard visibility draft | Verified | Native views: real ManageDashboard button, cancel discard and Save apply | Layout restoration after restart |
| Grid settings draft and validation | Verified | Native views: minimum rejection, valid dimensions/toggle Save and Back discard | Full non-numeric keyboard/paste matrix |
| Typed generic selection | Verified | Native views: standard ComboBox returns original DisplayItem; empty disabled state and cancellation | Remaining WPF property-factory callers, popup keyboard search |
| Card-list selection and command state | Verified | Native views: example prompt requires selection; Use returns exact text; Back discards | Pointer double-tap and production file/language fallback integration |
| Editable grid checkbox and bulk state | Verified | Native views: actual checkbox cell edit/commit, partial header, select/deselect and original field identity | Keyboard edits, row insertion/deletion/reordering |
| Editable grid dropdown and save commit | Verified | Native views: live template ComboBox changes draft; Save commits active row and applies override | Invalid values, keyboard cancel, generic dynamic columns |
| Existing Reset semantics | Verified | Native views: notification Reset confirmation applies defaults immediately and leaves editor open | Error injection |
| Modeless owned-window reuse | Verified | Native views: transaction factory activates the same native instance | Minimize/focus across OS desktops |
| Background UI refresh and lifetime cleanup | Verified | Native views: Task.Run registry events refresh monitor; close detaches events and stops later changes | High event volume, application shutdown race |
| Grid row styling and read-only columns | Partial | Transaction monitor screenshot: current-row tint/arrow and read-only history columns | Sorting/resizing keyboard paths and virtualization |
| Popup context-menu command binding | Verified | Native views: opened monitor context menu resolves ClearInactive and removes completed rows | Physical pointer invocation and other popup scopes |
| Native Dock lifetime and persistence | Verified | All built-in panels use no child HWND; hide/restore, real floating/redocking and persisted dimensions pass 11 checks | Multi-monitor/DPI and Linux matrix |
| Field filtering, presentation and clipboard | Verified | Hosted group: original identity, background runtime mutation, multiline normalization, password masking, copy and filtered-selection cleanup | Clipboard reruns currently blocked by Windows CLIPBRD_E_CANT_OPEN; keyboard/extended selection matrix |
| Native subflow diagram | Partial | Hosted group: live unsaved dependency, missing-child state, card/edge rendering, Reload/cache replacement and target change | Physical pan/open/notice gestures |
| Dark runtime output and execution controls | Verified | Hosted group: batched colored/selectable log, 30000-character limit, pending clear and real pause/resume/abort/settings | Physical slider gestures, clipboard, Linux |
| Native component tree and drop payload | Partial | Filter hierarchy/runtime gate, native concrete-type payload, type rejection and graph creation through the existing name editor pass | Platform clipboard roundtrip and physical drag |

| Managed objects and action dropdown | Verified | Registry identity, native DropDownButton/MenuFlyout item scope/icons, action invocation, delete and real Undo | Property/dependency editor acceptance remains separate |
| Native test workspace | Verified | Real Core pass/fail execution, selection state, protocol and selected reset, readonly/reentry guards | Existing test-definition editor remains WPF |
| Assistant history, Markdown and usage | Partial | Real history persistence/restore, heading/list/code rendering, diagnostic expander, session cost, new/back lifecycle, Ctrl+Enter binding | Paid/live UI streaming, links/tables interaction, clipboard and physical keys |
| Graph editing and history | Verified | Routed native select/drag/connect/pan, Ctrl+Z/Ctrl+Y, canceled paste, registry creation and Undo/Redo; 35 checks include prior menu/focus evidence | Physical gesture combinations, large graphs and Linux |
| Graph state rendering | Verified | Five state checks plus inspected WPF/native screenshots; card dimensions, selected/reference/runtime/disabled/warning/error accents | Note/progress visual matrix, wider DPI/OS comparison |

## Features to establish in later views

| Feature group | Status | Suggested evidence owner |
| --- | --- | --- |
| Enter/default button, Escape/cancel, Tab/Shift+Tab, accelerators | Open | First dialog/form iterations |
| Clipboard, text selection, shortcuts, IME/composition | Open | Native text/content editor |
| Dropdown popup keyboard/search and custom selection control | Open | First genuine custom selector; use standard ComboBox if sufficient |
| File/folder/save dialogs, cancellation and ownership | Partial | P8: native input-file/content storage adapters implemented; nearest-owner dialog workflows pass. OS picker interaction remains open |
| Date/time, culture, null handling, numeric conversion | Partial | P6: native date, nullable and comma/dot numeric commits; broader culture/time matrix remains open |
| Lists, multi-selection, add/remove/reorder | Open | First native collection view |
| Editable grid validation, dynamic columns and cancel | Partial | P6: generated columns, persistent invalid drafts, parent validation/Apply/Cancel pass; image-column variants remain open |
| Association link/unlink/create/edit/delete | Partial | P6: link substitution/reentry/unlink and collection create/delete pass; complete dialog/error matrix remains open |
| Dynamic annotation groups/order/visibility/activation | Partial | P6: hidden groups, repeated activation/read-only/password pass; full grouping/focus matrix remains open |
| Nested objects, deep copies, transactions, apply/save/cancel | Partial | P6/P7: native PropertyWindow and nested ManagedObject Create/Save/parent Cancel pass with nearest-owner centering; remaining custom factory routes stay open |
| Field sources, scalar references, suggestions, file/code buttons | Partial | P6/P7: suggestions, scalar unlink/literal restoration, native field picker and Regex Toolbox insertion pass; native OS file picker matrix remains open |
| Editor syntax highlighting, completion, folding, wrapping, renderers | Partial | P6: SQL/JQL, fallback, wrap and Undo pass; completion/folding/preferences remain open |
| Markdown tables/code/links/copy, streaming and cancellation | Partial | Native assistant history renders code/formatting; shared async approval/context tests pass. Live streaming, link/table input and clipboard remain open |
| Progress, notifications, errors and lifetime cleanup | Partial | Modeless registry monitor cleanup passed; runtime/Assistant streaming and progress remain open |
| Menus, context menus, split buttons and transient popups | Partial | Monitor context-menu binding and native property commit split-button popup pass; broader keyboard/physical popup matrix remains open |
| Graph drag/select/pan/zoom/connect/reconnect/auto-scroll | Partial | Native select/drag/pan/connect/undo pass; edge-scroll and physical gestures require wider acceptance. Do not infer zoom support beyond the reference |
| Docking, floating, restoration and graph keyboard handling | Partial | Native floating/persistence and routed Ctrl+Z/Ctrl+Y/focus pass; wider physical shortcut matrix remains open |
| Extension UI contract | Open | Sample extension migration |
| DPI/font metrics/resizing, clipping and screenshots | Open | Representative Windows/Linux scaling matrix |
| Linux startup, X11/Wayland, ownership, OS dialogs and clipboard | Open | Portable runtime and Linux desktop phases |
| Accessibility names, focus indicators, UI automation patterns | Partial | Options icon names exist; full accessibility checks pending |
| Input-file placeholders, command execution and managed-row removal | Verified | P8: native Ctrl+F picker updates the command cell; Core materializes/copies synthetic CSV; command availability restores; multi-delete retains physical files; read-only blocks mutation/execution |
| Account, captcha and reset stages | Verified | P8: loopback Login, registration mismatch/correction, captcha rendering, owner-centered staged password reset and profile Cancel/Save; no production server or email |
| Project Space metadata/version forms | Verified | P8/P9: loopback metadata Cancel/Save, returned created version number and version-comment update; native list and publication also exercised in P9 |
| Local AI configuration progress and completion | Verified | P8: native five-step Phi4 configuration, awaited message blocks closing, startup script/provider mapping and final disabled Configure; no model execution/download |
| Diagnostic usage, multi-selection and live filters | Verified | P8: native MDI usage metrics, combined read-only editor selection, background snapshot refresh preserves keys, native filter popup limits system messages |

Evidence P9: [iteration 009](009-catalogs-and-dialog-layout.md), Windows real-host:
37 loopback account/catalog assertions; affected small-dialog 46, assistant 13, properties 88
and retained WPF Project Space/extension compatibility 22 pass.

| Additional feature | Status | Verified scope | Still open |
| --- | --- | --- | --- |
| Shared dialog header/footer and available width | Partial | P9: original header palette, MDI symbols, central layout and title icon sizing; native catalog header/list resize assertion, screenshots and affected regressions | Physical resize/DPI and complete dialog inventory |
| Project Space browsing and publication | Partial | P9: scoped favorite toggle, async creator names, filters, exact working/stable selection; Create/Update ZIP payload, identities, callbacks and owned busy messages | Production server, focus and larger SubFlow/error matrix |
| Extension metadata and administration | Partial | P9: DLL metadata without load, version validation, API Create, dirty Apply without closing, publication/tree icon/delete guards | OS picker, actual archives, upload failures and production server |
| Extension project configuration | Partial | P9: native version popup; online add/update/remove and offline selection/remove synchronize original project collections | Actual plugin loading/unloading, restart and dependency conflict matrix |

Evidence P10: [iteration 010](010-task-management.md), --native-hosted-only=tasks:
nine passing Windows assertions in two workflows against an in-memory scheduler.

| Additional feature | Status | Verified scope | Still open |
| --- | --- | --- | --- |
| Combined date/time input | Partial | P10: native date plus time controls retain the complete bound schedule value; interval mode enables dependent input | TimePicker physical popup/keyboard, culture/DST and generic property calendar adoption |
| Task configuration and runner request | Partial | P10: local and Project Space tasks, native owner chain, input/option editing, Apply without closing, request persistence and removal | Real Windows scheduler mutations, Linux systemd provider and OS-specific option defaults |
| Task commands and session status | Partial | P10: Run/Stop availability through isolated service; synthetic runner response/log status | Actual execution, permissions/failure matrix and external editor launch |

## How to use this list

- For the first few views, explore missing interaction areas and write down confirmed failure/fix pairs.
- Later, normally add one or two workflows for the view's own state changes and new features. Link existing coverage instead of duplicating it.
- A shared-control change, package upgrade or concrete regression warrants rerunning the affected evidence; an unchanged reused control alone does not.
- Update the relevant row after a passing run, including platform, behavior and gaps. Do not promote planned or screenshot-only checks to behavioral proof.

## P11/P12 follow-up evidence

- Configured filesystem paths: 82 focused Windows unit regressions pass; FL/DI normalization follows placeholders without changing stored values or ordinary text. Real Linux execution remains open. See [011](011-filesystem-paths.md).
- Vault: nine native Windows checks in two flows cover protected Apply, masking, duplicate validation, selection and discard. Example selection adds three checks; its small-dialog suite passed 49 before Vault. See [012](012-vault-and-examples.md).

## P13 follow-up evidence

| Feature | Verified Windows scope | Remaining gap |
| --- | --- | --- |
| Native execution configuration/history | 8 checks in two flows: required input, protected presets, list paste, read-only history and response polling | Real Runner process/termination, external editor and Linux |
| Native output presentation | 5 checks: single/multiple/empty output, reset and owned full-content inspection | Physical clipboard and very large results |
| Local password reveal | Property suite now 90; local reveal/remasking preserves model and dirty state; read-only history reveal also passes | Wider keyboard/accessibility matrix |
| Shared empty messages | Original 18 DIP icon, muted gray text, shared template across views and generated collections; affected workflows pass | Remaining assistant/popup views |
| Native test-definition editor | 9 assertions: production route, working copy, Back/Apply/Save, expectation actions, Core execution/results/logs and read-only/busy guards; original row screenshot comparison | Linux and broader runtime interaction matrix |
| Component assistant rail | 8 offline assertions: retained chat, working-copy tool updates during detached settings, owned diagnostics, Apply/context renewal, disposal and read-only exclusion; guidance now native in 016 | Running assistant busy-state acceptance and Linux |
| Component guidance and image interaction | 10 Windows assertions in two flows: production Help, fit/zoom/pan/reset/navigation, manual versus onboarding completion, dismissal/suppression/forced reopening. Five prerequisite unit tests cover async sequencing. | Linux desktop, physical input variations and external links |
| Property explanations | The native preview stops at the continuation marker. Read More opens the complete text in the read-only content window owned by the property editor. The property suite passes 91 assertions after the project move. | Linux desktop |
| Avalonia-only desktop and custom extension windows | The production runtime configuration names only Microsoft.NETCore.App. The native graph, dock focus and workspace surfaces pass without the previous WPF host. The sample extension commits Apply and discards the next working copy through its native owned window. | Linux desktop and third-party extension conversion |
