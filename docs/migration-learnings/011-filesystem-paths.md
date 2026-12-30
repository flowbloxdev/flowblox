# 011 - Configured filesystem paths

Date: 2026-12-03
Status: Central normalization and targeted Windows regressions verified; real Linux execution remains open

## Decision and implementation

Accept both slash conventions in configured filesystem paths. IOUtil.NormalizeDirectorySeparators
returns native separators without making relative values absolute. Path.Combine does not convert
embedded backslashes on Linux. Normalize configured relative parts before combining them.
Absolute roots remain local to the OS; do not introduce drive or mount mapping.

The original helper replaced only Path.AltDirectorySeparatorChar. On Linux this is also `/`,
so Windows backslashes survived. Explicit opposite-separator replacement fixes this centrally.
NormalizePath now preserves filesystem roots when trimming an ending separator. Strict
IOUtil.GetFullPath overloads retain the BCL's exceptions, unlike the forgiving NormalizePath.

Typed Resolve normalizes string properties with FL or DI selection flags after placeholder
resolution. FLD alone is not a path marker. Stored properties and field values remain intact;
text, regex and shell commands must not be rewritten. Web browser upload normalizes its path
at the upload boundary because its input property also supports ordinary text and URLs.

The active-code audit also covered project roots/load/save, path options, Runner templates
and JSON files, launcher/artifact paths, local AI model folders, assistant project/file tools,
CLI and service full-path consumers. Use Path.Combine instead of literal path concatenation.
Canonical Input File keys retain forward slashes; materialized targets use native paths.
Fresh Linux option defaults use platform folders; existing Windows absolute values are not mapped.

## Evidence and limits

The focused unit run passes 82 tests across path normalization, field resolution, options,
project artifacts, Input Files, Runner and Local AI setup. Tests cover both separator conventions,
post-placeholder normalization, unchanged non-path values and real Runner file write/read with
mixed relative separators while JSON content remains unchanged. Log: TestResults/path-normalization-tests.log.
Both Core target frameworks and the native/compatibility desktop host build successfully.

These are Windows tests; parameterized Linux separators are not proof of Linux filesystem,
case-sensitivity, scheduler or desktop behavior. Continue platform acceptance on real Linux.

## Related decisions

- Input Files and Shell Execute will have fixed manually maintained Windows/Linux command entries.
  No automatic translation, platform dropdown or interpreter management. This model migration is still open.
- Setup guidance stays deferred. Keep existing neutral/de resources and add `.linux.resx` and
  `.linux.de.resx` bases only where needed, selected centrally with fallback. OS is not a culture.
