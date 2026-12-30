# 016 - Native component guidance and Quick Starts

The active host now opens native ComponentPopupWindow for Help, project/component assistant help,
iteration help, component opening/validation and execution-environment prerequisite guidance.
Existing providers retain their text, step definitions and completion options at the original paths.
Provider selection, content and completion state compile once in Shared; only presentation is native.

## Portable resources and compatibility

Popup images are the original PNGs embedded as `System.Byte[]` through their existing resx files.
Regenerate the image resource designers after changing the ResXFileRef type. This removes
System.Drawing.Bitmap deserialization, GetHbitmap and gdi32 from the popup pipeline. Avalonia decodes
the bytes into a disposable Bitmap; the WPF compatibility window decodes the same bytes with OnLoad.
Both release the input stream immediately. Keep original manifest resource names when linking into
Shared, including German satellites, so provider/resource classes need no renamed localization keys.

IComponentPopupProvider now produces portable ComponentPopupContent rather than WPF windows.
WpfComponentPopupExtensions retains Show/CreateQuickStartWindow for compatibility source callers;
they need the Provider namespace imported. Existing binary UI extensions implementing the old
window-based interface must be rebuilt/adapted. Native callers use IComponentGuidanceService and
the nearest visible owner through NativeDialogHost. No WPF image or Window crosses that boundary.

Manual Help content has no completion key. Finishing it never changes onboarding state. Automatic
guidance sets completion only after the final action; closing early leaves it incomplete, while forced
help remains available. The shared catalog preserves most-specific target/event provider selection.
Register assistant guidance in that catalog too; its previous direct construction hid this requirement.

## Image interaction and asynchronous sequencing

ZoomableImageView initially fits the image, clamps pointer-anchored zoom to native 400 percent,
supports left/middle-button panning, ignores scrollbar input, and resets on Home, double-click or
step change. Keyboard plus/minus uses the viewport center. Release pointer capture on button release,
source change, capture loss and detachment. Keep image ownership in the popup, not the reusable control.
Navigation uses central LightBlue buttons and original Back/Next/finish semantics. Missing images
reuse EmptyState; step indicators are view-specific.

The prerequisite host must return a Task. Its service awaits both the existing async message question
and the guidance window before draining the next queued failure. An async-void host would return
immediately and allow stacked guidance. Existing per-execution deduplication remains unchanged.

## Windows evidence and remaining gates

Ten assertions in two workflows cover the production Help route, owned image fit, wheel cap,
drag/release, Home, step navigation, manual-state preservation, early dismissal, persisted completion,
automatic suppression and forced reopening. Original WPF/native screenshots from the same browser
guidance were reviewed under `TestResults/native-guidance-final-guidance`.

Five prerequisite unit tests pass, including a delayed first window that must block the next provider.
Affected native regressions pass: component assistant 8, generic properties 90, assistant/history/debug 13.
These are Windows checks. Physical mouse/touchpad variations, external download links and real Linux
desktop behavior remain open. Linux-specific setup descriptions still require the planned `.linux`
resource bases; existing Windows/default descriptions were preserved. PropertyWindow explanation
continuation and the broader runtime/assistant interaction acceptance remain separate next gates.
