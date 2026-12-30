# 009 - Catalogs, extension management and shared dialog layout

Date: 2026-12-03
Status: Windows workflows below verified; full migration and cross-platform desktop acceptance remain open

## Scope and retained behavior

- Native PSProjectsWindow preserves the original search/ranking, creator-name cache, account,
  metadata/version, deletion and selection logic in PSProjectsViewModelBase. Opening a working
  project or a specific stable version returns the original PSProjectSelection. Favorites use
  the existing scoped store. SubFlows reuse the native hosted view. Both main-menu routes are native.
- Native CreateOrUpdatePSProjectWindow shares the original publication model and one native
  ProjectSpaceProjectFormControl for both tabs. Prepare/upload/restore and local/remote identities
  are preserved. Initialization runs after Opened so messages have a visible dialog owner.
- Native CreateExtensionWindow, CreateExtensionVersionWindow, ManageUserExtensionsWindow and
  ExtensionsWindow retain the original API, assembly metadata, version validation, dependency
  validation and project-installation logic. The original source files compile once in Shared;
  thin WPF/native boundaries handle completion, file storage and application restart.
  Main-menu and ComponentLibrary entry points now share the native catalog route; its child
  administration and creation windows also use native dialogs.
- Native file operations reuse StorageFiles and Avalonia StorageProvider. Reading local assembly
  metadata requires a local path but does not load an extension. Actual OS picker interaction,
  loading/unloading plugins, archive dependency extraction and restart remain unverified here.

## Shared appearance and layout contract

- Read the original FlowBloxTheme.xaml, including its shared DialogHeader, Description and title
  styles. The native DialogHeader and FlowBloxDialogStyles.axaml reproduce the pale blue header,
  original MDI symbol, 32 DIP title icon, 14 DIP semibold title, separator and description colors.
  FlowBloxTheme.axaml remains the single LightBlue entry point. PropertyWindow's custom action
  header uses the same named surface/title classes while retaining its transaction menu.
- Headers and descriptions fill the available content width. ScrollViewer content stretches;
  ListBoxItem content stretches; grids paint a white content surface. Expanders stretch both
  their header and content and use central LightBlue hover/pressed resources. Retain the native
  template rather than recreating its keyboard or expand/collapse behavior. Consulted the
  [Avalonia 12.1.4 Expander template](https://github.com/AvaloniaUI/Avalonia/blob/12.1.4/src/Avalonia.Themes.Fluent/Controls/Expander.xaml).
- Use dialog-footer for the common horizontal action layout; retain each source dialog's button
  order and actions. Back/Close always uses the same left arrow. Save commits and closes; Apply
  commits and stays open, only when offered in the source. Never introduce Apply just to reuse a style.
- Keep form headers outside scrolling form bodies. Longer extension/metadata forms scroll inside
  the available space instead of pushing their footer out of view. Domain-specific tree/version
  icons remain in ExtensionsWindowIcons; shared semantic and header images have central resources.

## Confirmed failures and fixes

- A ReflectionBinding object element inside MultiBinding could not resolve $parent[Window] at
  runtime. An explicit RelativeSource with AncestorType={x:Type Window} resolves the creator cache.
- WPF CommandManager requery is absent in portable models. Invalidate commands when selection,
  item dirty state or async version-content availability changes. Observe the selected item's
  PropertyChanged; do not make a native template poll the API. Released now raises PropertyChanged
  on the existing FbVersionResult, immediately refreshing the tree icon and publication guards.
- Assigning Width/Height=16 inside ActionImage's constructor gave those local values precedence
  over a 32 DIP header template. Override the property defaults instead. Ordinary action icons
  remain 16 DIP; the header template can set its intended size.
- A successful publication callback may close while IsBusy is still true. Distinguish that own
  successful close from an external close attempt; keep external closing blocked during upload.
- API contract checks must follow the existing client routes: extension versions use version.php,
  not extension_version.php. The initial assertion used the wrong route; production code was correct.

## Evidence and limits

Sequential real Windows desktop runs after the shared layout changes:

- --native-hosted-only=accounts: 37 passing assertions. Seven account, four metadata, five Project
  Space list, five publication, five extension form, five administration and six catalog/layout checks.
  Uses a synthetic loopback HTTP server, scoped favorite store and in-memory project metadata.
- Publication checks inspect the actual ZIP project_file.json, prepare/restore counts and identity
  preservation. Extension checks inspect POST/PUT metadata, dirty Apply, owned busy messages,
  publication guards, version dropdown, online add/update/remove and offline library selection.
  They do not publish remotely, load a plugin or restart the application.
- --native-views-only: 46; assistant: 13; properties: 88; --project-space-only: 22 retained WPF
  compatibility assertions pass. Compatibility evidence does not establish native UI parity.
- Reports/screenshots: TestResults/remaining-final-accounts, remaining-final-small,
  remaining-final-assistant, remaining-final-properties and remaining-final-project-space-compat.
  Native catalog, administration, creation and publication screenshots were reviewed.

Native UI Core and Windows host build with --no-restore. Linux desktop, physical pickers,
keyboard/focus edge cases and DPI remain open. Next groups include task management/scheduling,
custom property/assistant editors, execution/output windows and vault. The full interaction matrix
and final legacy/source-tree/Shared handoff from iteration 007 are still outstanding.
