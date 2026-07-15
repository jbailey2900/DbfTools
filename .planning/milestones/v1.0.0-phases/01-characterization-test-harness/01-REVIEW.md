---
phase: 01-characterization-test-harness
reviewed: 2026-07-13T18:00:00Z
depth: standard
files_reviewed: 16
files_reviewed_list:
  - DbfTools/DbfReader.cs
  - DbfToolsTests/DbfToolsTests.csproj
  - DbfToolsTests/sample.cs
  - DbfToolsTests/DbfToolTests.cs
  - DbfToolsTests/Fixtures/DbfFileBuilder.cs
  - DbfToolsTests/Fixtures/KnownGoodBytes.cs
  - DbfToolsTests/DbfFileBuilderTests.cs
  - DbfToolsTests/FieldTypeTests.cs
  - DbfToolsTests/OffsetSensitivityTests.cs
  - DbfToolsTests/DeletedRecordTests.cs
  - DbfToolsTests/DataTableReaderTests.cs
  - DbfToolsTests/DbfFieldReaderTests.cs
  - DbfToolsTests/EdgeCaseTests.cs
  - DbfToolsTests/IntegrationTests.cs
  - DbfToolsTests/KnownDefectsTests.cs
  - .gitignore
findings:
  critical: 0
  warning: 1
  info: 1
  total: 2
status: issues_found
---

# Phase 1: Code Review Report

**Reviewed:** 2026-07-13T18:00:00Z
**Depth:** standard
**Files Reviewed:** 16
**Status:** issues_found

## Summary

Reviewed the single production change (`DbfTools/DbfReader.cs`, Defect A + Defect B fixes) and the
full characterization-test-harness added in phase 1 (13 test files, 2 fixture helpers, csproj,
`.gitignore`).

**Production fix verification (the highest-value focus of this review):** I traced both fixes
byte-by-byte against the DBF spec and cross-referenced them against `DtDbfReader.cs` (the
already-correct DataTable path), then went further and empirically verified them:

- Read the actual git diff for commit `0daae9c` (the only commit touching `DbfReader.cs` in this
  phase) to confirm the change is exactly the two documented fixes and nothing else — no renamed
  symbols, no struct changes, no incidental edits.
- Ran the full non-Integration test suite: 34/34 pass.
- **Mutation-tested the harness itself**: copied `DbfTools`/`DbfToolsTests` to an isolated scratch
  location, re-introduced both Defect A (removed the `'T'` case) and Defect B (removed the
  read-and-discard before `continue`), and re-ran the suite. Result: 7 of 34 tests failed
  immediately and specifically at the fixed assertions (`DefectA_Fixed_*`, `DefectB_Fixed_*`,
  `FieldTypeTests.ReadDbf_AssertsExactFieldValuesPerRecord`,
  `ReadDbf_ToleratesUnmappedColumn_DeclaredPropertiesStillReadCorrectly`). This proves the harness
  is a real regression oracle for both defects, not accidentally-green scaffolding. The scratch copy
  was deleted afterward; no repository files were modified.

Conclusion: both switch arms (`'T'` case, unmapped-column `continue` branch) consume exactly the
right number of bytes in every code path — including when the property is null, non-`DateTime`, or
otherwise a type mismatch — and the two reader implementations (`DbfReader.cs` /
`DtDbfReader.cs`) now agree on `'T'` decoding. No correctness defect was found in the two fixes
themselves.

The one substantive finding below is in the **test fixture builder**, not production code: it can
silently emit corrupted/coerced bytes for malformed builder input instead of failing loudly, which
is a risk to the trustworthiness of every fixture built on top of it (the exact class of problem
this phase exists to prevent in the parser). A second, informational finding notes a pre-existing,
out-of-diff locale-sensitivity risk in `DbfReader.cs`'s numeric parsing, included for completeness
since the file was submitted for review, but explicitly not attributable to this phase's changes.

Per the task's explicit deferral list, I did **not** re-report: `DtDbfReader.cs`'s non-exhaustive
`'N'` inference throwing `ArgumentException`, mapped-property-with-unsupported-type-byte ('M')
still consuming zero bytes, or `ReadDbf<T>()`'s top-level exception swallowing. All three are
already pinned by `KnownDefectsTests.cs`/`EdgeCaseTests.cs` and tracked for Phase 2.

## Warnings

### WR-01: DbfFileBuilder silently truncates or coerces malformed fixture input instead of failing fast

**File:** `DbfToolsTests/Fixtures/DbfFileBuilder.cs:275-285` (helpers), used at lines 216, 219, 229

**Issue:** `PadLeftAscii`/`PadRightAscii` silently truncate a value that doesn't fit the declared
field width instead of throwing:

```csharp
private static byte[] PadLeftAscii(string value, int width)
{
    string padded = value.Length >= width ? value.Substring(value.Length - width) : value.PadLeft(width);
    return Encoding.ASCII.GetBytes(padded);
}

private static byte[] PadRightAscii(string value, int width)
{
    string padded = value.Length >= width ? value.Substring(0, width) : value.PadRight(width);
    return Encoding.ASCII.GetBytes(padded);
}
```

If a future test author writes `.WithField("AMOUNT", 'N', 6, 2)` and supplies `12345.67m`
(9 formatted characters), `PadLeftAscii` silently keeps only the rightmost 6 characters
(`"345.67"` truncated from `"12345.67"`, i.e. `"345.67"` → wrong value, no digit-count mismatch
signal at all) rather than throwing. The same applies to `PadRightAscii` for oversized `'C'`
strings. Separately, `EncodeField`'s `'L'` case (line 229) silently coerces any non-`bool` value
(e.g. a stray string `"Y"`) to `false` with no error:

```csharp
bool flag = value is bool boolValue && boolValue;
```

...and `WithRecord`'s value-to-field mapping (`Build()`, line 137) silently treats a
missing/shorter `values` array entry as "use default" (`0`/`""`/`false`) rather than flagging a
field-count mismatch.

This class exists specifically to be a trustworthy, independently-verified emitter of DBF bytes
(D-03's whole point, per the file's own header comment). A silent truncation or type coercion here
would corrupt exactly the kind of fixture the harness depends on to detect misalignment — and it
would do so without any test failure pointing at the real cause, undermining confidence in every
future test built on this class. No currently-committed test trips this (all current field widths
were verified to exactly fit their formatted values), but nothing prevents a future test from
tripping it silently.

**Fix:** Throw (e.g. `ArgumentException`) when a formatted value's length exceeds the declared
field width, and when a non-`bool` value is supplied for an `'L'` field, and when
`values.Length != _fields.Count` in `WithRecord`, rather than silently defaulting/truncating:

```csharp
private static byte[] PadLeftAscii(string value, int width)
{
    if (value.Length > width)
    {
        throw new ArgumentException($"Formatted value '{value}' ({value.Length} chars) exceeds field width {width}.");
    }
    return Encoding.ASCII.GetBytes(value.PadLeft(width));
}
```

## Info

### IN-01: Locale-sensitive numeric parsing in DbfReader.cs (pre-existing, out of this phase's diff)

**File:** `DbfTools/DbfReader.cs:92` (`decimal.Parse(number)`) and `DbfTools/DbfReader.cs:170`
(`double.TryParse(floatStr, out double floatValue)`)

**Issue:** Neither call specifies `CultureInfo.InvariantCulture`. DBF `'N'`/`'F'` field bytes are
always ASCII with `.` as the decimal separator per the format spec, but `decimal.Parse`/
`double.TryParse` without an explicit culture use `CultureInfo.CurrentCulture`. On a machine whose
current culture uses `,` as the decimal separator, `decimal.Parse("1234.56")` throws
`FormatException` (swallowed by the outer catch, silently truncating the whole read — the same
class of silent data loss already pinned for `int.Parse` overflow in
`EdgeCaseTests.BoundaryNumerics_...`), and `double.TryParse` would instead silently return `false`
and default the field to `0.0` with no error at all. `DtDbfReader.cs:113` has the identical
pattern.

This line was not touched by this phase's diff (confirmed via `git show 0daae9c`) and is not one
of the three defects the task listed as deferred to Phase 2, so it is not scored against phase 1's
deliverable — flagging for completeness since `DbfReader.cs` is a file in review scope and Phase 2
("API Hardening") is the natural place to fix it alongside the other numeric-parsing hardening
already planned there.

**Fix:** `decimal.Parse(number, CultureInfo.InvariantCulture)` and
`double.TryParse(floatStr, NumberStyles.Number, CultureInfo.InvariantCulture, out double floatValue)`.

---

_Reviewed: 2026-07-13T18:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
