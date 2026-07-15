# Phase 2: API Hardening - Pattern Map

**Mapped:** 2026-07-13
**Files analyzed:** 14 (created/modified)
**Analogs found:** 14 / 14 (all in-repo; this is a hardening phase, so most "analogs" are the
file's own current content — the pattern to copy is "what surrounds the code being changed," not
a different file)

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `DbfTools/DbfFormatException.cs` (NEW) | model/exception | request-response (thrown) | `System.IO.InvalidDataException` (BCL) + `KnownDefectsTests.cs`'s `Assert.ThrowsExactly<ArgumentException>` usage | role-match (no in-repo custom exception exists yet) |
| `DbfTools/DbfReader.cs` (MODIFIED) | service/parser | file-I/O, batch | itself (current file) + `DbfFieldReader.cs`'s `default:` read-discard arm | exact (self) |
| `DbfTools/DtDbfReader.cs` (MODIFIED, partial class) | service/parser | file-I/O, batch | `DbfReader.cs` (sibling partial, already has Defect A/B fixes to mirror) | exact |
| `DbfTools/DbfFieldReader.cs` (MODIFIED) | service/parser | file-I/O, batch | `DbfReader.cs` (same header/descriptor/record-loop shape) | exact |
| `DbfTools/Structs/DbfHeader.cs` (MODIFIED: rename type, `internal`) | model/struct | binary marshal | itself | exact |
| `DbfTools/Structs/FieldDescriptor.cs` (MODIFIED: `internal`) | model/struct | binary marshal | itself | exact |
| `DbfTools/AssemblyInfo.cs` (NEW) | config | — | standard BCL `[InternalsVisibleTo]` pattern (no in-repo precedent) | no analog — BCL pattern only |
| `DbfTools/DbfTools.csproj` (MODIFIED: remove `CommandLineParser`, add `LangVersion`) | config | — | `DbfToCsv.csproj` / `Dbf2ClassGenerator.csproj` (siblings with their own `CommandLineParser` refs) | role-match |
| `DbfTools/Options.cs` (DELETED from here) | config/DTO | — | `DbfToCsv/Options.cs` (new home, D-16) | exact (move) |
| `DbfToCsv/Options.cs` (NEW home) | config/DTO | — | `DbfTools/Options.cs` (source of the move, verbatim except namespace) | exact |
| `DbfToCsv/DbfToCsv.csproj` (MODIFIED: add `CommandLineParser` ref) | config | — | `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` (has its own `CommandLineParser` PackageReference already) | exact |
| `DbfToCsv/Program.cs` (MODIFIED: `ReadDbf`→`ReadDataTable`) | entry point/CLI | request-response | itself | exact |
| `Dbf2ClassGenerator/Common.cs` (MODIFIED: `ArrayList`→`List<FieldDescriptor>`) | utility | transform | itself | exact |
| `DbfToolsTests/DbfFormatExceptionTests.cs` (NEW) | test | request-response (throws-assertion) | `DbfToolsTests/KnownDefectsTests.cs` (uses `DbfFileBuilder` + `Assert.ThrowsExactly`) | exact |
| `DbfToolsTests/KnownDefectsTests.cs` (MODIFIED: rewrite Pin3/Pin4) | test | — | itself (Defect A/B rewrite precedent, same file, lines 144-223) | exact |
| `DbfToolsTests/OffsetSensitivityTests.cs` (MODIFIED: rewrite both tests) | test | — | itself + `KnownDefectsTests.cs`'s `ThrowsExactly` idiom | exact |
| `DbfToolsTests/EdgeCaseTests.cs` (MODIFIED: rewrite overflow test) | test | — | `KnownDefectsTests.cs` rewrite precedent | role-match |

## Pattern Assignments

### `DbfTools/DbfFormatException.cs` (NEW — model/exception)

**Analog:** BCL `System.IO.InvalidDataException` (base class) + local `Assert.ThrowsExactly<T>`
usage already proven in this repo at `DbfToolsTests/KnownDefectsTests.cs:241`.

**Shape to implement** (per CONTEXT.md D-01, RESEARCH.md Pattern 1 — copy this verbatim as the
starting point, only the `Reason` member list is discretionary):
```csharp
namespace DbfTools
{
    public enum DbfFormatReason
    {
        // Append-only forever (D-01). Do not reorder or remove members.
        FileTooShortForHeader,            // D-06a
        MissingFieldDescriptorTerminator, // D-06b (EOF before 0x0D)
        InvalidHeaderLength,              // D-06c (headerLen < 32)
        InvalidRecordLength,              // D-06c (recordLen <= 0)
        TruncatedRecordData,              // D-06e (short ReadBytes)
        UnsupportedFieldType,             // D-08 (Pin 4)
    }

    public sealed class DbfFormatException : InvalidDataException
    {
        public DbfFormatReason Reason { get; }
        public long Offset { get; }

        public DbfFormatException(DbfFormatReason reason, long offset, string message)
            : base(message)
        {
            Reason = reason;
            Offset = offset;
        }

        // Three standard ctors only (D-01) — NO SerializationInfo/StreamingContext ctor.
        public DbfFormatException() : base() { }
        public DbfFormatException(string message) : base(message) { }
        public DbfFormatException(string message, Exception innerException)
            : base(message, innerException) { }
    }
}
```
Place next to `DbfReader.cs`, root `DbfTools` namespace (matches `Options.cs`'s old placement
pattern of "public API surface lives at project root, not a subfolder" — but this one keeps a
namespace, unlike the old global-namespace `Options.cs`).

---

### `DbfTools/DbfReader.cs` (MODIFIED — service/parser, file-I/O, batch)

**Analog:** itself (`DbfTools/DbfReader.cs:1-232`, read in full this session).

**Current shape at each site to be edited:**

**File-exists precheck to DELETE** (D-02), lines 17-20:
```csharp
// If there isn't even a file, just return an empty DataTable
if ((false == File.Exists(dbfFile)))
{
    return records;
}
```
Deleting this makes `File.OpenRead(dbfFile)` at line 26 throw the native `FileNotFoundException`
unwrapped (D-03).

**Header marshal site to bounds-check** (D-06a), lines 26-32:
```csharp
br = new BinaryReader(File.OpenRead(dbfFile));
var buffer = br.ReadBytes(Marshal.SizeOf(typeof(DBFHeader)));

// Marshall the header into a DBFHeader structure
GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
var header = (DBFHeader)Marshal.PtrToStructure(handle.AddrOfPinnedObject(), typeof(DBFHeader));
handle.Free();
```
Needs: (1) a length check on `buffer.Length` before `GCHandle.Alloc`/marshal, throwing
`DbfFormatException(DbfFormatReason.FileTooShortForHeader, ...)`; (2) switch `Marshal.PtrToStructure(IntPtr, Type)` → `Marshal.PtrToStructure<DbfHeader>(IntPtr)` (generic overload, clears `CS8605`, per RESEARCH.md Pattern in Standard Stack); (3) rename `DBFHeader`→`DbfHeader` (D-13); (4) optionally wrap `GCHandle.Alloc`…`Free()` in `try/finally` (Claude's Discretion, Pitfall 6).

**`PeekChar()` infinite-loop site to replace** (D-06b), line 36 — copy RESEARCH.md Pattern 2
verbatim (`DbfFileReader.cs`/`DtDbfReader.cs`/`DbfFieldReader.cs` all have the identical broken
loop shape; write the fix once and mirror it three times):
```csharp
while ((13 != br.PeekChar()))
{
    buffer = br.ReadBytes(Marshal.SizeOf(typeof(FieldDescriptor)));
    ...
}
```
→ raw-byte EOF-safe loop (RESEARCH.md lines 409-435), throwing
`DbfFormatReason.MissingFieldDescriptorTerminator` on true EOF and `TruncatedRecordData` on a
short descriptor read.

**`recordLen`/`headerLen` sanity checks to ADD** (D-06c) — insert immediately after the header is
marshalled and before `((FileStream)br.BaseStream).Seek(header.headerLen, ...)` at line 51: check
`header.recordLen > 0` (else throw `InvalidRecordLength`) and `header.headerLen >= 32` (else throw
`InvalidHeaderLength`), each carrying the offending value in the message per D-01's `Offset`
field (use the header's own file offset, 0, since these are header-level values, not per-record).

**Record-loop short-read site to bounds-check** (D-06e), line 57:
```csharp
buffer = br.ReadBytes(header.recordLen);
var recReader = new BinaryReader(new MemoryStream(buffer));
```
Add: `if (buffer.Length < header.recordLen) throw new DbfFormatException(DbfFormatReason.TruncatedRecordData, br.BaseStream.Position, ...)` immediately after the read.

**Dead code to DELETE** (D-18, Pitfall 4), line 82:
```csharp
object value = null;
```
Never read/reassigned anywhere in the switch — delete outright, do not annotate `object?`.

**Unsupported-type-byte `default:` arm to ADD** (D-08) — the switch at lines 83-209 currently has
NO `default:` arm (Pin 4's exact bug: an unhandled `field.fieldType` silently consumes zero
bytes). Copy the shape already used at `DbfFieldReader.cs:86-88`'s `default:` arm for the
*read-and-discard* mechanics, but do the OPPOSITE here — throw instead of discard, because this
switch is reached only when `property != null` (a declared, mapped property):
```csharp
default:
    throw new DbfFormatException(
        DbfFormatReason.UnsupportedFieldType,
        recReader.BaseStream.Position,
        $"Field '{field.fieldName}' has unsupported type byte '{field.fieldType}' " +
        $"but property '{property.Name}' is declared on {typeof(T).Name}.");
```
**Leave the unmapped-column path alone** — lines 72-78 (`if (property == null) { recReader.ReadBytes(field.fieldLen); continue; }`) is Phase 1's Defect B fix; D-09 says do not touch it.

**Catch-and-swallow to DELETE** (D-05), lines 215-224:
```csharp
catch (Exception ex)
{
    Console.WriteLine($"Broken: {ex.Message}");
}
finally
{
    if (br != null) br.Close();
}
```
Delete the `catch` entirely (let `DbfFormatException`/IO exceptions propagate unwrapped, D-03/D-05
— "no partial results"). Keep resource cleanup — either keep `finally { br?.Close(); }` alone, or
convert to a `using` per Claude's Discretion (D-18 area).

---

### `DbfTools/DtDbfReader.cs` (MODIFIED — service/parser, file-I/O, batch)

**Analog:** sibling partial class `DbfReader.cs` (same file shape — mirror every bounds-check
site above at this file's equivalent lines) — this file lags `DbfReader.cs` by not yet having
Defect A/B fixes' pattern of read-and-discard on the unmapped path (it has no per-property
model at all; it builds `DataColumn`s directly).

**File-exists precheck to DELETE** (D-02), lines 16-19 — same shape as `DbfReader.cs:17-20`.

**Header/descriptor bounds-checks** — same three sites as `DbfReader.cs` (header marshal at
lines 26-31, `PeekChar()` loop at line 35, record-loop short-read at line 92) — copy the same
fixes.

**First-record type-inference sniff to DELETE entirely** (D-10), lines 43-58:
```csharp
// Read in the first row of records, we need this to help determine column types below
((FileStream)br.BaseStream).Seek(header.headerLen + 1, SeekOrigin.Begin);
buffer = br.ReadBytes(header.recordLen);
var recReader = new BinaryReader(new MemoryStream(buffer));

// Create the columns in our new DataTable
DataColumn col = null;
string number;
foreach (FieldDescriptor field in fields)
{
    number = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen));
    switch (field.fieldType)
    {
        case 'N':
            if (field.count > 0) col = new DataColumn(field.fieldName, typeof(decimal));
            if (field.count == 0 && number.IndexOf(".") == -1) col = new DataColumn(field.fieldName, typeof(long));
            break;
        ...
    }
    dt.Columns.Add(col);
}
```
Replace the `case 'N':` branch with a deterministic decision from `field.count` ALONE — no
sampled text, no `number` variable, no seek-ahead-and-rewind:
```csharp
case 'N':
    col = field.count > 0
        ? new DataColumn(field.fieldName, typeof(decimal))
        : new DataColumn(field.fieldName, typeof(long));
    break;
```
This also removes the `((FileStream)br.BaseStream).Seek(header.headerLen + 1, ...)` +
`ReadBytes(header.recordLen)` pre-read entirely — the column-building loop no longer touches
record bytes at all, only field descriptors. This is what makes Pitfall 5 (the empty-table
collision) structurally impossible.

**Row-fill `long.Parse` bug to FIX** (D-11), lines 108-118 (`case 'N':` in the row-fill loop):
```csharp
case 'N':  // Number
    number = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen));
    if (isNumber(number))
    {
        if (field.count > 0) row[fieldIndex] = decimal.Parse(number);
        else row[fieldIndex] = long.Parse(number);
    }
    else
        row[fieldIndex] = 0;
    break;
```
The `isNumber()` gate (`decimal.TryParse`) accepts a decimal point but `long.Parse` does not —
fix by parsing via `decimal.Parse(number)` and casting to `long` when `field.count == 0` (or by
switching the gate to `long.TryParse` for that branch specifically — either resolves the mismatch,
Claude's Discretion on which).

**Public `isNumber` leak to DELETE** (D-13), line 201:
```csharp
public static bool isNumber(string input)
{
    return decimal.TryParse(input, out _);
}
```
Delete; dedupe with `DbfReader.cs:227-230`'s `private static bool IsNumber(string input)` — keep
exactly one, `private`/`internal`, PascalCase.

**Bare rethrow to review** (D-04/D-05), lines 185-188:
```csharp
catch (Exception)
{
    throw;
}
```
This already matches the "propagate unwrapped" contract D-03/D-05 establish for the other two
entry points — likely fine as-is (or removable entirely, since a bare `catch { throw; }` around
`finally { br.Close(); }` is a no-op if `finally` alone suffices). Verify no other entry point
still swallows before treating this one as "already compliant."

**Rename** (D-13): `ReadDbf(string)` → `ReadDataTable(string)` — signature at line 11.

---

### `DbfTools/DbfFieldReader.cs` (MODIFIED — service/parser, file-I/O, batch)

**Analog:** itself; also the closest existing precedent for the **read-and-discard `default:`
arm** that `DbfReader.cs` explicitly must NOT copy for D-08 (this file's arm stays silent by
design, D-07/D-09 — it is schema analysis, not record mapping).

**File-exists precheck to DELETE** (D-02), lines 15-16:
```csharp
if (!File.Exists(dbfFile))
    return new ArrayList();
```

**Return type to change** (API-01, D-12): `public ArrayList ReadDbf(...)` → `internal List<FieldDescriptor> ReadDbf(...)` — the local `var fields = new ArrayList();` (line 20) becomes `var fields = new List<FieldDescriptor>();`, `fields.Add(...)` calls are unchanged (both types expose `.Add`).

**Same three bounds-check sites** as `DbfReader.cs` (header marshal lines 26-31, `PeekChar()` loop
line 35, record-loop short-read line 51) — copy the same fixes.

**Existing `default:` arm — KEEP UNCHANGED, this IS the D-09 precedent**, lines 86-88:
```csharp
default:
    var obj = recReader.ReadBytes(field.fieldLen);
    break;
```
This file's `default:` stays silent read-and-discard — it has no "declared property" concept at
all (it is schema/stats analysis over ALL fields), so D-08's throw-on-declared-unsupported-type
does not apply here. Do not add a throw to this file.

**Class → internal**: `public class DbfFieldReader` (line 8) → `internal class DbfFieldReader`.

---

### `DbfTools/Structs/DbfHeader.cs` and `FieldDescriptor.cs` (MODIFIED — struct/model)

**Analog:** themselves — the ONLY change is visibility + one rename. The `[StructLayout(Pack = 1)]`
attribute and every field's order/type/size is LOAD-BEARING and must not move:
```csharp
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]
public struct DBFHeader   // → internal struct DbfHeader (rename type only)
{
    public byte version;
    ...  // fields unchanged, order unchanged, sizes unchanged
}
```
Every call site referencing `DBFHeader` (all three reader files, `DbfFileBuilder.cs` if it ever
calls `Marshal.SizeOf(typeof(DbfHeader))` — confirmed via `[InternalsVisibleTo]` grant, D-12) must
be updated to `DbfHeader` in the same commit. `FieldDescriptor.cs` gets `internal` only, no rename.

---

### `DbfTools/AssemblyInfo.cs` (NEW — config)

**No in-repo analog** — this is a first-time addition of the standard BCL
`[InternalsVisibleTo]` pattern. Copy directly from RESEARCH.md Pattern 3:
```csharp
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("DbfToolsTests")]
[assembly: InternalsVisibleTo("Dbf2ClassGenerator")]
[assembly: InternalsVisibleTo("DbfToCsv")]
```
All three are required (D-12) — missing one breaks that project's build.

---

### `DbfTools/DbfTools.csproj` (MODIFIED — config)

**Analog:** its own current shape (`D:\Dropbox\VS2022\DbfTools\DbfTools\DbfTools.csproj:1-25`,
read in full):
```xml
<PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <PlatformTarget>x64</PlatformTarget>
    <AssemblyVersion>1.0.0716.2252</AssemblyVersion>
    <FileVersion>1.0.0716.2252</FileVersion>
</PropertyGroup>
...
<ItemGroup>
    <PackageReference Include="CommandLineParser" Version="2.9.1" />
</ItemGroup>
```
Changes: (1) DELETE the `<PackageReference Include="CommandLineParser" ... />` line entirely
(D-05/API-05); (2) ADD `<LangVersion>` explicitly (D-18, anticipatory for Phase 3's
netstandard2.0 retarget) — pin to whatever version the current C# 12 features in use require
(the codebase uses `var`, pattern matching, target-typed `new()` — verify against actual usage,
but `latest` or an explicit `12.0` both satisfy D-18's intent).

---

### `DbfTools/Options.cs` → `DbfToCsv/Options.cs` (MOVED — config/DTO)

**Analog:** the file itself, moved verbatim (D-16 — "don't rewrite it"):
```csharp
using CommandLine;

public class Options
{
    [Option('i', "input", Required = true, HelpText = "Path to the source .dbf file.")]
    public string Input { get; set; } = string.Empty;

    [Option('o', "output", Required = true, HelpText = "Path to the destination .csv file.")]
    public string Output { get; set; } = string.Empty;
}
```
`git mv DbfTools/Options.cs DbfToCsv/Options.cs`, then wrap in `namespace DbfToCsv { ... }` and
mark `internal class Options` — no other line changes (help text is already DbfToCsv-flavored).

---

### `DbfToCsv/DbfToCsv.csproj` (MODIFIED — config)

**Analog:** `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj`'s existing direct
`<PackageReference Include="CommandLineParser" Version="2.9.1" />` (the sibling project that
already does this correctly).

**Current shape** (`D:\Dropbox\VS2022\DbfTools\DbfToCsv\DbfToCsv.csproj:17-23`):
```xml
<ItemGroup>
    <PackageReference Include="Costura.Fody" Version="6.2.0">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="CsvHelper" Version="33.1.0" />
</ItemGroup>
```
Add one line to the same `<ItemGroup>`:
```xml
<PackageReference Include="CommandLineParser" Version="2.9.1" />
```
This is the mechanical minimum for D-15 — required regardless of the `Options.cs` move, because
`using CommandLine;` in `Program.cs:3` currently resolves only via transitive flow through the
`ProjectReference` to `DbfTools`, which stops working the moment `DbfTools.csproj` drops its own
`CommandLineParser` reference.

---

### `DbfToCsv/Program.cs` (MODIFIED — entry point/CLI)

**Analog:** itself (`D:\Dropbox\VS2022\DbfTools\DbfToCsv\Program.cs`, 49 lines, read in full).

**Rename call site** (D-13), line 19:
```csharp
DataTable table = DbfTools.DbfReader.ReadDbf(opts.Input);
```
→
```csharp
DataTable table = DbfTools.DbfReader.ReadDataTable(opts.Input);
```
The rest of the file (`using CommandLine;` at line 3, `Parser.Default.ParseArguments<Options>`
at line 6, the `try/catch` around `Run` at lines 17-28) is unaffected — `Options` now resolves
from the new in-project `DbfToCsv/Options.cs` (no `using` change needed, same global/DbfToCsv
namespace visibility depending on how D-16's namespace wrap is done — if `Options` is wrapped in
`namespace DbfToCsv`, `Program.cs` (itself in `DbfToCsv` — implicit top-level statements file, no
explicit namespace) resolves it without a new `using`).

---

### `Dbf2ClassGenerator/Common.cs` (MODIFIED — utility/transform)

**Analog:** itself (`D:\Dropbox\VS2022\DbfTools\Dbf2ClassGenerator\Common.cs`, 56 lines, read in
full).

**Signature to change** (D-17/API-01), line 10:
```csharp
public static string GenerateCSharpClass(DbfFieldReader dbfReader, ArrayList fieldDescriptors, string className)
```
→
```csharp
public static string GenerateCSharpClass(DbfFieldReader dbfReader, List<FieldDescriptor> fieldDescriptors, string className)
```
The `foreach (FieldDescriptor field in fieldDescriptors)` loop body (line 17) is unchanged — both
`ArrayList` and `List<FieldDescriptor>` support `foreach`. Drop the now-dead
`using System.Collections;` (line 2) once no `ArrayList` reference remains in the file. Call
sites (`Tasks/SingleRun.cs:44`, `Tasks/BatchRun.cs:37,39`) declare their intermediate with `var`
and adapt automatically — verified by CONTEXT.md/RESEARCH.md direct read; no edit needed there.

---

### `DbfToolsTests/DbfFormatExceptionTests.cs` (NEW — test)

**Analog:** `DbfToolsTests/KnownDefectsTests.cs` (same file's `Pin3_...`/`Pin4_...` methods,
lines 231-273) for the `DbfFileBuilder` + `Assert.ThrowsExactly<T>` idiom, combined with
`OffsetSensitivityTests.cs`'s `BuildKnownGoodBytes()` + escape-hatch pattern for fixture
construction.

**Imports pattern** (copy from `KnownDefectsTests.cs:1-3`):
```csharp
using System.Data;
using DbfTools;
using DbfToolsTests.Fixtures;
```
(No MSTest `using` needed — `DbfToolsTests/GlobalUsings.cs` already has
`global using Microsoft.VisualStudio.TestTools.UnitTesting;`.)

**Throws-assertion pattern** (copy verbatim shape from `KnownDefectsTests.cs:241`):
```csharp
Assert.ThrowsExactly<ArgumentException>(() => DbfReader.ReadDbf(_pin3Path!));
```
For this new file, capture the return value to assert `Reason`/`Offset` (RESEARCH.md's own
example, lines 601-615):
```csharp
var ex = Assert.ThrowsExactly<DbfFormatException>(
    () => DbfReader.ReadDbf<SomeRecord>(truncatedPath));
Assert.AreEqual(DbfFormatReason.TruncatedRecordData, ex.Reason);
```

**Fixture-building pattern** (copy from `OffsetSensitivityTests.cs:49-59` and
`DbfFileBuilder.cs`'s escape hatches, `OverrideHeaderLen`/`OverrideRecordLen`/
`OverrideNumRecords`/`FlipByte` at `DbfFileBuilder.cs:74-92,172-177`):
```csharp
string truncatedPath = new DbfFileBuilder()
    .WithField("CODE", 'N', 5, 0)
    .WithRecord(false, 100)
    .OverrideNumRecords(5) // claims 5 records; only 1 is actually written
    .BuildToTempFile();
```
One test method per `DbfFormatReason` member (6 total) — each built via a distinct escape hatch,
per RESEARCH.md's Wave 0 gap note. Missing-file case uses NO builder at all — a `Guid`-named
nonexistent path asserting `FileNotFoundException` (native, not `DbfFormatException` — D-02/D-03):
```csharp
string missingPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-missing.dbf");
Assert.ThrowsExactly<FileNotFoundException>(() => DbfReader.ReadDbf<SomeRecord>(missingPath));
```
**Cleanup pattern** — copy the `try/finally { File.Delete(path); }` shape from
`OffsetSensitivityTests.cs:66-102` for every temp file created.

---

### `DbfToolsTests/KnownDefectsTests.cs` (MODIFIED — rewrite Pin3/Pin4 in place)

**Analog:** the SAME FILE's own Defect A/B rewrite precedent — `KnownDefectsTests.cs:144-223`
(already-fixed tests) shows the exact idiom: same fixture bytes, corrected expectations, doc
comment explaining what changed and why. Follow that shape exactly for Pin3/Pin4:

**Current Pin3 test to rewrite** (lines 231-242) — currently asserts the BUG:
```csharp
[TestMethod]
[TestCategory("KnownDefects")]
public void Pin3_DtDbfReader_NonExhaustiveNInference_ThrowsWhenFirstRecordContainsUnexpectedDot()
{
    Assert.ThrowsExactly<ArgumentException>(() => DbfReader.ReadDbf(_pin3Path!));
}
```
After D-10 lands, this fixture (whatever `_pin3Path` is built to be — likely a `count == 0`
numeric field whose first sampled value contains a `.`) must no longer throw at all — rename the
method to `Pin3_Fixed_...` and assert successful parse + correct column type
(`typeof(long)`, since `field.count == 0` per D-10's rule), mirroring the
`DefectA_Fixed_...`/`DefectB_Fixed_...` naming and structure at lines 144, 194, 211.

**Current Pin4 test to rewrite** (lines 252-273) — currently asserts the BUG (zero-byte
consumption, misaligned `After` field):
```csharp
[TestMethod]
[TestCategory("KnownDefects")]
public void Pin4_MappedPropertyWithUnsupportedTypeByte_ConsumesZeroBytes_MisalignsSubsequentField()
{
    List<Pin4_UnsupportedTypeRecord> records = DbfReader.ReadDbf<Pin4_UnsupportedTypeRecord>(_pin4Path!);
    Assert.AreEqual(1, records.Count);
    Assert.AreEqual("PRE1", records[0].Before);
    Assert.AreEqual(string.Empty, records[0].Memofield);
    Assert.AreEqual("1234", records[0].After);  // garbage — misaligned read
}
```
After D-08 lands, rename to `Pin4_Fixed_...` and assert the throw instead, reusing the SAME
`_pin4Path` fixture (same fixture bytes — only the expectation changes, per the file's own
governing comment at lines 15-19):
```csharp
[TestMethod]
[TestCategory("KnownDefects")]
public void Pin4_Fixed_MappedPropertyWithUnsupportedTypeByte_ThrowsDbfFormatException()
{
    var ex = Assert.ThrowsExactly<DbfFormatException>(
        () => DbfReader.ReadDbf<Pin4_UnsupportedTypeRecord>(_pin4Path!));
    Assert.AreEqual(DbfFormatReason.UnsupportedFieldType, ex.Reason);
}
```
Update the class-level doc comment (lines 7-20) to note Pins 3 and 4 are now ALSO fixed, matching
the pattern already used for Defect A/B — the file's own governing comment is itself the template
for how to describe "this used to pin a bug, now it pins the fix."

---

### `DbfToolsTests/OffsetSensitivityTests.cs` (MODIFIED — rewrite both tests)

**Analog:** itself, combined with `KnownDefectsTests.cs:241`'s `ThrowsExactly` idiom.

**Current assertion to rewrite** (Pitfall 2), both tests end with:
```csharp
Assert.AreNotEqual(
    goodRecords[1].Name,
    corruptedRecords[1].Name,
    "Corrupting the record stride byte did not change parsed output -- the harness cannot detect record misalignment.");
```
Once D-06e lands, the corrupted read now throws partway through instead of silently shifting.
Rewrite to:
```csharp
Assert.ThrowsExactly<DbfFormatException>(
    () => DbfReader.ReadDbf<OffsetFixtureRecord>(corruptedPath));
```
Same restructuring applies to the second test (`FlippingFieldLengthDescriptorByte_...`,
lines 106-148) — though note: a field-length descriptor corruption (byte-level, inside the
record buffer) may NOT trigger a `ReadBytes` short-read the way a record-stride corruption does
(D-07 explicitly rules per-field bounds-checking OUT of scope) — verify empirically whether this
second test still diverges silently (keep `AreNotEqual`) or now throws, rather than assuming both
tests need the identical rewrite. Update the class-level doc comment (lines 17-19) once the
actual behavior is confirmed, since it currently predicts the exact churn ("a corrupted fixture
will THROW rather than return misaligned data") — the doc comment already forecasts this task's
own change, but do not blindly apply it to the second test without checking.

---

### `DbfToolsTests/EdgeCaseTests.cs` (MODIFIED — rewrite overflow test)

**Analog:** `KnownDefectsTests.cs`'s rewrite precedent (same idiom: keep the fixture, change the
assertion). Specific test: `BoundaryNumerics_MaxFitAndNegativeParseCorrectly_
OverflowSilentlyTruncatesTheRead` (RESEARCH.md Wave 0 Gaps, `EdgeCaseTests.cs:146-158`) — not
read in full this session; RESEARCH.md's own recommendation (treat as unwrapped
`OverflowException`, since D-07 rules out value-range validation as in-scope format validation)
is the design point to resolve at plan time. Follow the SAME rewrite mechanics as Pin3/Pin4 once
that decision is locked.

## Shared Patterns

### Bounds-check + throw shape (applies to all three reader files)
**Source:** RESEARCH.md Pattern 2 (`DbfFormatExceptionTests.cs`'s own code examples section,
lines 397-435, 601-625) — this is the ONE new pattern that gets copy-pasted into three files
(`DbfReader.cs`, `DtDbfReader.cs`, `DbfFieldReader.cs`) at their respective `PeekChar()` sites
(lines 36, 35, 35 respectively) and their respective record-loop short-read sites (lines 57, 92,
51 respectively). Write it once, mirror exactly — do not let the three copies drift.

### `File.Exists` precheck deletion (applies to all three entry points)
**Source:** each file's own current lines — `DbfReader.cs:17-20`, `DtDbfReader.cs:16-19`,
`DbfFieldReader.cs:15-16`. Identical shape in all three; delete identically in all three (D-02).

### `Assert.ThrowsExactly<T>` (applies to every new/rewritten test)
**Source:** `DbfToolsTests/KnownDefectsTests.cs:241` (already proven working in this exact test
project against `ArgumentException`) — the generic form returns the exception instance so
`Reason`/`Offset` can be asserted, not just "something threw." `[ExpectedException]` is REMOVED
in MSTest 4.x (already adopted, Phase 1) — do not reach for it.

### `DbfFileBuilder` escape hatches (applies to every malformed-fixture test)
**Source:** `DbfToolsTests/Fixtures/DbfFileBuilder.cs:74-92` (`OverrideHeaderLen`,
`OverrideRecordLen`, `OverrideNumRecords`) and `:172-177` (`FlipByte`, static, returns a mutated
CLONE — source array never modified). Do not hand-author malformed bytes; every corruption case
in D-06's checklist maps onto one of these four hatches.

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `DbfTools/AssemblyInfo.cs` | config | — | First `[InternalsVisibleTo]` use in this repo — copy the standard BCL/MSDN pattern (given verbatim above), no in-repo precedent exists |
| `DbfTools/DbfFormatException.cs` | model/exception | — | First custom exception type in this repo — base on `System.IO.InvalidDataException` (BCL) per D-01's explicit design, not an in-repo analog |

## Metadata

**Analog search scope:** `DbfTools/`, `DbfToCsv/`, `Dbf2ClassGenerator/`, `DbfToolsTests/`
(entire solution — small enough for exhaustive direct reads rather than Glob/Grep discovery)
**Files scanned:** 16 read in full this session (`DbfReader.cs`, `DtDbfReader.cs`,
`DbfFieldReader.cs`, `Structs/DbfHeader.cs`, `Structs/FieldDescriptor.cs`, `Options.cs`,
`DbfTools.csproj`, `DbfToCsv.csproj`, `DbfToCsv/Program.cs`, `DbfFileBuilder.cs`,
`Dbf2ClassGenerator/Common.cs`, `DbfToolsTests.csproj`, `KnownDefectsTests.cs` (two ranges),
`OffsetSensitivityTests.cs`) plus CONTEXT.md/RESEARCH.md (already contain verified file:line
citations for every remaining site, e.g. `EdgeCaseTests.cs:146-158`, not independently re-read
here since RESEARCH.md's citations were produced by a live read this same phase).
**Pattern extraction date:** 2026-07-13
