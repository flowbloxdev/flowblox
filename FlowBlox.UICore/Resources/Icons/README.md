# Shared action icons

The SVGs in this directory and the owner-specific icon directories are original Pictogrammers Material Design Icons,
downloaded from https://github.com/Templarian/MaterialDesign-SVG/tree/master/svg.
The upstream Pictogrammers license distinguishes icon assets (Apache 2.0) from code (MIT);
see the included upstream `LICENSE.txt` and `LICENSE-APACHE-2.0.txt`.
Keep the original SVG source. `Resources/FlowBloxIcons.axaml` exposes shared semantic DrawingImages
with centrally configurable brushes. Existing Core SVGs are referenced without copying them.

Shared actions and selectors belong here. Window-specific images belong in
`Resources/<WindowName>Icons.axaml` and an owner-specific asset directory when needed.
Do not create empty per-window dictionaries or duplicate shared icons.
