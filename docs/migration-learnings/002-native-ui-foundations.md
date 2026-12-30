# 002 - Native UI foundations

Date: 2026-12-02
Status: Windows desktop workflows verified. Extended DPI/IME/keyboard/Linux acceptance remains open.

## Decisions for subsequent windows

- Reuse framework-independent logic. Prefer Avalonia's standard controls/templates to recreating MahApps or mapping WPF-specific helpers.
- All native configuration windows use one shared LightBlue style. The former hover-like light surface becomes the neutral button appearance;
  use a separate pale-blue hover and slightly stronger pressed state. Keep keyboard focus, disabled/command states and accessibility intact.
- Labeled action buttons always have an icon on the left. Standard size: 16-DIP icons, 8-DIP label gap, minimum 120 x 32 DIP button,
  left-aligned content. Stack Apply and Back in one column and stretch both to the same natural width, including longer translations.
- Preserve each source view's button-bar order. Back always uses the left arrow; Save commits and closes;
  Apply commits and stays open when offered. Use one icon and semantic color per action type across all windows.
- Hover is centrally `#D4E5F5`, hover border `#86ADD1`, pressed `#BCD5ED`; do not override these per-window.
- Clickable icons have rectangular hit areas of at least 16 x 16 DIP, without enlarging their visible glyph.
- Central shared imagery: `FlowBlox.UICore.Avalonia/Resources/FlowBloxIcons.axaml`, including action images and FieldSelection.
  Preserve original MDI SVGs in resources; reference existing Core SVGs rather than copying them. Render as native DrawingImages,
  tinted with semantic brush resources. Avoid small raster intermediates so scaling remains vector-based.
- Owner-specific imagery: `Resources/<WindowName>Icons.axaml` plus owner-specific assets when needed.
  Keep these dictionaries local to the view. Do not duplicate shared icons or create empty dictionaries for every window.
- Use the existing `IFlowBloxMessageBoxService.ShowMessageBoxAsync` for questions and errors. Do not introduce another confirmation/error dialog.
  Inline messages would require a separately agreed interaction need; do not install another UI toolkit just to imitate MahApps dialogs.
- The host owns window selection/modality. Its owner service follows the visible owned-window chain, so a question from Options belongs to Options.
  Native view code never calls `.Wait()`, `.Result` or synchronous modal dispatcher wrappers.

## Implementation

- `Styles/FlowBloxTheme.axaml` contains neutral/hover/pressed/disabled button surfaces and shared Apply/Back content templates.
  It keeps Avalonia's existing Button ControlTheme; only style/resources/content templates change.
- Options uses a single stacked action column. Its toolbar, selector and tree images use the central icon dictionary.
- New `check.svg` and `arrow-left.svg` are original Pictogrammers MDI SVGs. Other shared images reuse existing Core resources.
- `SvgGeometryExtension` accepts resource bytes or an `avares` SVG URI; the existing single-path parser remains the only geometry parser.
  This supports the actual MDI assets, not arbitrary SVG documents or arbitrary SVG fill/transform semantics.
- The framework-free message contract and two result/type enums are linked into Shared and excluded from WPF compilation,
  just like the existing Options ViewModels. Existing namespaces/source files remain in place.
- The active host adds an asynchronous entry point to its existing service and shares icon/result mapping with its synchronous compatibility API.
  The interface's unsupported default preserves retired synchronous hosts' source compatibility; the active host implements real async messages.
- The earlier Options-specific confirmation/error window code has been removed. Existing name-entry and placeholder-selection prompts are retained.

## Validation and findings

- `dotnet build FlowBlox.UICore.Avalonia --no-restore`: passed with 0 warnings and 0 errors.
- The first desktop build could not copy DLLs because FlowBlox and Visual Studio held the active host outputs open.
  Do not kill the developer's application or use a temporary output directory; ask the developer to close that session before retrying.
- The updated Windows desktop run passes 24 assertions in the two existing Options workflows, including action alignment,
  DrawingImage sizing, actual pointer hover, the 20-DIP tree hit area and message-service ownership.
- Screenshots: `TestResults/native-options/native-options-buttons.png`, `native-options-hover.png`, `native-options-confirmation.png`.
- Avalonia 12.1.4's Fluent tree template already has a transparent rectangular Border around a 12 x 12 DIP ToggleButton.
  The central style raises the ToggleButton to 20 x 20 and pins ChevronPath to 12 x 12. The transparent corner passes InputHitTest.
  This fixes the undersized target; it does not prove that every perceived missed click had that cause.
- New MDI SVGs carry their original upstream license and Apache 2.0 text; the upstream icon-asset license differs from the code license.

## Next iteration

- Reuse the passing focused desktop scenarios; repeat them only after a shared-style, package or interaction change.
- Update the [feature inventory](ui-feature-coverage.md) with observed results. Reuse these shared controls in subsequent views
  instead of repeating their entire test matrix; test newly introduced interactions and the view's own behavior.
- Keep full DPI, Linux, IME and keyboard acceptance explicitly open until exercised on their target environment.
