# Image pipe blocks

The **Images** category contains three independent operations. Each derives from
`BasePipeFlowBlock`, accepts one byte array `InputField` and emits one byte array
`ResultField`. The runtime stores binary field values as Base64, as with file and
download blocks; users pass the binary fields directly, without manual encoding.
SkiaSharp provides platform-independent decoding, rendering and encoding.

## Operations

- **Convert image** detects the source format from its contents. No file name,
  extension or MIME declaration is required. Raster dimensions remain unchanged.
  SVGs are rasterized directly at the optional SVG width/height, preserving their
  aspect ratio. Zero means the natural dimension or the derived missing side;
  two nonzero dimensions define a bounding box. Optional `#RRGGBB` color overrides
  the SVG colors while retaining transparency. Standalone SVGs are supported;
  external references, CSS imports and DTDs are rejected.
- **Resize image** accepts width/height in pixels. With **Keep aspect ratio**,
  the result fits inside both bounds without padding or cropping. A missing side
  is derived even when this option is disabled. Two explicit dimensions with the
  option disabled stretch the image. When both dimensions are zero,
  **Scale (%)** applies instead (50 halves both sides). **Bicubic (Mitchell)** is
  the default for smooth scaling; bilinear and nearest neighbor are available for
  speed and pixel graphics respectively. Interpolation does not reconstruct
  missing details. To enlarge an SVG, rasterize it at the final size in Convert.
- **Crop image** extracts the requested pixel rectangle relative to one of nine
  anchors, defaulting to the center. It does not scale or pad. A crop larger than
  the source produces a scoped error and an empty result. Resize first when
  enlargement is required.

All three blocks can decode SVG as well as raster input. Resize/Crop rasterize
SVG at its natural size first. Use Convert for explicit SVG color and raster size.

## Output formats and defaults

| Format | Transparency | Quality |
| --- | --- | --- |
| PNG (default) | Preserved | Lossless; quality setting ignored |
| JPEG | Flattened on background color | 0-100, default 90; always lossy |
| WebP | Preserved | 0-100, default 90 |
| BMP | Flattened on background color | Uncompressed 24-bit BGR; quality ignored |

`ImageOutputFormat` deliberately lists supported encoders rather than arbitrary
MIME types. BMP uses a portable BITMAPINFOHEADER encoder with padded, bottom-up
rows. Background colors use opaque `#RRGGBB`, default white. PNG is recommended
between chained processing steps to avoid repeated lossy encoding; choose the
delivery format at the final block. No image bytes are cached globally.

EXIF orientation is applied before processing. Output is a single frame;
animation and source metadata (including EXIF and color profiles) are not copied.
These are general-purpose image blocks, not an animation or color-management
pipeline. Limits are 16384 pixels per side and 40 megapixels per decoded/result
image, checked before allocating pixel surfaces. Scalar settings resolve normal
FlowBlox field references without overwriting configured literals.

Configuration uses standard DataAnnotations, including byte-array field checks.
Invalid image data, unsupported encodings and invalid image operations create
operation-specific notifications and complete through `GenerateResult` with an
empty result, preserving the normal pipe contract.

## Verification

```powershell
dotnet test FlowBloxTest/FlowBloxTest.csproj --no-restore --filter FullyQualifiedName~ImageFlowBlockTests
```

Tests cover binary pipe chaining, output encodings and BMP row layout, alpha
flattening/preservation, SVG view boxes/color/gradients, external resource
rejection, all EXIF orientations, resizing geometry and sampling, crop anchors,
selected scalar fields and scoped failure completion.
