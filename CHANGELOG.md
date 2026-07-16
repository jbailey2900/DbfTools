# Changelog

All notable changes to `DbfTools` are documented in this file.

The format is loosely based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project uses [Semantic Versioning](https://semver.org/).

## [1.0.0]

### Corrected

Two silent-misread defects were found in the pre-1.0.0 reader (`DbfToolsNet`, the
predecessor to this library) while building a synthetic byte-level regression suite.
Neither was a design choice — both are confirmed defects, fixed here and pinned as
permanent regression guards (`DbfToolsTests/KnownDefectsTests.cs`). Fixing them is a
**correction**, not a regression: the fix reads a DBF table's actual bytes for the
first time. If you compare old vs. new output for a table affected by either defect,
the values WILL differ — that is the fix working, not new data corruption.

#### Defect A: `'T'` (timestamp) fields consumed zero bytes

The old reader's field-type switch had **no `case 'T'` at all**. A timestamp column
fell through every case, so it consumed **zero bytes** from the record buffer — and
every field declared AFTER it in the record then read misaligned garbage, because the
read cursor never advanced past the timestamp's actual 8 bytes.

```csharp
// OLD: the switch has cases for 'N', 'C', 'D', 'F', 'L' -- no 'T' case and no default
// arm. A 'T' column's bytes are never read by this switch at all; the BinaryReader's
// position simply does not move for that field.
switch (field.fieldType)
{
    case 'N': /* ... */ break;
    case 'C': /* ... */ break;
    case 'D': /* ... */ break;
    case 'F': /* ... */ break;
    case 'L': /* ... */ break;
    // no case 'T' -- falls through the switch entirely, consuming 0 bytes.
}
```

```csharp
// NEW: 'T' reads exactly 8 bytes (two 4-byte integers -- Julian day count, then
// milliseconds since midnight) and converts via the shared timestamp helper,
// unconditionally advancing the cursor the full 8 bytes regardless of whether the
// mapped property type can use the converted value.
case 'T': // Timestamp, 8 bytes - two integers, first for date, second for time
    long lDate = recReader.ReadInt32();
    var lTime = recReader.ReadInt32() * 10000L;
    if (propertyType == typeof(DateTime))
    {
        DateTime? tsValue = julianTimestampToDateTime(lDate, lTime);
        if (tsValue.HasValue) property.SetValue(record, tsValue.Value, null);
    }
    break;
```

**Concretely** (`KnownDefectsTests.DefectA_Fixed_TimestampFieldParsesCorrectly_CodeFieldNoLongerMisaligned`):
a table with `TSTAMP` (`'T'`, 8 bytes) followed by `CODE` (`'C'`, 4 bytes) containing
`"WXYZ"`. **Old behavior:** `CODE` read `TSTAMP`'s own raw 8 bytes instead of `"WXYZ"`,
because the cursor never moved past `TSTAMP`. **New behavior:** `CODE` correctly reads
`"WXYZ"`, and `TSTAMP` itself now parses to its real `DateTime` value instead of being
silently dropped.

Any model with a `'T'`-typed column — and every column declared AFTER it in that same
table — was silently reading wrong values under the old reader. Those values are now
CORRECT. This will look like a data change to anyone diffing old vs. new output, even
though the underlying table itself never changed.

#### Defect B: unmapped-column cursor desync

The old reader's unmapped-column branch (a DBF column with no matching property on the
target model) was a bare `continue;` with **no byte read at all**. If a model class
does not declare a property for some column, the old code never advanced the read
cursor past that column's bytes — so every subsequent (mapped) column in the record
read shifted, misaligned data.

```csharp
// OLD:
PropertyInfo property = typeof(T).GetProperty(field.fieldName,
    BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
if (property == null)
{
    continue;   // no read -- the column's bytes are never consumed; cursor stays put
}
```

```csharp
// NEW: the unmapped-column branch now reads and discards exactly field.fieldLen
// bytes before continuing, so the cursor stays aligned for every field that follows.
PropertyInfo? property = typeof(T).GetProperty(field.fieldName,
    BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
if (property == null)
{
    // No matching property on T -- read and discard this column's bytes so the
    // record cursor stays aligned for every field that follows (Defect B fix).
    recReader.ReadBytes(field.fieldLen);
    continue;
}
```

**Concretely** (`KnownDefectsTests.DefectB_Fixed_UnmappedColumn_*`): a table with
`ALPHA`, `ORPHAN` (unmapped — no property on the model), `OMEGA`, all `'C'` fields.
**Old behavior:** `OMEGA` read `ORPHAN`'s bytes instead of its own. **New behavior:**
`OMEGA` correctly reads its own value. The desync is proven to track `ORPHAN`'s exact
`fieldLen` (a 3-byte vs. 6-byte unmapped column produces a proportionally different,
not fixed, misread) — ruling out an off-by-one coincidence and confirming the fix
consumes exactly `field.fieldLen` bytes, no more, no less.

This is the sharpest, most consumer-visible correctness fix in this release: *any*
column that a model class does not explicitly declare a property for was silently
corrupting **every column that comes after it** in the record. This is not a
hypothetical edge case — it is the default outcome for any model that maps only a
SUBSET of a real table's columns, which is the normal, expected usage pattern (a model
rarely declares a property for every single column in a real table). Consumers were
silently reading MISALIGNED GARBAGE in that case before this fix. Output will differ
from pre-1.0.0 output even though the source table is unchanged — **this is a
correction, not a regression.** If your numbers change after upgrading for a table with
an undeclared column, that is this fix working correctly, not new data corruption.

### Fixed

- Malformed input now throws `DbfFormatException` (carrying a `DbfFormatReason` and the
  byte `Offset` of the defect) instead of being silently swallowed and returned as an
  empty or partial collection.
- Numeric and date parsing is pinned to `CultureInfo.InvariantCulture` — the previous
  culture-sensitive parsing could silently corrupt values on non-invariant locales.
- `DtDbfReader`'s non-exhaustive type-inference switch and an unsupported-type-byte
  code path that left residual state are now handled exhaustively, throwing on any
  genuinely unsupported field type rather than continuing with bad state.

### Changed

- Consolidated to a single `netstandard2.0` library (package id and namespace
  `DbfTools`), consumable from both .NET Framework 4.8 and modern .NET. The former
  `DbfToolsNet` (net48-only) and `DbfTools` (modern-only) copies have been merged.
- Replaced untyped `ArrayList` with `List<FieldDescriptor>` throughout.
- Removed .NET Reactor obfuscation entirely — obfuscation is incompatible with this
  library's reflection-by-name column mapping and made the build unreproducible.
