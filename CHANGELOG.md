# Changelog

All notable changes to `DbfTools` are documented in this file.

The format is loosely based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project uses [Semantic Versioning](https://semver.org/).

## [1.1.0] - 2026-08-07

### Fixed

This is a correction, not a regression: the fix reads a byte value correctly for the first
time. If you compare `1.0.0` and `1.1.0` output for a table containing non-ASCII `'C'` field
bytes, the values WILL differ — that is the fix working, not new data corruption.

#### 'C' (character) fields decoded as ASCII

`'C'` fields were decoded with `Encoding.ASCII`, which substitutes `?` for every one of the
128 byte values above `0x7F` — silently, with no exception, no warning and no diagnostic. The
original byte is not recoverable from the returned string once that substitution has happened.

Found in NCR Aloha v15.1 grind exports, the `LONGNAME` `C(25)` column of `ITM.DBF`, carrying
bytes `0x91` and `0xA0`.

**On-disk bytes decode to:**

- `1.0.0` (old, wrong): `Mac ?n Cheese?Catering`
- `1.1.0` (fixed): `Mac 'n Cheese Catering`

`0x91` is the left single quotation mark (U+2018); `0xA0` is the no-break space (U+00A0). Both
previously came back as `?`.

ASCII and cp1252 decode identically for every byte in `0x00`–`0x7F`, so decoding a pure-ASCII
`'C'` value produces the same characters under `1.1.0` as under `1.0.0`. The set of decoded
values that change is exactly the set that was already wrong. (Padding removal is a separate
step from decoding and also narrowed in this release — see below.)

**Re-examine anything stored, exported or reported that derives from `'C'` fields containing
non-ASCII bytes** — this release changes what those values decode to.

#### Padding removal narrowed from Unicode whitespace to ASCII space only

Padding removal on `'C'` fields (`ReadDbf<T>()` only — see [Not changed](#not-changed-1) below
for the reader split, which did not change) narrowed from stripping any Unicode whitespace to
stripping ASCII space (`0x20`) alone. Codepage decoding made the wider predicate destructive:
cp1252 `0xA0` and cp437 / cp850 `0xFF` all decode to U+00A0 NO-BREAK SPACE, which the old,
no-argument `Trim()` silently deleted from the edge of genuine content. Under `Encoding.ASCII`
those same bytes decoded to `?`, which is not whitespace, so this was unreachable before
codepage decoding landed.

**Consequence for pure-ASCII content:** a `'C'` value whose content begins or ends with TAB, LF,
VT, FF or CR (`0x09`–`0x0D`) is no longer stripped of that character. Every other byte in
`0x00`–`0x7F` is unaffected. This is the one pure-ASCII behaviour change in `1.1.0` — the decoding
identity claim above covers *values*, not *trimming*.

### Added

- `DbfReader.ReadDbf<T>(string, Encoding)` — the generic-mapping overload; decodes `'C'` fields
  with the `Encoding` you pass instead of resolving one from the file's header.
- `DbfReader.ReadDataTable(string, Encoding)` — the `DataTable` overload; same behavior.
- Three built-in codepage statics in namespace `DbfTools`: `DbfEncodings.Cp1252`,
  `DbfEncodings.Cp437`, `DbfEncodings.Cp850`. All three require no provider registration and no
  package reference on either .NET Framework 4.8 or modern .NET. The package still has zero
  dependencies.

### Compatibility

The one-argument signatures `ReadDbf<T>(string)` and `ReadDataTable(string)` are physically
unchanged. The new `Encoding` parameter arrived as a separate **overload**, never as an
optional parameter on the existing signature — C# bakes optional-argument defaults into the
*call site*, so an already-compiled `1.0.0` consumer would fail at runtime with
`MissingMethodException` if the one-argument signature had been replaced by a
one-with-a-default. Source-compatible is not binary-compatible. CI proves the distinction by
substituting the new library into an already-compiled `1.0.0` consumer and re-running it.

`AssemblyVersion` stays `1.0.0.0` — unchanged. `FileVersion` moves `1.0.0.0` → `1.1.0.0`, and
the package/informational version moves `1.0.0` → `1.1.0`. MinVer sets `AssemblyVersion` to
`{Major}.0.0.0` by design, specifically to avoid binding-redirect churn on minor releases.

This needs no action on .NET Framework: DbfTools is not strong-named, and the CLR does not
version-check unsigned assemblies, so no binding redirect is required — the unchanged
`AssemblyVersion` makes that argument stronger still, since the assembly identity a compiled
consumer binds to has not moved.

### Not changed

- `'N'`, `'D'`, `'F'` fields and the internal statistics reader still decode as ASCII — every
  legal byte in those types is ASCII by definition, so there is nothing to fix.
- Which reader trims padded `'C'` fields is unchanged: `ReadDbf<T>()` trims and
  `ReadDataTable()` does not. *What* padding removal strips DID change in this release — see
  [Padding removal narrowed from Unicode whitespace to ASCII space only](#fixed) above.
- Only cp1252, cp437 and cp850 are built in. A file naming any other codepage still decodes as
  cp1252 — pass your own `Encoding` to the two-argument overload if that is wrong for your data.

## [1.0.0] - 2026-07-16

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
