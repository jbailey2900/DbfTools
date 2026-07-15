---
phase: 02-api-hardening
reviewed: 2026-07-13T00:00:00Z
depth: standard
files_reviewed: 22
files_reviewed_list:
  - Dbf2ClassGenerator/Common.cs
  - DbfToCsv/DbfToCsv.csproj
  - DbfToCsv/Options.cs
  - DbfToCsv/Program.cs
  - DbfTools/AssemblyInfo.cs
  - DbfTools/DbfFieldReader.cs
  - DbfTools/DbfFormatException.cs
  - DbfTools/DbfReader.cs
  - DbfTools/DbfTools.csproj
  - DbfTools/DtDbfReader.cs
  - DbfTools/Structs/DbfHeader.cs
  - DbfTools/Structs/FieldDescriptor.cs
  - DbfToolsTests/DataTableReaderTests.cs
  - DbfToolsTests/DbfFieldReaderTests.cs
  - DbfToolsTests/DbfFileBuilderTests.cs
  - DbfToolsTests/DbfFormatExceptionTests.cs
  - DbfToolsTests/DeletedRecordTests.cs
  - DbfToolsTests/EdgeCaseTests.cs
  - DbfToolsTests/FieldTypeTests.cs
  - DbfToolsTests/IntegrationTests.cs
  - DbfToolsTests/KnownDefectsTests.cs
  - DbfToolsTests/OffsetSensitivityTests.cs
findings:
  critical: 4
  warning: 14
  info: 6
  total: 24
status: issues_found
---

# Phase 2: Code Review Report

**Reviewed:** 2026-07-13
**Depth:** standard
**Files Reviewed:** 22
**Status:** issues_found

## Summary

The phase's headline claims hold up under inspection: the `GCHandle` pin/free pairs are correctly
`try`/`finally`-scoped in all three readers (no pin leak, even if `Marshal.PtrToStructure` throws), the
`FileStream` is `using`-scoped, the descriptor terminator scan is now EOF-terminating rather than
infinite, the header/descriptor/record short-read bounds checks are correct and correctly scoped
*inside* the `numRecords`-gated loop (so a valid zero-record file still returns empty), and
`ArrayList` → `List<FieldDescriptor>` is a clean swap. Struct layouts still marshal to exactly 32 bytes
each and were not touched. Nothing in the library uses an API unavailable on netstandard2.0
(`Marshal.SizeOf<T>`, `Marshal.PtrToStructure<T>`, `DataTable`, `using var`, switch expressions all
target-fine) — the future netstandard2.0 retarget is not blocked by anything added here.

The problems are elsewhere, and they are the same class of problem the phase set out to eliminate.

**The exception contract is not airtight.** The XML docs on both public entry points promise exactly
two outcomes for a file that opens: success, or `DbfFormatException`. I found at least four distinct
ways to get a *different*, undocumented exception out of them — one of which (`ArgumentOutOfRangeException`
from `julianToDateTime`) fires on an **all-zero `'T'` field**, i.e. an unset timestamp, which is not
corruption at all but ordinary real-world DBF data. Another (`EndOfStreamException`) is an `IOException`
subclass, which directly defeats the design rationale written into `DbfFormatException`'s own remarks
("a caller's `catch (IOException)` will not accidentally swallow a format defect").

**The bounds checks stop one layer too early.** The header is validated and the record *buffer* is
length-checked, but nothing validates the field descriptors against the header: `sum(fieldLen) + 1` is
never compared to `header.recordLen`, and `header.headerLen` is never cross-checked against the
descriptor block the parser just read. Reads *inside* the record buffer are then completely unguarded
(`ReadByte`, `ReadInt32`, `ReadChar` all throw raw `EndOfStreamException` past the end of a short
buffer). D-07 explicitly scoped per-field bounds-checking out — that is a defensible call — but the
*cheap* whole-record cross-check that would make per-field checks unnecessary was not done either, and
the exception contract is what pays for it.

**A cross-module regression shipped with the new throwing `default:` arm.** `Dbf2ClassGenerator` still
emits `public object Foo { get; set; }` for any field type it does not map (including `'T'`, which the
reader *does* support). A generated class for a table with a Memo column now declares a property for
that column, which means `DbfReader.ReadDbf<T>()` takes the *new* throwing `default:` arm and refuses
to read it. The generator's output and the reader's contract are no longer compatible.

**Culture-sensitive numeric parsing** (`decimal.Parse` / `int.Parse` / `double.Parse` with no
`IFormatProvider`) silently mis-parses on any non-invariant locale. This is pre-existing, but the phase
touched these exact lines (the D-11 fix) and this is the hardening phase for a library that is about to
ship as a NuGet package to machines the author does not control.

---

## Critical Issues

### CR-01: An all-zero `'T'` (timestamp) field crashes both readers with an unwrapped `ArgumentOutOfRangeException`

**File:** `DbfTools/DtDbfReader.cs:276-290` (`julianToDateTime`), reached from `DbfTools/DtDbfReader.cs:227-229` and `DbfTools/DbfReader.cs:287-289`

**Issue:** `julianToDateTime` performs unchecked Julian-day math and hands the result straight to
`new DateTime(y, m, d)` with no range guard. I evaluated the algorithm directly:

| `lDate` | computed (y, m, d) |
|---|---|
| `0` | `(-4713, 11, 24)` → **throws** |
| `-1` | `(-4713, 11, 23)` → **throws** |
| `2147483647` | `(5874898, 6, 3)` → **throws** (beyond `DateTime.MaxValue`) |

A `'T'` column that has never been written is 8 zero bytes. That is not corruption — it is how a null
timestamp looks on disk, and it is exactly what a real Aloha table will contain. Reading it throws
`ArgumentOutOfRangeException` (or `OverflowException` from `Convert.ToInt32(j)` for large garbage),
neither of which is `DbfFormatException`, neither of which is documented, and neither of which a
caller who followed the XML docs will be catching. Every `'T'` test in the suite uses a builder-written
non-zero timestamp, so nothing covers this.

Worse in the generic reader: `DbfReader.cs:287-289` computes `tsValue` **unconditionally**, before the
`propertyType == typeof(DateTime)` check. So a zero-valued `'T'` column crashes even when the caller's
model maps it to a `string` (or maps it to nothing at all — no, that path returns early — but any
declared property of any type triggers it).

**Fix:** Make the conversion total, and only compute it when it will be used.

```csharp
// DtDbfReader.cs -- returns null instead of throwing for out-of-range / unset timestamps.
private static DateTime? julianToDateTime(long lJDN)
{
    // 0 == unset timestamp field (8 zero bytes). Not corruption; not a DateTime.
    if (lJDN <= 0) return null;

    double p = Convert.ToDouble(lJDN);
    // ... existing math ...
    double j = 100 * (n - 49) + i + s4;

    if (j < 1 || j > 9999 || m < 1 || m > 12 || d < 1 || d > 31) return null;
    return new DateTime(Convert.ToInt32(j), Convert.ToInt32(m), Convert.ToInt32(d));
}

// DtDbfReader.cs 'T' arm:
long lDate = recReader.ReadInt32();
long lTime = recReader.ReadInt32() * 10000L;
DateTime? ts = julianToDateTime(lDate);
row[fieldIndex] = ts.HasValue ? (object)ts.Value.AddTicks(lTime) : DBNull.Value;  // matches 'D' arm's DBNull convention

// DbfReader.cs 'T' arm -- read the 8 bytes unconditionally (cursor alignment), convert lazily:
long lDate = recReader.ReadInt32();
long lTime = recReader.ReadInt32() * 10000L;
if (property.PropertyType == typeof(DateTime))
{
    DateTime? ts = julianToDateTime(lDate);
    if (ts.HasValue) property.SetValue(record, ts.Value.AddTicks(lTime), null);
    // else: leave at default(DateTime), mirroring the 'D' arm's invalid-date behavior
}
```

Add a regression fixture: a `'T'` column whose 8 bytes are all `0x00`, asserted on both readers.

---

### CR-02: Undocumented `EndOfStreamException` (an `IOException`) escapes both public readers on a malformed file

**File:** `DbfTools/DbfReader.cs:151,272,287-288` and `DbfTools/DtDbfReader.cs:168,227-228,233` (also `DbfTools/DbfFieldReader.cs:119`)

**Issue:** The record buffer is sized from `header.recordLen`. The field descriptors' own lengths are
never validated against it — `sum(fieldLen) + 1 == recordLen` is never checked anywhere. When the
descriptors claim more bytes than the record buffer holds, the fixed-size reads inside the buffer run
off the end:

- `recReader.ReadChar()` (delete flag) — `EndOfStreamException` when `recordLen == 0`… well, guarded; but past the end in general
- `recReader.ReadByte()` (`'L'`) — `EndOfStreamException`
- `recReader.ReadInt32()` (`'T'`) — `EndOfStreamException`

(`ReadBytes` degrades silently to a short array, so `'N'`/`'C'`/`'D'`/`'F'` merely produce garbage — see
WR-05 — but `'L'` and `'T'` hard-throw.)

`EndOfStreamException` derives from `IOException`. `DbfFormatException`'s own `<remarks>` states, as its
design justification, that it deliberately does *not* derive from `IOException` "so a caller's
`catch (IOException)` will not accidentally swallow a format defect." That guarantee is void: a format
defect *does* surface as an `IOException` on this path. `OffsetSensitivityTests` corrupts `fieldLen`
*downward* (6→5), which shrinks the total and never triggers this; corrupting it *upward* would.

**Fix:** Add the descriptor-vs-header cross-check once, immediately after the descriptor loop, in all
three readers (or better, in the shared helper CR/WR-13 proposes):

```csharp
// After the descriptor loop, before seeking past the header.
long declaredFieldBytes = 1; // delete flag
foreach (FieldDescriptor f in fields)
{
    declaredFieldBytes += f.fieldType switch
    {
        'D' => 8,   // 'D'/'T'/'L' are read at FIXED widths by the parsers below,
        'T' => 8,   // NOT at f.fieldLen -- the check must model what the reader
        'L' => 1,   // actually consumes, or it will not prevent the overrun.
        _   => f.fieldLen
    };
}

if (declaredFieldBytes > header.recordLen)
{
    throw new DbfFormatException(DbfFormatReason.InvalidRecordLength, descriptorBlockStart,
        $"Field descriptors declare {declaredFieldBytes} bytes per record but the header declares a record length of {header.recordLen}.");
}
```

This makes every in-buffer read provably in-bounds and restores the documented contract without
per-field bounds checks (D-07 stays honored).

---

### CR-03: Culture-sensitive numeric parsing silently corrupts values on a non-invariant locale

**File:** `DbfTools/DbfReader.cs:174-209,231-232,258,318` · `DbfTools/DtDbfReader.cs:183-195,210-214,246-248` · `DbfTools/DbfFieldReader.cs:130-135,169`

**Issue:** Every numeric parse in the library uses the **current culture**: `decimal.TryParse(input, out _)`,
`decimal.Parse(number)`, `int.Parse(number)`, `long.Parse(number)`, `double.TryParse(floatStr, out _)`,
`Int32.Parse(year)`, `double.Parse(number)`.

DBF numeric fields are ASCII with a `.` decimal separator — that is fixed by the file format, not by
the reader's machine. On a machine whose current culture uses `,` as the decimal separator (de-DE,
fr-FR, and most of the EU), `NumberStyles.Number` treats `.` as a **group separator**:

- `decimal.TryParse("1234.56")` → `true` (the gate passes)
- `decimal.Parse("1234.56")` → **`123456`**

A currency value is silently multiplied by 100. No exception, no warning, wrong answer. The
`IsNumber` gate does not catch it *because the gate has the same bug*. This is not theoretical for a
package about to be published to GitHub Packages and restored on arbitrary machines and CI runners.

Note the test suite is already invariant-pinned (`FieldTypeTests.cs:136` explicitly passes
`CultureInfo.InvariantCulture` to its *expected*-value parse) — so the tests would keep passing on a
de-DE machine while the parser returned garbage.

**Fix:** Force `CultureInfo.InvariantCulture` on every parse in the library. The file format is
invariant; the parse must be too.

```csharp
private static bool IsNumber(string input) =>
    decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out _);

// and at every call site:
decimal.Parse(number, CultureInfo.InvariantCulture)
int.Parse(number, CultureInfo.InvariantCulture)
long.Parse(number, CultureInfo.InvariantCulture)
double.TryParse(floatStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double floatValue)
int.Parse(year, CultureInfo.InvariantCulture)
```

Consider adding a test that sets `CultureInfo.CurrentCulture = new CultureInfo("de-DE")` for its
duration and asserts `1234.56m` still round-trips — that is the only way this stays fixed.

---

### CR-04: `Dbf2ClassGenerator` now emits classes that `DbfReader.ReadDbf<T>()` refuses to read

**File:** `Dbf2ClassGenerator/Common.cs:27-52` (interacting with the new `default:` arm at `DbfTools/DbfReader.cs:298-306`)

**Issue:** `MapDbTypeToCSharpType` has no `'T'` case and its `default:` returns `"object"`. So for any
column the generator does not recognize, it emits a **declared property**:

```csharp
public object Memofield { get; set; }
```

Plan 02-04 added a throwing `default:` arm to `DbfReader.cs` that fires precisely when a column has an
undecodable type byte **and a property is declared for it** (`DbfReader.cs:299-303` says so explicitly:
"This arm is reached only when a property is declared"). The generator declares one. Result: run
`Dbf2ClassGenerator` against an Aloha table containing a Memo (`'M'`) column, feed the generated class
back to `DbfReader.ReadDbf<T>()`, and it throws `DbfFormatException(UnsupportedFieldType)`. Before this
phase it silently misaligned (bad); now it hard-fails (also bad, and a *new* break of the
generate→read round-trip, which is the generator's entire reason to exist).

`'T'` is a second, softer instance: the reader fully supports `'T'`, but the generator maps it to
`object` (falling into `default:`), so the generated property never receives a value —
`DbfReader.cs:291` only assigns when `PropertyType == typeof(DateTime)`. Silent data loss on a
supported type.

**Fix:** Add the missing `'T'` case, and **omit** properties the reader cannot decode rather than
emitting `object`:

```csharp
case 'T': return "DateTime";   // the reader DOES support 'T' (DbfReader.cs:282-296)
...
default:  return null;         // signal "do not emit a property for this column"
```

```csharp
// GenerateCSharpClass:
foreach (FieldDescriptor field in fieldDescriptors)
{
    string? cSharpType = MapDbTypeToCSharpType(field.fieldType, field.count, field.fieldName, dbfReader);
    if (cSharpType == null)
    {
        // Undecodable column type. Emitting a property here would make ReadDbf<T>() throw
        // DbfFormatException(UnsupportedFieldType). Leaving it undeclared is the supported
        // contract: the reader reads and discards the bytes, cursor stays aligned.
        sb.AppendLine($"    // Column '{field.fieldName}' (type '{field.fieldType}') is not supported by DbfTools and is intentionally not mapped.");
        continue;
    }
    sb.AppendLine($"    public {cSharpType} {field.fieldName} {{ get; set; }}");
}
```

Add a test covering generate→read round-trip for a table with an unsupported column type.

---

## Warnings

### WR-01: Delete-flag read uses `ReadChar()` on a UTF-8 `BinaryReader` — can consume more than one byte

**File:** `DbfTools/DbfReader.cs:151` · `DbfTools/DtDbfReader.cs:168` · `DbfTools/DbfFieldReader.cs:119`

**Issue:** `new BinaryReader(new MemoryStream(buffer))` defaults to UTF-8. `BinaryReader.ReadChar()`
feeds bytes to the UTF-8 decoder **until a char is produced** — so a delete-flag byte in the range
`0xC2`–`0xF4` consumes **2 to 4 bytes**, not 1. Every subsequent field in that record is then read
one-to-three bytes off, silently, with no exception. The record is a fixed 1-byte flag by spec; the
code should read a byte, not a character. This also makes the flag check locale/encoding-sensitive for
no reason in a library documented as ASCII-only.

**Fix:**
```csharp
if (recReader.ReadByte() == 0x2A)   // 0x2A '*' = deleted; 0x20 ' ' = live
{
    continue;
}
```

### WR-02: `DbfReader.ReadDbf<T>()` throws raw `FormatException` on a decimal-valued `'N'` column mapped to `int`/`long` — the D-11 fix was applied only to the DataTable path

**File:** `DbfTools/DbfReader.cs:175-189`

**Issue:** `DtDbfReader.cs:186-192` was explicitly fixed this phase (D-11) so its parse agrees with its
gate: `IsNumber` (backed by `decimal.TryParse`) accepts `"45.6"`, so the row-fill parses as `decimal`
first and *then* narrows. `DbfReader.cs` did **not** get the same fix. It still does:

```csharp
if (IsNumber(number))            // decimal.TryParse -- accepts "1234.56"
{
    ...
    else if (propertyType == typeof(int))  property.SetValue(record, int.Parse(number));   // FormatException
    else if (propertyType == typeof(long)) property.SetValue(record, long.Parse(number));  // FormatException
```

Any `'N'` column with `count > 0` (a scale byte, i.e. a decimal column) mapped to an `int` or `long`
property — a completely reasonable thing for a Crossbow model to do when it only cares about the whole
units — throws an unwrapped `FormatException`. The identical bug in the DataTable path was judged
worth fixing; the generic path is the one Crossbow actually calls.

**Fix:** Mirror the D-11 fix — parse as `decimal` once, then convert:

```csharp
if (IsNumber(number))
{
    decimal parsed = decimal.Parse(number, CultureInfo.InvariantCulture);
    if      (propertyType == typeof(decimal)) property.SetValue(record, parsed);
    else if (propertyType == typeof(int))     property.SetValue(record, (int)parsed);
    else if (propertyType == typeof(long))    property.SetValue(record, (long)parsed);
}
```
(Note `(int)parsed` still throws `OverflowException` for a genuinely too-wide value — which is the
already-resolved, tested, *intended* behavior per `EdgeCaseTests.cs:164-172`. The point is that a
*fractional* value should truncate, not crash.)

### WR-03: `DbfFormatException.Offset` does not hold a file offset on two of the six throw sites

**File:** `DbfTools/DbfReader.cs:304-306` · `DbfTools/DtDbfReader.cs:141-142,261-263`

**Issue:** `Offset` is documented as "the byte offset **within the file** at which the defect was
detected" (`DbfFormatException.cs:75-78`). Two throw sites violate that:

- `DbfReader.cs:305` passes `recReader.BaseStream.Position` — a position within the 20-byte *record
  MemoryStream*, not the file. It will report offsets like `4`.
- `DtDbfReader.cs:141,262` passes `field.address` — the descriptor's on-disk "field address" byte, which
  is **written as 0 by essentially every DBF writer** (including this repo's own `DbfFileBuilder.cs:199`,
  which hardcodes `WriteInt32LE(stream, 0)`). So `Offset` is always `0` for `UnsupportedFieldType` on the
  DataTable path.

An offset field that reports a plausible-but-wrong number is worse than one that reports nothing —
it will send someone hex-editing the wrong part of a file.

**Fix:** Track and pass a real file offset. The descriptor's file offset is derivable in the descriptor
loop (`descriptorBlockStart + (index * descriptorSize)`); the record's file offset is
`header.headerLen + (counter * header.recordLen)`, plus the intra-record cursor if desired. Capture the
record's file-start offset in the record loop and use `recordFileOffset + recReader.BaseStream.Position`.

### WR-04: `header.numRecords` is signed and unvalidated — a negative count silently returns an empty result

**File:** `DbfTools/DbfReader.cs:134` · `DbfTools/DtDbfReader.cs:151` · `DbfTools/DbfFieldReader.cs:102`

**Issue:** `numRecords` is `Int32` (`DbfHeader.cs:14`). The phase validated `recordLen <= 0` and
`headerLen < 32` on exactly the stated grounds that "both fields are signed 16-bit, so negative values
are representable and would otherwise reach the seek offset / allocation size unchecked (D-06c)" — but
skipped the third signed header field. `for (int counter = 0; counter <= header.numRecords - 1; ...)`
with a negative `numRecords` executes zero iterations and returns an **empty list / zero-row table with
no error**, indistinguishable from a legitimately empty table. That is a silent wrong answer on a
corrupt file, in a phase whose thesis is that corrupt files must be loud.

**Fix:**
```csharp
if (header.numRecords < 0)
{
    throw new DbfFormatException(DbfFormatReason.InvalidRecordCount, 0,
        $"Header declares a record count of {header.numRecords}, which must not be negative.");
}
```
Append `InvalidRecordCount` to `DbfFormatReason` (the enum is append-only and has not shipped yet —
now is the moment).

### WR-05: `headerLen` is never cross-validated against the descriptor block the parser just read

**File:** `DbfTools/DbfReader.cs:132` · `DbfTools/DtDbfReader.cs:148` · `DbfTools/DbfFieldReader.cs:100`

**Issue:** After parsing N descriptors, the parser blindly does
`Seek(header.headerLen, SeekOrigin.Begin)`. It knows exactly where the descriptor block ended, and it
knows a valid `headerLen` must equal `32 + 32*N + 1`. It compares neither. A file whose `headerLen`
disagrees with its own descriptor block (e.g. `headerLen = 32`, which passes the `>= 32` check) reads
every record starting from the middle of the header — producing entirely garbage values with no
exception at all. The check costs one line and closes the last silent-misparse hole in the header.

**Fix:**
```csharp
long expectedHeaderLen = br.BaseStream.Position; // position immediately after the 0x0D terminator
if (header.headerLen != expectedHeaderLen)
{
    throw new DbfFormatException(DbfFormatReason.InvalidHeaderLength, 0,
        $"Header declares a header length of {header.headerLen} but the field descriptor block ends at byte {expectedHeaderLen}.");
}
```

### WR-06: Three of `DbfFormatException`'s four constructors report a **false** `Reason`

**File:** `DbfTools/DbfFormatException.cs:99-124` (with `DbfFormatException.cs:12-17`)

**Issue:** `DbfFormatReason` has no zero-valued "unspecified" member — `FileTooShortForHeader` is `0`.
The parameterless, `(string)`, and `(string, Exception)` constructors leave `Reason` at
`default(DbfFormatReason)`, which **is** `FileTooShortForHeader`. So:

```csharp
throw new DbfFormatException("anything at all");   // ex.Reason == DbfFormatReason.FileTooShortForHeader
```

The XML docs even say so in passing ("`Reason` defaults to the enum's default member") without noticing
that the enum's default member is a *specific, meaningful, and in this case wrong* diagnosis. These
three constructors exist only to satisfy the CA1032 analyzer; nothing calls them; and they hand callers
a lie. The enum is declared append-only — but it has not shipped yet, so this is fixable now and never
again.

**Fix:** Either delete the three unused constructors (preferred — the type has exactly one legitimate
way to be constructed), or prepend an explicit unspecified member:

```csharp
public enum DbfFormatReason
{
    /// <summary>No specific reason was recorded.</summary>
    Unspecified = 0,
    FileTooShortForHeader,
    ...
}
```

### WR-07: `DbfFieldReader.MinValues`/`MaxValues` accumulate across `ReadDbf()` calls on the same instance

**File:** `DbfTools/DbfFieldReader.cs:9-10,12`

**Issue:** Neither dictionary is cleared at the top of `ReadDbf()`. Calling `ReadDbf()` twice on the same
instance — for two different files — silently merges the two files' statistics under whatever field
names collide. `Dbf2ClassGenerator/Tasks/BatchRun.cs:36` happens to construct a fresh instance per file,
and `DbfFieldReaderTests.cs` documents the hazard in a comment ("MinValues/MaxValues accumulate across
calls — a fresh instance is created per test method") rather than fixing it. Documenting a footgun is
not the same as removing it, and this is the hardening phase.

**Fix:**
```csharp
public List<FieldDescriptor> ReadDbf(string dbfFile)
{
    MaxValues.Clear();
    MinValues.Clear();
    ...
```

### WR-08: `(long)parsed` and duplicate/blank column names throw unwrapped exceptions from `ReadDataTable`

**File:** `DbfTools/DtDbfReader.cs:192` and `DbfTools/DtDbfReader.cs:144`

**Issue:** Two more contract holes on the DataTable path:

1. `row[fieldIndex] = field.count > 0 ? parsed : (long)parsed;` — a zero-scale `'N'` column wide enough
   to hold a value beyond `long.MaxValue` (an `'N'` field of `fieldLen` 20 is legal) passes the
   `decimal.TryParse` gate and then throws `OverflowException` on the cast. Unwrapped, undocumented.
2. `dt.Columns.Add(col)` — a DBF with two columns of the same name (or a blank name) throws
   `DuplicateNameException` / `ArgumentException`. Unwrapped, undocumented. Real DBF files in the wild do
   contain duplicate column names.

**Fix:** Guard the narrowing conversion, and pre-check the column name before `Add`:
```csharp
if (field.count > 0) row[fieldIndex] = parsed;
else if (parsed >= long.MinValue && parsed <= long.MaxValue) row[fieldIndex] = (long)parsed;
else row[fieldIndex] = DBNull.Value;   // or throw DbfFormatException with a real reason
```
```csharp
if (dt.Columns.Contains(field.fieldName))
{
    throw new DbfFormatException(DbfFormatReason.DuplicateFieldName, /* descriptor offset */,
        $"Field '{field.fieldName}' is declared more than once.");
}
```

### WR-09: `Dbf2ClassGenerator` emits field names into C# source with no sanitization

**File:** `Dbf2ClassGenerator/Common.cs:19-20`

**Issue:** `sb.AppendLine($"    public {cSharpType} {propertyName} {{ get; set; }}");` where `propertyName`
is `field.fieldName` — 11 raw bytes straight out of an untrusted file, ANSI-marshalled. Nothing
validates that it is a legal C# identifier. A field named `2ND_QTR`, `class`, `my field`, or containing
`}` produces source that either does not compile or — with `}` and `;` available inside 11 bytes —
closes the class body early and lets the remaining bytes land at namespace scope in a file the
developer is about to compile and run. Untrusted-input → generated-code is a code-injection shape even
when the blast radius is a developer machine.

**Fix:** Validate/escape before emitting:
```csharp
private static string ToSafeIdentifier(string raw)
{
    string s = new string(raw.Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray());
    if (s.Length == 0) throw new InvalidOperationException($"Field name '{raw}' yields no valid C# identifier.");
    if (char.IsDigit(s[0])) s = "_" + s;
    return SyntaxFacts.GetKeywordKind(s) != SyntaxKind.None ? "@" + s : s;   // or a hardcoded keyword set
}
```

### WR-10: `DbfTools.csproj` disables debug symbols in **both** configurations and pins the library to x64

**File:** `DbfTools/DbfTools.csproj:8,14-20`

**Issue:**
- `<DebugType>none</DebugType>` in both `Debug` and `Release`. No PDB is produced, ever. The library
  cannot be stepped into, and no stack trace from a consumer will carry file/line — for a library whose
  whole value proposition this milestone is "shippable, debuggable, reproducible from a clean checkout."
  This looks like a leftover from the obfuscation-era build.
- `<PlatformTarget>x64</PlatformTarget>` on a class library forces an architecture on every consumer.
  Nothing in the code requires it (the marshalling is `Pack = 1` fixed-layout and bitness-independent).
  It will block AnyCPU/x86 consumers and complicate the netstandard2.0 retarget.

**Fix:**
```xml
<DebugType>portable</DebugType>
<IncludeSymbols>true</IncludeSymbols>
<SymbolPackageFormat>snupkg</SymbolPackageFormat>
<!-- remove <PlatformTarget>x64</PlatformTarget> -->
```

### WR-11: `DbfToCsv` combines `Costura.Fody` with `PublishSingleFile` on net10.0

**File:** `DbfToCsv/DbfToCsv.csproj:11,13-14,18-21`

**Issue:** `Costura.Fody` is an IL-weaving assembly-embedder designed for .NET Framework. On .NET
Core / .NET 5+ it is redundant with `PublishSingleFile` (which is already enabled) and is known to
conflict with it. Carrying both means one of them is dead weight and the two mechanisms are fighting
over the same job. `<DebugType>none</DebugType>` + `<DebugSymbols>false</DebugSymbols>` on an
application also means a production stack trace has no line numbers.

**Fix:** Drop the `Costura.Fody` `PackageReference` and keep `PublishSingleFile`. Verify the published
output still runs standalone.

### WR-12: `InternalsVisibleTo("DbfToCsv")` grants friend access that `DbfToCsv` does not use

**File:** `DbfTools/AssemblyInfo.cs:5`

**Issue:** `DbfToCsv/Program.cs` touches exactly one library API — `DbfTools.DbfReader.ReadDataTable` —
which is public. The `InternalsVisibleTo` grant is unnecessary and directly undercuts this phase's
stated goal of a minimal public surface: the surface is only "minimal" if the friend list is minimal
too. (`Dbf2ClassGenerator` genuinely does need it today, via `DbfFieldReader`/`FieldDescriptor` — that
grant is load-bearing, and is itself a signal that `DbfFieldReader` may need a real public API rather
than a friend-assembly backdoor.)

**Fix:** Delete line 5. If `Dbf2ClassGenerator`'s need persists, consider whether the schema-analysis
API should be public (with a public DTO) rather than smuggled through `InternalsVisibleTo`.

### WR-13: The ~90-line header/descriptor/bounds-check prologue is triplicated verbatim across three readers

**File:** `DbfTools/DbfReader.cs:50-132` · `DbfTools/DtDbfReader.cs:40-148` · `DbfTools/DbfFieldReader.cs:17-100`

**Issue:** The three readers contain byte-identical copies of: the `File.OpenRead`, the header
short-read check, the `GCHandle` pin/marshal/free, the `recordLen`/`headerLen` validation, the
descriptor terminator scan, the descriptor short-read check, the seek, and the record short-read check
— **including the comments**. Every fix in this review (CR-01 through CR-03, WR-01, WR-04, WR-05) must
now be applied three times, by hand, with nothing enforcing that they stay in sync. That is the exact
mechanism by which Defect A existed in the first place ("`DtDbfReader` handles `'T'` correctly, unlike
`ReadDbf<T>()`") — the phase fixed the divergence but preserved the machine that produces it.

**Fix:** Extract the prologue into one internal helper and call it from all three:
```csharp
internal readonly struct DbfPrologue
{
    public DbfHeader Header { get; }
    public List<FieldDescriptor> Fields { get; }
}

internal static DbfPrologue ReadPrologue(BinaryReader br)
{
    // header read + bounds check + marshal + validation + descriptor loop + seek, ONCE.
}
```
This is a refactor, not a behavior change, and every one of the three call sites already has full test
coverage to protect it.

### WR-14: `TruncatedRecordData` is thrown for a truncated field *descriptor*, where no record is involved

**File:** `DbfTools/DbfReader.cs:116-117` · `DbfTools/DtDbfReader.cs:106-107` · `DbfTools/DbfFieldReader.cs:84-85`

**Issue:** The descriptor short-read throws `DbfFormatReason.TruncatedRecordData`, whose XML doc reads
"A read of **record data** returned fewer bytes than the **record length** declared in the header,
indicating the file was truncated **mid-record**." None of that describes a truncated descriptor. The
entire point of `DbfFormatReason` (per `DbfFormatException.cs:3-7`) is that a caller "can distinguish,
for example, a truncated file from an offset-corrupt one" — a reason code that means two different
things defeats it, and `DbfFormatExceptionTests.cs` asserts one reason per member, so this
mislabelling is not caught.

**Fix:** Add a distinct member (the enum has not shipped; append it now):
```csharp
/// <summary>The file ended mid-way through a 32-byte field descriptor.</summary>
TruncatedFieldDescriptor,
```

---

## Info

### IN-01: Inner `BinaryReader` is disposed in one reader and leaked in the other two

**File:** `DbfTools/DbfReader.cs:148` · `DbfTools/DbfFieldReader.cs:116` (vs `DbfTools/DtDbfReader.cs:165,268`)

`DtDbfReader` calls `recReader.Close()`; `DbfReader` and `DbfFieldReader` never dispose theirs. Harmless
in practice (a `MemoryStream` over a managed array), but it is one more unnecessary divergence between
three copies of the same loop. Use `using var recReader = ...` in all three.

### IN-02: Empty `catch { }` in the DataTable `'D'` arm

**File:** `DbfTools/DtDbfReader.cs:218-219`

`catch { }` with no exception variable, no filter, and no comment. It is *intended* to swallow
`ArgumentOutOfRangeException` from an invalid date (the cell stays `DBNull`, and `EdgeCaseTests.cs:212-222`
pins that), but as written it swallows literally everything — including an `OverflowException` from
`Int32.Parse` on a 10-digit year. Narrow it: `catch (ArgumentOutOfRangeException) { /* invalid date -> stays DBNull */ }`.

### IN-03: Unused local in `DbfFieldReader`'s `default:` arm

**File:** `DbfTools/DbfFieldReader.cs:158`

`var obj = recReader.ReadBytes(field.fieldLen);` — `obj` is never read. The *call* is load-bearing
(cursor advance) but the assignment is not, and the name `obj` says nothing. Write
`recReader.ReadBytes(field.fieldLen); // discard -- advance cursor past this column`.

### IN-04: Dead branches and redundant null checks in `DbfReader.ReadDbf<T>()`

**File:** `DbfTools/DbfReader.cs:190-193,217,229,255,274,291`

- `else { // Handle other number types or throw an exception }` (190-193) — an empty `else` with a comment
  describing work that was not done. An `'N'` column mapped to a `short`/`double`/`string` property is
  silently dropped. Either handle it or delete the branch.
- `if (property != null && ...)` appears six times *after* line 161-167 already returned early for
  `property == null`. `property` cannot be null at any of those points. The redundant checks imply a
  nullability hazard that does not exist and will mislead the next reader.

### IN-05: `MissingFile_AllThreeReaders_ThrowFileNotFoundException` is duplicated verbatim in two test files

**File:** `DbfToolsTests/EdgeCaseTests.cs:224-236` and `DbfToolsTests/DbfFormatExceptionTests.cs:199-210`

Identical body, identical name, identical assertions. One of them should go (keep the one in
`DbfFormatExceptionTests`, which is where the exception contract lives).

### IN-06: `'D'`, `'T'`, and `'L'` read fixed widths and ignore `field.fieldLen` entirely

**File:** `DbfTools/DbfReader.cs:225-227,272,287-288` · `DbfTools/DtDbfReader.cs:204-206,227-228,233`

`'D'` always reads 4+2+2, `'T'` always reads 8, `'L'` always reads 1 — regardless of what the field
descriptor declares. This is correct *per the DBF spec* (those widths are fixed), so it is not a bug on
a well-formed file. It is worth a one-line comment at each site, because it is a real trap for the next
person who adds a bounds check: any `sum(fieldLen)` computation that does not model these fixed widths
(see CR-02's fix) will compute the wrong record size and fail to prevent the overrun it was written to
prevent.

---

_Reviewed: 2026-07-13_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
