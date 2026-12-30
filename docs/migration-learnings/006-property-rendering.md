# 006 - Native property resolver and factories

Date: 2026-12-02
Status: Open - native rendering foundation verified; final property/editor group incomplete

## Scope and baseline

The original resolver, schema, property state, ViewModel transaction workflow and factory
lifecycle are retained at their existing source paths and compiled once by
`FlowBlox.UICore.Shared`. WPF excludes these linked files and uses thin presentation
adapters. This keeps future source comparisons useful when native UICore replaces WPF.
Read entries 001-005, the style manifest and the migration concept before extending this group.

`PropertyControlResolverBase` resolves common annotations; each UI supplies editor
creation. The native resolver returns `PropertyEditorDescriptor` objects. An Avalonia
`IDataTemplate` creates their controls. Avalonia `Control` supplies the visual base where
needed; the shared property state carries an opaque editor object, not a FrameworkElement
emulation. Do not put an Avalonia visual tree in the shared transaction model.

The original `PropertyViewModel.cs` now contains `PropertyViewModelBase`; WPF focus and
window completion live in `WpfPropertyViewModel.cs`. Metadata, validation, deep-copy,
Apply/Save/Cancel, back references and nested transaction preparation remain shared.
The factory base retains constructors, item factories, registry lifecycle and staged
deletion; asynchronous type selection and deletion confirmation stay at the UI boundary.
The native factory needs neither a dummy owner nor synchronous dialog overrides.

## Native presentation

- Text, numeric and nullable input use native controls and an explicit value/draft adapter.
  Boolean uses ToggleSwitch; nullable Boolean uses a three-state CheckBox. Dates use
  CalendarDatePicker. Flat choices use ComboBox; grouped enums use native MenuFlyout
  submenus with typed values, checked state and nullable selection.
- Lists and editable grids share one native DataGrid presentation and collection model.
  Split lists add a native GridSplitter and nested PropertyView. Toolbar order, operation
  permissions and existing association-before-link events are preserved.
- Dynamic sources, value/display members, free-text suggestions, masking, scalar field
  mapping and literal restoration use the existing annotation contract.
- AvaloniaEdit 12.0.0 (MIT) is a direct dependency at the already resolved version; Avalonia
  remains 12.1.4. Existing SQL/JQL highlighting resources are linked once. Field highlighting,
  fallback presentation and soft-wrap rendering use native editor APIs.
- Common action images use central MDI SVG resources and LightBlue buttons. Resizing uses
  a native Thumb with a transparent 16-DIP hit area and a separate 12-DIP glyph.
- File/folder actions use StorageProvider. Initial directory and known-prefix rewriting
  are shared with WPF; separators and path comparisons follow the current OS. This does
  not migrate the remaining global path defaults or establish Linux picker acceptance.

## Confirmed failures and fixes

1. A thread-local dependency guard retained completed keys and prevented subsequent
   activation updates. Remove each active key in `finally`; repeated transitions now pass.
2. Binding initialization and model refresh must not count as user changes. Only successful,
   unequal editor commits set dirty state. Conversion errors keep the draft without writing
   the model. Semantic DataAnnotations run after writing the working copy so cross-property
   validators can observe and repair consistent state; normal Save rejects remaining errors.
3. Virtualized grid cells displayed another row's editor after scrolling. Disabling template
   recycling alone was insufficient for ProDataGrid's cell reuse. `PropertyGridCell` follows
   DataContext changes; persistent row descriptors own drafts and validation, not visuals.
   Scrolling away/back now retains an invalid draft and blocks parent Save correctly.
4. Replacing selection with two text assignments produced multiple commits/undo steps.
   Shared insertion builds one replacement string; native code uses Document.Replace.
5. A queued metadata refresh could run after a new code edit and clear its undo history.
   Capture the edit version, skip stale queued synchronization, and defer fallback rendering
   until document updates end. Insertion and fallback Undo workflows both pass.
6. Screenshots immediately after replacing a selector could show an empty editor region.
   Update layout and wait for the actual visible control bounds before capturing.
7. Deep-copy tests initially used the configured user protocol directory. Tests now override
   `PathsDeepCopierProtocolDir` only for the run, restore its raw persistent value in `finally`,
   and write protocols beneath the result directory without saving user configuration.

## Validation evidence

- `dotnet build FlowBlox.Avalonia.IntegrationTests/FlowBlox.Avalonia.IntegrationTests.csproj --no-restore`:
  succeeds with existing warnings.
- `--native-hosted-only=properties`: 50 passing assertions across scalar/dependency,
  collection/association, nested transaction, dynamic choice, code and grouped-enum workflows.
  Synthetic Windows desktop fixtures; no external flows or live AI requests.
- `--native-hosted-only=properties-compat`: 20 passing retained WPF assertions for nested
  edit/save/cancel/row refresh and editor scrollbar sizing after the common extraction.
- `--native-views-only`: 31 passing existing small-dialog assertions after the shared
  theme additions. The portable UICore `net10.0` project also builds independently.
- Reports: `TestResults/native-property-factories/smoke-result.json` and
  `TestResults/native-property-compat/smoke-result.json`. Native screenshots cover scalars,
  grid scrolling, split details, choices, code and grouped menus. Build and UI assertions
  do not prove physical mouse, clipboard, accessibility, DPI or Linux behavior.

## Completion and next iteration

Parity accepted: **No for the complete final group**. The resolver/factory foundation
and the listed native workflows are verified, but production parent PropertyWindow routes
still use WPF. FieldSelection, Toolbox and custom object editing use explicit existing host
adapters; no additional message dialog was introduced.

Next: wire the native parent PropertyWindow and its callers, then close dependencies on
FieldSelection/Toolbox, custom editors, parameter gestures, component assistant, global editor
preferences and extension UI contracts. Finish collection image-header/width variants and
the full keyboard/resize/visual matrix. Keep unresolved areas in the feature inventory;
do not rerun an unchanged general control suite for every annotation or window.

The eventual project rename/removal of WPF remains a separate finalization step after
production route and parity acceptance. Keep original shared source paths and translations
single-sourced until then.
