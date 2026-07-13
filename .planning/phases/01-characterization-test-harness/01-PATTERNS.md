# Phase 1: Characterization Test Harness - Pattern Map

**Mapped:** 2026-07-13
**Files analyzed:** 13 (new + modified)
**Analogs found:** 13 / 13 (all have at least a role-match; several have no direct in-repo precedent because this phase is greenfield test infra — those are flagged in "No Analog Found" with the closest structural precedent used instead)

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `DbfToolsTests/DbfToolsTests.csproj` | config | — | itself (existing) | exact (in-place edit) |
| `DbfToolsTests/Fixtures/KnownGoodBytes.cs` | utility (test fixture data) | file-I/O (byte layout) | `DbfTools/Structs/DbfHeader.cs` + `FieldDescriptor.cs` | role-match (struct layout is the spec source, not a code pattern) |
| `DbfToolsTests/Fixtures/DbfFileBuilder.cs` | utility (test builder) | transform (spec → byte[]) | `DbfTools/DbfReader.cs` (inverse operation: byte[] → object) | partial match (mirror/inverse of parser) |
| `DbfToolsTests/DbfFileBuilderTests.cs` | test | transform/assert | `DbfToolsTests/DbfToolTests.cs` | role-match (only existing test file) |
| `DbfToolsTests/FieldTypeTests.cs` | test | CRUD (read + assert) | `DbfToolsTests/DbfToolTests.cs` | role-match |
| `DbfToolsTests/OffsetSensitivityTests.cs` | test | transform/assert (mutation test) | `DbfToolsTests/DbfToolTests.cs` | role-match |
| `DbfToolsTests/DeletedRecordTests.cs` | test | CRUD (read + assert) | `DbfToolsTests/DbfToolTests.cs` | role-match |
| `DbfToolsTests/DataTableReaderTests.cs` | test | CRUD (read + assert) | `DbfToolsTests/DbfToolTests.cs` | role-match |
| `DbfToolsTests/DbfFieldReaderTests.cs` | test | CRUD (read + assert) | `DbfToolsTests/DbfToolTests.cs` | role-match |
| `DbfToolsTests/EdgeCaseTests.cs` | test | CRUD (read + assert) | `DbfToolsTests/DbfToolTests.cs` | role-match |
| `DbfToolsTests/KnownDefectsTests.cs` | test | CRUD (read + assert) | `DbfToolsTests/DbfToolTests.cs` | role-match |
| `DbfToolsTests/DbfToolTests.cs` (modified) | test | CRUD (read + assert) | itself (existing) | exact (in-place edit) |
| `DbfToolsTests/IntegrationTests.cs` | test | file-I/O / event-driven (env-gated) | `DbfToolsTests/DbfToolTests.cs` | role-match |
| `DbfToolsTests/sample.cs` (modified) | model | — | itself (existing) | exact (in-place edit) |
| `DbfTools/DbfReader.cs` (modified — Defect A/B fixes) | service/parser | transform (byte[] → object via reflection) | itself (existing) | exact (in-place edit) |

## Pattern Assignments

### `DbfToolsTests/Fixtures/DbfFileBuilder.cs` (utility, transform)

**Analog:** `DbfTools/Structs/DbfHeader.cs`, `DbfTools/Structs/FieldDescriptor.cs`, and `DbfTools/DbfReader.cs` (as the inverse-operation reference — the builder must emit bytes this exact reader logic expects).

**Struct layout to emit against** (`DbfTools/Structs/DbfHeader.cs` lines 7-25):
```csharp
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]
public struct DBFHeader
{
    public byte version;
    public byte updateYear;
    public byte updateMonth;
    public byte updateDay;
    public Int32 numRecords;
    public Int16 headerLen;
    public Int16 recordLen;
    public Int16 reserved1;
    public byte incompleteTrans;
    public byte encryptionFlag;
    public Int32 reserved2;
    public Int64 reserved3;
    public byte MDX;
    public byte language;
    public Int16 reserved4;
}
```
Total: 32 bytes (verify with `Marshal.SizeOf(typeof(DBFHeader))` in the golden-bytes test per RESEARCH.md Pitfall 2).

**Field descriptor layout** (`DbfTools/Structs/FieldDescriptor.cs` lines 7-26):
```csharp
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]
public struct FieldDescriptor
{
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 11)]
    public string fieldName;
    public char fieldType;
    public Int32 address;
    public byte fieldLen;
    public byte count;
    public Int16 reserved1;
    public byte workArea;
    public Int16 reserved2;
    public byte flag;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 7)]
    public byte[] reserved3;
    public byte indexFlag;
}
```
Total: 32 bytes.

**Terminator/EOF convention** (from `DbfReader.cs:36`, `DtDbfReader.cs:35`): field descriptors end with `0x0D`; `br.PeekChar()` (not `PeekByte` — see Landmine below) is used to detect it. Records begin immediately at `header.headerLen` with a 1-byte delete flag (`0x20` normal / `0x2A` deleted), read via `recReader.ReadChar() == '*'` (`DbfReader.cs:61`).

**Field encoding rules the builder must replicate exactly, per field type** (from `DbfReader.cs:80-190` and `DtDbfReader.cs:106-177`):
- `'N'` — ASCII digit string, `field.fieldLen` bytes, right-justified per DBF convention; `field.count` = decimal places.
- `'C'` — ASCII string, `field.fieldLen` bytes, space-padded to width (parser does NOT space-pad on write — only the builder needs to pad).
- `'D'` — ASCII `YYYYMMDD`, exactly 8 bytes total (4+2+2).
- `'F'` — ASCII float string, `field.fieldLen` bytes.
- `'L'` — 1 byte, `'Y'`/`'N'` (parser checks only `== 'Y'` for true, `DbfReader.cs:185`, `DtDbfReader.cs:155`).
- `'T'` — 8 raw bytes: little-endian `Int32` Julian day + little-endian `Int32` milliseconds-since-midnight (see RESEARCH.md Pitfall 6 for the `ToJulianDayNumber` test-helper — NOT shared with production code, per D-03 circularity rule).

**Landmine — `BinaryReader.PeekChar()` decodes via Encoding (default UTF-8), not raw byte** (`DbfReader.cs:36`, `DtDbfReader.cs:35`, `DbfFieldReader.cs:35`): all fixture bytes (field names, padding, string field content) must stay in `0x00`-`0x7F` ASCII range or the parser can throw/misbehave outside the code path under test.

**Required escape hatches (D-03a)** — override `headerLen`/`recordLen`/`numRecords`, raw-byte injection, post-`Build()` mutation (e.g. `FlipByte(byte[] source, int index, byte newValue)`). See RESEARCH.md Pattern 2 for the full skeleton — reuse it as the starting shape; exact method names are at Claude's discretion per CONTEXT.md.

**Security note (RESEARCH.md V5):** `BuildToTempFile()` must generate its own filename via `Path.GetTempPath()` + `Guid.NewGuid()` — never accept a caller-supplied path fragment.

---

### `DbfToolsTests/Fixtures/KnownGoodBytes.cs` (utility, hand-authored oracle)

**No in-repo code analog** — this is a hand-typed `byte[]` literal, deliberately NOT derived from any existing code (D-03 circularity rule: the golden bytes must be independently correct, not generated by the builder or reverse-engineered from `sample.dbf`).

**Source of truth:** RESEARCH.md `## Architecture Patterns` → Pattern 1 already contains a complete, ready-to-use minimal 1-field/0-record golden `byte[]` (32-byte header + one 32-byte `'N'` field descriptor named `"ID"` + `0x0D` + `0x1A`), byte-verified against `Structs/DbfHeader.cs`/`Structs/FieldDescriptor.cs` and a live hex dump of `sample.dbf`. Copy that literal directly rather than re-deriving it.

---

### `DbfToolsTests/DbfFileBuilderTests.cs`, `FieldTypeTests.cs`, `DeletedRecordTests.cs`, `DataTableReaderTests.cs`, `DbfFieldReaderTests.cs`, `EdgeCaseTests.cs`, `KnownDefectsTests.cs`, `IntegrationTests.cs` (test, CRUD/transform-assert)

**Analog:** `DbfToolsTests/DbfToolTests.cs` (lines 1-18) — the only existing test file; establishes class/method shape and namespace convention.

**Imports pattern** (`DbfToolTests.cs` lines 1-3, `GlobalUsings.cs` line 1):
```csharp
using DbfTools;

namespace DbfToolsTests
{
    // MSTest attributes ([TestClass], [TestMethod], Assert.*) need NO explicit using —
    // global using Microsoft.VisualStudio.TestTools.UnitTesting; already lives in GlobalUsings.cs
```

**Core test shape (current, to be replaced with by-value assertions)** (`DbfToolTests.cs` lines 5-17):
```csharp
[TestClass]
public class DbfToolTests
{
    [TestMethod]
    public void TestReadDbf()
    {
        string dbfFile = @"d:\sample.dbf";
        List<Sample> result = DbfReader.ReadDbf<Sample>(dbfFile);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.Count > 0);
    }
}
```
Naming convention to follow: `[ComponentName]Tests` class, `Test[Action]` or descriptive `[Scenario]_[Expectation]` method names (RESEARCH.md's `DefectA_TimestampFieldConsumesZeroBytes_MisalignsSubsequentField` style for `KnownDefectsTests.cs`).

**TEST-08 fix for `DbfToolTests.cs` itself** — replace the hardcoded `@"d:\sample.dbf"` with an assembly-relative path (e.g. `Path.Combine(AppContext.BaseDirectory, "sample.dbf")`), and ensure `DbfToolsTests.csproj` copies `sample.dbf` to output (see csproj pattern below).

**Category-filter pattern for `IntegrationTests.cs`** (from RESEARCH.md, verified D-08/D-09 syntax — no existing in-repo analog, this is new):
```csharp
[TestClass]
public class IntegrationTests
{
    [TestCategory("Integration")]
    [TestMethod]
    public void RealAlohaTable_ParsesWithoutError()
    {
        string path = Environment.GetEnvironmentVariable("DBFTOOLS_ALOHA_PATH");
        if (string.IsNullOrEmpty(path))
        {
            Assert.Inconclusive("Set DBFTOOLS_ALOHA_PATH to run this test");
            return;
        }
        // ... exercise the real file, local-only, never committed
    }
}
```

**Exception-assertion pattern (MSTest 4.x)** — used wherever a `KnownDefects` or edge-case test asserts a throw (e.g. `DtDbfReader`'s `DuplicateNameException` latent crash, RESEARCH.md Pitfall 4):
```csharp
Assert.ThrowsExactly<FormatException>(() => SomeParsingCall());
```
Do NOT use `[ExpectedException]` or `Assert.ThrowsException` — both are removed in MSTest v4 (RESEARCH.md Pitfall 5).

**Mutation-test pattern for `OffsetSensitivityTests.cs`** (D-04 — no in-repo analog, new pattern):
```csharp
// Flip ONE byte in a known-good, heterogeneous (non-sentinel) fixture; assert divergence only.
var corrupted = DbfFileBuilder.FlipByte(knownGoodBytes, someOffset, newValue);
var actual = DbfReader.ReadDbf<SomeFixtureType>(WriteToTempFile(corrupted));
CollectionAssert.AreNotEqual(knownGoodResult, actual); // or Assert.AreNotEqual for scalar fields
// Do NOT pin the exact corrupted value — see D-04.
```

**`'C'`-field Trim() divergence (must be pinned, not fixed)** — `DbfReader.cs:124-125` trims; `DtDbfReader.cs:122` does not. `DataTableReaderTests.cs` and `FieldTypeTests.cs` need two separate expected-value constants for any padded `'C'` fixture (one trimmed, one not) rather than one shared constant.

---

### `DbfToolsTests/sample.cs` (model, modified — D-10)

**Analog:** itself (existing, lines 1-15).

**Current declaration:**
```csharp
public object ASD { get; set; }
```
**Finding to act on:** `ASD`'s DBF field type is `'M'` (Memo pointer), which NO switch arm in `DbfReader.cs` or `DtDbfReader.cs` handles — `property.SetValue` is never called for it regardless of declared CLR type. RESEARCH.md's Open Question #1 lays out three resolution options (type as `object` and pin-test it stays unset; remove the property; or add a minimal `'M'` raw-pointer read — flagged as scope-gray). Planner must pick one; Option 1 (leave `object`, pin null/unset behavior with an explicit comment) requires zero parser changes and is most consistent with D-01's "pin current behavior" framing.

---

### `DbfTools/DbfReader.cs` (modified — Defect A + Defect B fixes, applied AFTER harness is green per D-05)

**Analog:** itself; also cross-reference `DbfTools/DtDbfReader.cs` lines 145-152 for the correct `'T'` handling to mirror.

**Defect B fix location** (lines 70-76):
```csharp
PropertyInfo property = typeof(T).GetProperty(field.fieldName,
    BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
if (property == null)
{
    continue;   // BUG: skips to next field WITHOUT reading field.fieldLen bytes from recReader —
                // misaligns every subsequent field. Fix: read-and-discard the bytes before continuing.
}
```

**Defect A fix location** — the `switch (field.fieldType)` at lines 80-190 has cases for `'N'`, `'C'`, `'D'`, `'F'`, `'L'` only; no `'T'` case exists, so a `'T'` field reads (and thus advances) zero bytes. Add a `'T'` case that reads 8 bytes and mirrors `DtDbfReader.cs:145-151`'s Julian-day + milliseconds decode:
```csharp
case 'T': // Timestamp, 8 bytes - two Int32 LE: Julian day, then milliseconds since midnight
    long lDate = recReader.ReadInt32();
    var lTime = recReader.ReadInt32() * 10000L;
    var tsValue = julianToDateTime(lDate).AddTicks(lTime); // reuse or duplicate DtDbfReader's helper
    if (property.PropertyType == typeof(DateTime))
    {
        property.SetValue(record, tsValue, null);
    }
    break;
```
Note: `julianToDateTime` currently lives as a `private static` method in `DtDbfReader.cs` (lines 206-220) — since both are `partial class DbfReader` in the same `namespace DbfTools`, it is already callable from `DbfReader.cs` without duplication.

---

## Shared Patterns

### MSTest class/namespace convention
**Source:** `DbfToolsTests/DbfToolTests.cs`, `DbfToolsTests/GlobalUsings.cs`
**Apply to:** All 8 new test files.
```csharp
using DbfTools;               // and DbfTools.Structs / DbfToolsTests.Fixtures as needed

namespace DbfToolsTests
{
    [TestClass]
    public class SomethingTests
    {
        [TestMethod]
        public void Scenario_Expectation() { /* Arrange/Act/Assert */ }
    }
}
```
`GlobalUsings.cs` already provides `global using Microsoft.VisualStudio.TestTools.UnitTesting;` — no new using needed for MSTest attributes.

### File-existence + BinaryReader lifecycle pattern (do not change; pin as-is)
**Source:** `DbfTools/DbfReader.cs` lines 16-20, 22-26, 200-203; identical shape in `DtDbfReader.cs` and `DbfFieldReader.cs`.
```csharp
if (false == File.Exists(dbfFile)) { return records; /* or empty DataTable / ArrayList */ }
BinaryReader br = null;
try { br = new BinaryReader(File.OpenRead(dbfFile)); /* ... */ }
catch (Exception ex) { Console.WriteLine($"Broken: {ex.Message}"); } // DbfReader.cs swallows; DtDbfReader.cs rethrows; DbfFieldReader.cs swallows via empty catch-less finally
finally { if (br != null) br.Close(); }
```
**Apply to:** Every test that needs to characterize error-path behavior (`EdgeCaseTests.cs`, `KnownDefectsTests.cs`) — the three readers have genuinely DIFFERENT error-handling contracts (swallow-and-log, rethrow, swallow-silently) and this divergence itself must be pinned by value, not smoothed over.

### csproj package version bump (TEST-09)
**Source:** `DbfToolsTests/DbfToolsTests.csproj` lines 12-17 (existing block to edit in place).
```xml
<ItemGroup>
  <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.7.0" />
  <PackageReference Include="MSTest.TestAdapter" Version="4.3.2" />
  <PackageReference Include="MSTest.TestFramework" Version="4.3.2" />
  <PackageReference Include="coverlet.collector" Version="10.0.1" />
</ItemGroup>
```
**Apply to:** `DbfToolsTests.csproj` only. Also verify/add (TEST-08, sample.dbf copy-to-output):
```xml
<ItemGroup>
  <None Include="sample.dbf" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

### `[TestCategory]` CI exclusion (D-08)
**Source:** RESEARCH.md `## Code Examples` (new pattern, no in-repo precedent — first use in this codebase).
**Apply to:** `IntegrationTests.cs` only.
```csharp
[TestCategory("Integration")]
[TestMethod]
public void RealAlohaTable_ParsesWithoutError() { /* ... DBFTOOLS_ALOHA_PATH gate ... */ }
```
CI command: `dotnet test --filter "TestCategory!=Integration"`.

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `DbfToolsTests/Fixtures/DbfFileBuilder.cs` | utility | transform | No byte-emitting builder exists anywhere in the repo; RESEARCH.md's Pattern 2 skeleton is the reference to build from, using the struct layouts as the byte-offset spec. |
| `DbfToolsTests/Fixtures/KnownGoodBytes.cs` | utility (data) | file-I/O | Deliberately independent of all existing code per D-03; use RESEARCH.md's ready-made literal directly. |
| `DbfToolsTests/OffsetSensitivityTests.cs` | test | mutation/assert | No prior mutation-style test in this codebase; follow RESEARCH.md's `FlipByte` + `AreNotEqual` pattern above. |
| `DbfToolsTests/IntegrationTests.cs` | test | event-driven (env-gated) | No prior category-filtered/env-gated test in this codebase; follow the `[TestCategory("Integration")]` pattern above verbatim. |

## Metadata

**Analog search scope:** `DbfTools/`, `DbfToolsTests/` (entire repo — small codebase, exhaustive read rather than sampled search).
**Files scanned:** `DbfTools/DbfReader.cs`, `DbfTools/DtDbfReader.cs`, `DbfTools/DbfFieldReader.cs`, `DbfTools/Structs/DbfHeader.cs`, `DbfTools/Structs/FieldDescriptor.cs`, `DbfToolsTests/DbfToolTests.cs`, `DbfToolsTests/sample.cs`, `DbfToolsTests/GlobalUsings.cs`, `DbfToolsTests/DbfToolsTests.csproj`.
**Pattern extraction date:** 2026-07-13
