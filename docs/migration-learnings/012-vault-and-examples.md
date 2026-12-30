# 012 - Native Vault and example selection

Date: 2026-12-03
Status: Native production routes and Windows workflows verified

VaultWindow uses the common LightBlue header, footer, full-width editors and card surfaces.
Back precedes Apply, matching the original. Apply stores without closing. The original
working-copy, naming and dirty behavior now lives in shared VaultViewModel/VaultItem files
under the original ViewModels tree; WPF and Avalonia provide presentation adapters.
Original neutral/de resources compile once in Shared. Vault-specific images reuse Core MDI SVGs.

Avalonia TextBox.PasswordChar replaces WPF's PasswordBox/TextBox synchronization. The Vault
mask toggle still edits IsPassword metadata as before. This differs from a local reveal toggle,
which must never change a field's password metadata. Selection and masking restoration do not
mark a working copy dirty. Errors and discard prompts use the existing asynchronous application
message service and the immediate owner. Reject repeated close requests while a prompt is open.

The native Vault menu workflow passes nine checks in two flows: initial availability, masked
editor/list, space-normalized names, protected persistence and reference resolution, visible
card/editor widths, clean reopen/selection, duplicate-name rejection, draft deletion and both
dirty-close answers. All storage is isolated under TestResults; no user credentials are accessed.
Report and reviewed screenshot: TestResults/remaining-native-vault.

Wait for list containers and a render frame before capturing a screenshot after synchronous
Apply. Model state was already correct while the first capture still showed the previous frame.
The test now checks realized card and visible editor bounds before capturing.

ExampleProjectsWindow is also native and the main-menu caller is switched. Original selection
logic and resources are shared. Its three checks cover disabled Open, exact selected path and
Back without a result. The latest small-dialog suite before Vault passed 49 checks. It injects
synthetic entries; distributed catalog metadata loading is not newly verified by those checks.

Linux secure storage and desktop acceptance remain open. No source-tree handoff or Shared
removal occurs before the remaining views and interaction gates pass.
