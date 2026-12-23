# Output sorting

`BaseResultFlowBlock.OutputSorting` maintains one row per own output field. Rows synchronize when fields are added,
replaced or removed; existing priorities/directions survive. A new row defaults to `None`, preserving the supplied order.
Move rows to choose primary and secondary keys; enable `Ascending` or `Descending` as needed.

Modifiers and field conditions run first, then duplicate filtering, then sorting, then output selection (`First`, `Last`,
or `Range`, including `StartIndex`, `EndIndex`, `Length` and `StartValue`), before dataset flushing. Ascending plus `First` therefore
selects the smallest remaining value, even when the source results are unordered. Range indexes refer to the sorted,
deduplicated result. Sorting is stable for equal keys and uses each field's `TypeElement` configuration, including date
formats and decimal/group separators. Without enabled sorting, prepared datasets keep their source order before selection.
Nulls sort before values ascending and after values descending; strings use ordinal comparison and byte arrays compare
lexicographically. Current field values are not overwritten while sorting. Field-bound `FieldElement.Value` is unchanged.

For a bounded range, set `Length` to the maximum number of records and optionally set the zero-based `StartIndex`.
For example, `Length=12` without a start index returns up to the first twelve records in order, even when fewer exist.
An explicit `EndIndex` is inclusive and must exist. Use either `Length` or `EndIndex`.

Sorting-field associations follow the same informational deletion-review treatment as input-behavior associations.
The AI Assistant edits existing rows through ordinary indexed paths such as `/OutputSorting/0/Direction` after locating
the field in the component snapshot. No special update path or manual association creation is needed.

IMAP uses the general output sorting instead of `NewestFirst`, without a legacy import path. New IMAP blocks have no
enabled sorting by default. `MaxResults` limits the retrieved messages; general sorting orders that returned set.
The optional `ExcludeQuotedHistory` uses heuristics for common English/German reply formats. Original content is available
through the `OriginalMessage` result destination; unusual formats can remain and quotations can contain relevant content.
