# FlowBlox UI Style Manifest

FlowBlox uses two complementary styles: **FlowBlox DarkStyle** for the outer workspace and
**FlowBlox LightBlue Style** for content, configuration and information views. They coexist in the same application.
Choose the style by the surface's purpose, independently of whether Avalonia or WPF renders it.

This document defines the visual contract, maps the current implementation and records the lessons needed for future
style changes. The resource names below describe the current code; the application does not currently expose a switch
between these two styles as alternative whole-application themes.

## 1. Outer workspace and inner content

| Surface | Style | Responsibility |
| --- | --- | --- |
| AppWindow, main menu, dashboard | DarkStyle | Application navigation and workspace background |
| Splash screen and project loading | DarkStyle | Continuous appearance before content is ready |
| Application MessageBox, including its action area | DarkStyle | Application messages, confirmations, warnings and errors |
| Docking headers, tabs, splitters and empty containers | DarkStyle | Panel organization and active-panel indication |
| Native WPF host and deferred content hosts | DarkStyle | Backdrop beneath, between and before loaded views |
| ProjectPanel, its toolbars and footer | DarkStyle | Flow editing workspace; retain the graph's own visual language |
| RuntimeView, log surface and execution controls | DarkStyle | Execution monitoring and debugging |
| Project configuration/property windows | LightBlue Style | Readable forms, property editing and configuration |
| ComponentLibrary content | LightBlue Style | Searching and selecting components inside a dark docking frame |
| Content-oriented views such as property editors and AI chat | LightBlue Style | Reading, editing and structured interaction |
| Project Notice, Quick Start and instructional popup bodies | LightBlue Style | Documentation, Markdown and setup guidance |

A view can deliberately combine both styles. A WPF configuration window can have a DarkStyle title bar and a
LightBlue body. A docked ComponentLibrary has a DarkStyle docking header and a LightBlue content area.
The ProjectPanel is a DarkStyle workspace even though it currently uses WPF.

MessageBox and Splash belong explicitly to DarkStyle. A MessageBox uses one continuous dark surface; its button area
is transparent over that surface, without a separate footer fill. Splash uses the dark workspace palette and a
transparent wordmark. These application-level surfaces are distinct from LightBlue instructional popup bodies.

Localized MessageBox text supports closed `:::box info`, `:::box info bulb` and `:::box info alert` containers.
Use `:::box warning` (closed with `:::` on its own line) for caution: it maps to the existing MDI `alert-outline`
triangle in saturated amber (`#FFB547`) and warm readable text (`#FFE0A6`) on the dark surface.
Keep the marker in the localized resource and show the message through `IMessageBoxService`.
Closed `:::text neutral`, `:::text warning` and `:::text error` sections color a text block without a box or icon.
The markers live in RESX content and use the shared project-status neutral, amber and error palette. They are reusable
MessageBox sections, including for the local-working versus PS chooser; no badge/tag syntax is involved.
Project status uses neutral slate (#BCCDD4), muted amber (#E3B66F) and restrained rose red (#DE8792).
Saved destination icons and labels use muted petrol blue (#9CBCC8). Unsaved icons and labels share the amber status color.
The PS indicator combines content and remote comparison into one direction-aware label: Local changes (not yet in PS),
Remote changes (not yet in the local working), or Conflict (both changed). The local HDD save indicator remains separate.
Source-selection messages use these same labels and omit Unknown instead of displaying a comparison placeholder.
Unknown status stays in the footer tooltip. The PS footer mark is a vector DrawingImage, retaining the source SVG
viewport and outlines so WPF rasterizes it at the final display DPI instead of enlarging a 16-pixel bitmap.

When a name such as "project view" is ambiguous, identify the actual surface before changing it: the flow canvas and
its chrome belong to DarkStyle; the project's configuration forms belong to LightBlue Style.

## 2. FlowBlox DarkStyle

The visual basis is anthracite with a restrained petrol tint. Large surfaces have soft depth; controls remain compact
and easy to distinguish. Dashboard cards are darker than their surroundings. Borders and shadows provide separation
without bright outlines around every control.

### Palette and depth

| Role | Current baseline |
| --- | --- |
| Default workspace background | `#22252B` |
| Host and panel surface | `#252F38` |
| Toolbar/title gradient | `#2C3B43` to `#252C34` |
| Inactive docking header | `#28343D` |
| Active docking header | `#365563` to `#2D424F` |
| Hover / pressed surface | `#3A535F` / `#334B56` |
| Subtle border and separator | `#45606B` |
| Main text | `#E3EDF0` or `#E3EFF2` |
| Secondary text and chrome icons | `#BCCDD4` |
| Petrol action accent | `#89B9C8` |
| Runtime log surface | `#1B232D` |

The dashboard and project-loading screen share a continuous two-stop diagonal background gradient:
`#343B43` at the upper left and `#22252B` at the lower right. Its endpoint is the actual lower-right corner;
avoid intermediate slope changes or an earlier endpoint that leaves a visible flat-color boundary inside the viewport.
Soft radial accents introduce petrol near the upper left and muted violet near the lower right.
Their opacity follows a sampled smooth falloff towards the center and outer edge, reducing visible rings at the cutoff.
These are broad lighting accents, not separate colored panels or decorative contours. Keep dithering enabled to prevent
8-bit banding even when the underlying gradient geometry is smooth.

Dashboard and loading backgrounds render these brushes through `DitheredGradient`, composing the layers before
enabling Skia dithering at the final display resolution. This breaks up visible 8-bit color bands without changing the palette or adding a textured
image. Keep the pattern stable across frames. Unsupported brush features or non-Skia rendering fall back to the normal
Avalonia brush renderer. The original shared gradient resources remain the source of colors and geometry.
Capture radial geometry before Avalonia 12.1.4's immutable conversion: that conversion replaces `RadiusY` with `RadiusX`.

Dashboard cards use the darker gradient `#F525333C`, `#F51F2933`, `#F51B232D`, a subtle border and a small soft shadow.
Eight-digit XAML colors use `#AARRGGBB`; the first pair controls opacity.
Reuse the dashboard brushes for loading states rather than maintaining a second approximation.

### Interaction and meaning

- Distinguish normal, hovered, pressed, selected, focused and disabled states. Active docking headers use a brighter
  petrol surface; inactive headers remain quieter. Keep keyboard focus visible.
- Preserve semantic colors: execution success, warnings, failures, iteration context and references must remain
  distinguishable from ordinary selection. Do not recolor every icon or graph connection to the same petrol accent.
- The graph grid, FlowBlock cards, connections and runtime indicators have their own established contrast and state
  rules. Update them deliberately; a shell-palette change does not authorize replacing their colors indiscriminately.
- Keep log text and status indicators readable on the darkest surfaces. Use gradients for chrome and large surfaces,
  not as decoration behind every line of content.

## 3. FlowBlox LightBlue Style

LightBlue Style supports reading and configuration: white content surfaces, pale blue sections, dark text and blue
interaction accents. It is an intentional counterpart to the dark workspace, not a leftover default to remove.

| Role | Current WPF resource / baseline |
| --- | --- |
| Window and editor background | `FlowBlox.Brush.WindowBackground`, `FlowBlox.Brush.EditorBackground`: `#FFFFFF` |
| Secondary surface | `FlowBlox.Brush.Surface`: `#EEEEEE` |
| Main / secondary text | `FlowBlox.Brush.Text`: `#202830`; `FlowBlox.Brush.MutedText`: `#65737E` |
| Content header | `FlowBlox.Brush.DialogHeader`: `#EDF3F9` |
| Field-group label background | `FlowBlox.Brush.LabelBackground`: `#D9E6F2` |
| Content toolbar | `FlowBlox.Brush.ToolbarBackground`: `#DDE7F3` |
| Border | `FlowBlox.Brush.Border`: `#CCD3DA` |
| Accent | `FlowBlox.Brush.Accent`: `#2F6DB3` |
| Tab normal / hover / selected | `#EFF4F9` / `#DAE6F2` / `#BBD6F0` |

Keep content headers, descriptions, labels, fields and actions visually consistent with their existing shared styles.
LightBlue content should paint its own background explicitly when hosted above a dark native backdrop, so transparent
areas do not accidentally place dark text on a dark surface.
ComponentLibrary, Managed Objects, Field view, AI Assistant, Problems and Tests set their outermost WPF UserControl
background to `FlowBlox.Brush.WindowBackground`. This white root covers margins, empty states and unused content space;
a white list or editor alone is insufficient. Keep the native host dark for the outer workspace, but never let it show
through these loaded LightBlue views.

The project-loading screen places its logo, status text and progress bar directly on the existing dithered background.
Do not wrap this content in a card fill, outline or shadow; dashboard cards retain their own styling.

## 4. Resource ownership and implementation map

| Location | Responsibility |
| --- | --- |
| [Avalonia App.axaml](../FlowBlox.Avalonia/App.axaml) | Global `Workspace*Brush` resources, window/menu defaults and Dock resource overrides |
| [AppWindow.axaml](../FlowBlox.Avalonia/AppWindow/AppWindow.axaml) | Shared `DashboardBackground`, radial lights, card background and loading overlay |
| [DitheredGradient.cs](../FlowBlox.Avalonia/Controls/DitheredGradient.cs) | Shared background composition and dithering; standard brush rendering remains the fallback |
| [PanelDockables.cs](../FlowBlox.Avalonia/Docking/PanelDockables.cs) | Content host backdrop while docking content is absent or deferred |
| [WpfPanel.cs](../FlowBlox.Avalonia/Interop/WpfPanel.cs) | Native `HwndSource` background beneath hosted WPF views |
| [FlowBloxTheme.xaml](../FlowBlox.UICore/Views/Styles/Themes/FlowBloxTheme.xaml) | Shared WPF semantic brushes, LightBlue resources and DarkStyle window chrome |
| [FlowBloxCustomStyles.xaml](../FlowBlox.UICore/Views/Styles/FlowBloxCustomStyles.xaml) | Reusable controls, action styles and shared presentation rules |
| [HostedControlStyles.xaml](../FlowBlox.UICore/Views/Styles/HostedControlStyles.xaml) | Styles for WPF content hosted outside a MetroWindow |
| [ProjectPanelWpfControl.xaml](../FlowBlox.UICore/Views/ProjectPanelWpfControl.xaml) | ProjectPanel chrome, graph styles, selection and connection states |
| [RuntimeViewControl.xaml](../FlowBlox.UICore/Views/RuntimeViewControl.xaml) | Runtime surfaces, toolbar and debugging controls |
| [MessageBoxWindow.axaml](../FlowBlox.Avalonia/Dialogs/MessageBoxWindow.axaml) | DarkStyle application messages |

Avalonia and WPF have separate resource systems. Avalonia's dark theme does not automatically theme WPF content.
`FlowBloxTheme.xaml` intentionally contains LightBlue content resources alongside dark window chrome and imports
MahApps `Light.Steel`. Do not replace that base theme globally to change the outer workspace.

Prefer semantic shared resources over new color literals. Dock's surface, tab, header, splitter and border resources
must resolve to the application's palette, including fallback resources used before a specific control is loaded.
Some existing view-specific brushes and literals remain; consolidate them by visual role when touching those views.
There is not yet a single resource dictionary shared by both rendering frameworks.

## 5. Backgrounds must agree throughout the lifecycle

The visible background is a stack: application window, Dock workspace, content presenter, native host and actual view.
A correctly styled loaded view can still flash an old gray or light color if one of the underlying surfaces differs.

- Give unloaded and empty containers an explicit DarkStyle backdrop. Cover startup, project loading, restoration,
  tab activation, floating panels, unloading and failures.
- Bind deferred content hosts to the shared workspace surface resource.
- Set the native WPF composition background before attaching `RootVisual`. Match the host palette even when the WPF
  view is transparent or has not painted yet; explicit LightBlue content surfaces remain responsible for their body.
- Search background assignments in C# as well as XAML, including `CompositionTarget.BackgroundColor` and resource
  aliases supplied by Dock or MahApps. A stylesheet-only search misses these paths.
- Replace colors by role. A neutral text color, disabled icon, graph grid line or LightBlue content surface is not
  automatically an obsolete dark-workspace background.

## 6. Icons, wordmarks and text

- Keep original Pictogrammers MDI SVG resources for semantic icons. For the Avalonia dashboard, retain vector geometry
  until the final render size and display scale are known. Rasterizing at 16 pixels and enlarging to 18 pixels softens
  contours; using an SVG source alone does not prevent this.
- The existing WPF `SKImage` conversion remains a separate rendering path. Diagnose actual image size, display size,
  DPI and interpolation before replacing a working conversion globally.
- `SvgIconGeometry` supports the existing single-path icons, not arbitrary SVG documents. Preserve viewport padding,
  colors and transforms when adapting an asset; the project icon has a rotated group.
- Wordmarks on gradient surfaces need real transparency, including letter interiors. The dashboard and Avalonia splash use
  [Welcome-transparent.png](../FlowBlox.Avalonia/Assets/Welcome-transparent.png), with high-quality downscaling.
  A subtle shadow may support depth; it cannot repair noisy contours or an opaque background baked into an asset.
  Cropping the old opaque wordmark does not remove its background. Reuse the transparent asset in startup/loading paths too.
- Preserve Markdown in notices and instructional popups: headings, emphasis, links, code, lists and paragraph breaks
  remain Markdown. Use `- ` for list source syntax. The renderer produces the visible list markers.
  Plain text stored in a project notice will remain plain text; the renderer does not invent document structure.
- Use ASCII hyphens in plain UI text instead of Unicode bullets or typographic dashes. Preserve localized characters
  such as German umlauts. Keep new UI strings localized.

## 7. Workflow for the next style change

1. Classify the affected surfaces as DarkStyle, LightBlue Style or a deliberate combination. Identify whether the
   request changes outer chrome, inner content, graph semantics or several of these explicitly.
2. Read the resource map above and inspect current values. Preserve concurrent changes. Update shared semantic
   resources first, then view-specific resources; avoid a repository-wide color replacement based only on RGB values.
3. Check every rendering layer, including hidden hosts, default backgrounds, loading/error states, floating windows
   and native WPF composition. Keep LightBlue bodies explicit above dark hosts.
4. Verify text contrast, keyboard focus, hover/pressed states, disabled actions and semantic status colors. Inspect
   icons and logos at normal size and representative Windows display scales.
5. Build with `--no-restore` and run relevant checks in
   [FlowBlox.Avalonia.IntegrationTests](../FlowBlox.Avalonia.IntegrationTests/README.md).
   ProjectPanel/node checks and project-open failure checks cover different paths; use visual inspection for the
   dashboard, loading overlay, Dock activation, floating panels and transitions. Passing one test group does not prove
   all surfaces were reviewed.
6. If the running app locks build outputs, close it or report verification as pending. Do not use temporary output
   directories to bypass the lock. Resource XML or a successful build alone does not prove the final appearance.
7. Update this manifest when palette roles, style boundaries or resource ownership change. Implement active desktop
   work in Avalonia and shared WPF infrastructure, not in the retired WinForms host.
