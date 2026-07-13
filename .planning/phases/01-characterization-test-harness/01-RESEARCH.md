# Phase 1: Characterization Test Harness - Research

**Researched:** 2026-07-13
**Domain:** Characterization testing (Feathers-style) of a byte-level binary parser; synthetic DBF fixture construction; MSTest 4.x upgrade; MSTest category-filtered CI exclusion
**Confidence:** HIGH

## Summary

This phase has no new external dependencies to evaluate — the "stack" question is really "which
version of MSTest, and does it still support the exact CLI/filter mechanics `TEST-10` requires."
Both are answered with HIGH confidence below by querying the live NuGet registry and Microsoft's
own MSTest v4 migration docs, not by trusting training-data version numbers (CONTEXT.md explicitly
flagged this as needing live verification).

The real work of this phase is architectural: build a `DbfFileBuilder` that can emit byte-correct
DBF files without reusing any of the logic it is validating (the bootstrap-circularity problem
D-03 already solved by decision), then use it to pin every current behavior of `DbfReader.ReadDbf<T>()`,
`DtDbfReader.ReadDbf()`, and `DbfFieldReader.ReadDbf()` before two real defects are fixed. Direct
hex inspection of the committed `DbfToolsTests/sample.dbf` (done in this research pass — see
`## Runtime State Inventory`-equivalent finding below) surfaced a **third, previously-unknown fact**
that changes how D-10 must be planned: `Sample.ASD` is not an unclassified ordinary field — its DBF
field-type byte is `'M'` (Memo), a type the parser has **zero** switch-case handling for in either
reader, and the file has no companion `.DBT` file. This is a materially different problem than "pick
the right CLR type" and is called out in `## Open Questions` below because it changes the shape of a
task, not just its research citation.

**Primary recommendation:** Use MSTest.TestFramework/TestAdapter **4.3.2** (verified current on
NuGet as of this research), Microsoft.NET.Test.Sdk **18.7.0**, coverlet.collector **10.0.1** — do
**not** set `EnableMSTestRunner`, `TestingPlatformDotnetTestSupport`, or a `global.json` `test.runner`
key, so `dotnet test --filter "TestCategory!=Integration"` continues to run in classic VSTest mode
exactly as D-07/D-08 require. Build `DbfFileBuilder` against the exact byte offsets in
`Structs/DbfHeader.cs` / `Structs/FieldDescriptor.cs`, verified in this research against both the
public dBASE III spec and a live hex dump of the committed fixture — the two agree byte-for-byte.

## Architectural Responsibility Map

This phase is a test-infrastructure phase, not a multi-tier application, so "tiers" are reframed as
the layers of the characterization harness itself:

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Emit byte-correct synthetic DBF files | `DbfFileBuilder` (test-only, in-memory) | — | Must NOT reuse `DbfTools` parsing code (D-03 circularity rule) — it is an independent byte emitter, proven once against a hand-authored golden fixture. |
| Parse DBF bytes into typed records | `DbfTools/DbfReader.cs` (`ReadDbf<T>()`) | `DbfTools/DtDbfReader.cs` (`ReadDbf()`→DataTable) | Production code under test — untouched by the harness except for the two D-05 defect fixes. |
| Assert per-field values | MSTest `[TestMethod]` bodies in `DbfToolsTests` | `[DataTestMethod]`/`[DataRow]` for parameterized field-type coverage | Test project only; never references builder internals from production code. |
| Prove offset-sensitivity | A dedicated mutation test (byte-flip + `AreNotEqual`) | `DbfFileBuilder` escape hatches (D-03a) | Needs the builder's raw-byte-injection/override hooks to deliberately corrupt a proven-good fixture. |
| Gate CI test selection | `[TestCategory("Integration")]` + `dotnet test --filter` | — | Pure MSTest/VSTest mechanism — no new tooling, no `.runsettings`, no custom attribute (per D-08). |
| Keep POS-derived paths out of git | `DBFTOOLS_ALOHA_PATH` env var (test project reads it, never writes it to a file) | — | Structural non-commit guarantee (D-09) — there is no file for git to ever pick up. |

## Standard Stack

### Core (test infrastructure — versions verified live against NuGet, 2026-07-13)

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| `MSTest.TestFramework` | **4.3.2** | Test attributes/assertions | `[VERIFIED: nuget.org registry]` — confirmed via `curl https://api.nuget.org/v3-flatcontainer/mstest.testframework/index.json`; 4.3.2 published 2026-07-13. Satisfies TEST-09 ("current 4.x line"). |
| `MSTest.TestAdapter` | **4.3.2** | VSTest-compatible test discovery/execution | `[VERIFIED: nuget.org registry]` — same query against `mstest.testadapter`. Nuspec inspected directly (`mstest.testadapter.4.3.2.nuspec`): its dependency groups list `.NETFramework4.6.2`, `net8.0`, `net9.0` — this is the primary-source confirmation of D-06's "MSTest 4.x's floor is net462" claim, not an inference. |
| `Microsoft.NET.Test.Sdk` | **18.7.0** | VSTest host/runner infrastructure | `[VERIFIED: nuget.org registry]` — published 2026-06-23. Required explicitly: per Microsoft's own v3→v4 migration doc, `MSTest.Sdk` (the project-SDK form, **not** used here per D-07) stopped auto-referencing this package under MTP mode — the plain `PackageReference` form used by this project's classic csproj still needs it listed explicitly, which the existing `.csproj` already does. |
| `coverlet.collector` | **10.0.1** | Code coverage collection during `dotnet test` | `[VERIFIED: nuget.org registry]` — published 2026-05-18. Existing repo pins 3.2.0 (stale, per CONTEXT.md D-06). |

### Do NOT add

| Thing | Why not |
|-------|---------|
| `<Project Sdk="MSTest.Sdk">` | D-07 — defaults to Microsoft.Testing.Platform (MTP), which changes `dotnet test --filter` to `dotnet test -- --filter` and complicates Phase 3's two-OS CI matrix. |
| `EnableMSTestRunner=true` / `TestingPlatformDotnetTestSupport=true` (MSBuild properties) | `[VERIFIED: learn.microsoft.com, fetched directly this session]` — `TestingPlatformDotnetTestSupport` defaults to `false` specifically "for backward-compatibility reasons." Leaving it unset (the current, do-nothing state) is what keeps `dotnet test` in pure VSTest mode. Setting either property is what would break D-08's filter syntax — this is an explicit **do-not-touch**, not an oversight to fix. |
| `global.json` with a `"test": { "runner": ... }` key | `[VERIFIED: repo inspection]` — no `global.json` exists in this repo today (confirmed via `Glob`). Its absence is load-bearing: .NET 10 SDK's new MTP-native `dotnet test` mode is opt-in via exactly this key. The installed SDK on this machine is 10.0.301 (confirmed via `dotnet --list-sdks`), so this is not a hypothetical — creating a `global.json` for unrelated reasons later must not add this key. |
| Stryker.NET / any source-mutation testing tool | Rejected in CONTEXT.md D-04 — targets source mutants, not fixture-byte corruption; wrong tool for the offset-sensitivity proof this phase needs. |
| A third-party DBF reader (NDbfReader, DbfDataReader) as an oracle | Rejected in CONTEXT.md D-03 — adds an unvetted test-only dependency and its own format quirks produce false negatives; the hand-authored golden byte fixture is the chosen oracle instead. |

**Installation (bump existing `PackageReference` versions in `DbfToolsTests/DbfToolsTests.csproj`):**
```xml
<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.7.0" />
<PackageReference Include="MSTest.TestAdapter" Version="4.3.2" />
<PackageReference Include="MSTest.TestFramework" Version="4.3.2" />
<PackageReference Include="coverlet.collector" Version="10.0.1" />
```

**Version verification performed this session (not deferred to plan time):**
```
curl -s https://api.nuget.org/v3-flatcontainer/mstest.testframework/index.json   -> latest listed: 4.3.2
curl -s https://api.nuget.org/v3-flatcontainer/mstest.testadapter/index.json     -> latest listed: 4.3.2
curl -s https://api.nuget.org/v3-flatcontainer/microsoft.net.test.sdk/index.json -> latest listed: 18.7.0
curl -s https://api.nuget.org/v3-flatcontainer/coverlet.collector/index.json     -> latest listed: 10.0.1
```
CONTEXT.md's D-06 flagged this exact check as mandatory before planning ("PLANNER MUST PIN EXACT
VERSIONS at plan time by checking the live feed") — it has been done here; the planner does not need
to re-run it unless significant time has passed before execution.

## Package Legitimacy Audit

All four packages are first-party Microsoft/`dotnet` publications on the official NuGet.org registry
(not a third-party or npm/PyPI ecosystem, so the `gsd-tools package-legitimacy` seam — built for
npm/PyPI/crates slopsquatting detection — does not apply; NuGet verification was done directly
against `api.nuget.org` instead, which is the authoritative registry for this ecosystem).

| Package | Registry | Publisher | Source Repo | Verdict | Disposition |
|---------|----------|-----------|--------------|---------|-------------|
| `MSTest.TestFramework` | nuget.org | Microsoft | github.com/microsoft/testfx | OK | Approved |
| `MSTest.TestAdapter` | nuget.org | Microsoft | github.com/microsoft/testfx | OK | Approved |
| `Microsoft.NET.Test.Sdk` | nuget.org | Microsoft | github.com/microsoft/vstest | OK | Approved |
| `coverlet.collector` | nuget.org | .NET Foundation / coverlet-coverage | github.com/coverlet-coverage/coverlet | OK | Approved |

**Packages removed due to [SLOP] verdict:** none.
**Packages flagged as suspicious [SUS]:** none.

No new runtime dependency is added to the `DbfTools` library itself in this phase — only test-project
tooling versions change. `DbfFileBuilder` is hand-written, not a package.

## Architecture Patterns

### System Architecture Diagram

```
                    ┌───────────────────────────────────────────┐
                    │      DbfFileBuilder (test-only, D-03)      │
                    │  fluent: .WithHeader().WithField().        │
                    │  WithRecord().Build() -> byte[]/MemoryStream│
                    │  + escape hatches (D-03a): override header │
                    │  fields, inject raw bytes, mutate post-Build│
                    └───────────────┬─────────────────────────────┘
                                    │ proven ONCE against a hand-authored
                                    │ hex-literal golden byte[] (breaks
                                    │ builder/parser circularity, D-03)
                                    ▼
                    ┌───────────────────────────────────────────┐
                    │   temp-file convenience (D-03b)            │
                    │   builder.Build() -> File.WriteAllBytes()  │
                    │   -> path string (cleanup in TestCleanup)  │
                    └───────────────┬─────────────────────────────┘
                                    │ path string (ReadDbf<T> takes a
                                    │ path, not a stream — D-03b)
                    ┌───────────────┼─────────────────────────────┐
                    ▼               ▼                             ▼
        ┌───────────────────┐ ┌──────────────────┐  ┌──────────────────────┐
        │ DbfReader          │ │ DbfReader          │  │ DbfFieldReader        │
        │ .ReadDbf<T>(path)  │ │ .ReadDbf(path)      │  │ .ReadDbf(path)        │
        │  -> List<T>        │ │  -> DataTable       │  │  -> ArrayList +       │
        │  (reflection map)  │ │  (typed columns)    │  │     Min/MaxValues     │
        └─────────┬──────────┘ └─────────┬───────────┘  └───────────┬──────────┘
                  │                       │                          │
                  ▼                       ▼                          ▼
        ┌───────────────────────────────────────────────────────────────────┐
        │              MSTest assertions — per-FIELD VALUE (TEST-02)         │
        │  Assert.AreEqual(expectedCustNo, record.CUST_NO)  (not IsNotNull)  │
        │  [TestCategory("KnownDefects")] pins CURRENT (pre-fix) behavior    │
        │  Mutation test: flip 1 byte -> Assert.AreNotEqual(knownGood, actual)│
        └───────────────────────────────────────────────────────────────────┘
                                    │
                                    ▼
        ┌───────────────────────────────────────────────────────────────────┐
        │  [TestCategory("Integration")] real-Aloha tests (opt-in, local)    │
        │  path from DBFTOOLS_ALOHA_PATH env var (D-09 — never a file)       │
        │  dotnet test --filter "TestCategory!=Integration"  excludes these  │
        │  at DISCOVERY in CI (D-08) — nothing runs, nothing reports         │
        └───────────────────────────────────────────────────────────────────┘
```

### Recommended Project Structure

```
DbfToolsTests/
├── DbfToolsTests.csproj          # bumped package versions (see Standard Stack)
├── GlobalUsings.cs                # unchanged — MSTest global using already present
├── Fixtures/
│   ├── DbfFileBuilder.cs          # the fluent builder (TEST-01) — internal, test-only
│   └── KnownGoodBytes.cs          # the ONE hand-authored hex-literal byte[] (D-03)
├── DbfFileBuilderTests.cs         # DbfFileBuilder_MatchesKnownGoodBytes (proves the builder itself)
├── FieldTypeTests.cs              # per-DBF-type value assertions (TEST-02): N, C, D, F, L, T
├── OffsetSensitivityTests.cs      # the mutation test (TEST-03 / roadmap criterion #2, D-04)
├── DeletedRecordTests.cs          # TEST-04
├── DataTableReaderTests.cs        # TEST-05 (DtDbfReader path, including 'C' non-Trim divergence)
├── DbfFieldReaderTests.cs         # TEST-06 (Min/MaxValues)
├── EdgeCaseTests.cs               # TEST-07 (empty table, boundary numerics, padded strings, bad dates)
├── KnownDefectsTests.cs           # D-02 — explicit method names + comments tying each to its fix
├── DbfToolTests.cs                # existing file — TEST-08 fix (resolve sample.dbf relative to assembly)
├── IntegrationTests.cs            # TEST-10/TEST-11 — [TestCategory("Integration")], DBFTOOLS_ALOHA_PATH
├── sample.cs                      # D-10 — Sample.ASD retyped per the Memo-field finding (see Open Questions)
└── sample.dbf                     # existing committed fixture — copied to output dir (already is, via SDK glob)
```

`DbfToolsTests.csproj` already has no explicit `<None Include="sample.dbf">`/`CopyToOutputDirectory`
entry — SDK-style projects glob-include non-code files by default, but **copy-to-output is NOT
implied by inclusion**. Verify (do not assume) that `sample.dbf` actually lands next to the test DLL;
if it doesn't, add:
```xml
<ItemGroup>
  <None Include="sample.dbf" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```
This is exactly what TEST-08 requires and is the kind of thing that silently "looks done" without it.

### Pattern 1: The bootstrap-breaking golden fixture (D-03)

**What:** One `byte[]` literal, hand-typed and hand-verified against the struct layouts (not
generated by the builder, not derived from `sample.dbf`), used in exactly one test:
`DbfFileBuilder_MatchesKnownGoodBytes`.

**When to use:** Once, to prove the builder before trusting it for every other fixture.

**Example (verified byte offsets — see Code Examples section for the full byte-layout table this is
built from):**
```csharp
// A minimal 1-field, 0-record DBF: 32-byte header + one 32-byte field descriptor
// ('N' type, "ID", len 4) + 0x0D terminator + 0x1A EOF. Every byte below is hand-derived
// from Structs/DbfHeader.cs and Structs/FieldDescriptor.cs — this is the oracle, not the SUT.
private static readonly byte[] KnownGoodMinimalDbf = new byte[]
{
    // --- 32-byte header ---
    0x03,                   // version: dBASE III, no memo
    0x00, 0x01, 0x01,       // updateYear/Month/Day (arbitrary, non-zero to avoid sentinel data)
    0x00, 0x00, 0x00, 0x00, // numRecords (Int32 LE) = 0
    0x41, 0x00,             // headerLen (Int16 LE) = 65 (32 + 32 + 1)
    0x05, 0x00,             // recordLen (Int16 LE) = 5 (1 delete flag + 4-byte 'N' field)
    0x00, 0x00,             // reserved1
    0x00, 0x00,             // incompleteTrans, encryptionFlag
    0x00, 0x00, 0x00, 0x00, // reserved2
    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // reserved3 (Int64)
    0x00,                   // MDX
    0x00,                   // language
    0x00, 0x00,             // reserved4
    // --- field descriptor: "ID" ---
    (byte)'I', (byte)'D', 0,0,0,0,0,0,0,0,0, // fieldName, 11 bytes, null-padded
    (byte)'N',              // fieldType
    0x00, 0x00, 0x00, 0x00, // address (unused on disk)
    0x04,                   // fieldLen = 4
    0x00,                   // count (decimal places) = 0
    0x00, 0x00,             // reserved1
    0x00,                   // workArea
    0x00, 0x00,             // reserved2
    0x00,                   // flag
    0x00,0x00,0x00,0x00,0x00,0x00,0x00, // reserved3 (7 bytes)
    0x00,                   // indexFlag
    // --- terminator + EOF ---
    0x0D,
    0x1A
};
```

### Pattern 2: Fluent builder with required escape hatches (D-03a)

**What:** `DbfFileBuilder` must support both the "happy path" (compute headerLen/recordLen/offsets
correctly) and deliberate corruption for the offset-sensitivity test and Phase 2's future
`DbfFormatException` fixtures.

**Example skeleton (exact method names are Claude's discretion per CONTEXT.md):**
```csharp
internal sealed class DbfFileBuilder
{
    private readonly List<(string Name, char Type, byte Len, byte DecimalCount)> _fields = new();
    private readonly List<(bool Deleted, object[] Values)> _records = new();
    private byte _version = 0x03;
    private short? _headerLenOverride;   // escape hatch: force a wrong headerLen
    private short? _recordLenOverride;   // escape hatch: force a wrong recordLen
    private int? _numRecordsOverride;    // escape hatch: force a wrong numRecords

    public DbfFileBuilder WithField(string name, char type, byte len, byte decimalCount = 0) { /* ... */ return this; }
    public DbfFileBuilder WithRecord(bool deleted, params object[] values) { /* ... */ return this; }
    public DbfFileBuilder OverrideHeaderLen(short value) { _headerLenOverride = value; return this; }
    public DbfFileBuilder OverrideRecordLen(short value) { _recordLenOverride = value; return this; }
    public byte[] Build() { /* compute real offsets unless overridden; emit bytes */ throw new NotImplementedException(); }
    public string BuildToTempFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.dbf");
        File.WriteAllBytes(path, Build());
        return path; // caller (TestCleanup / try-finally) deletes it
    }
    /// <summary>Post-Build byte mutation escape hatch, for the offset-sensitivity/corruption tests.</summary>
    public static byte[] FlipByte(byte[] source, int index, byte newValue)
    {
        var copy = (byte[])source.Clone();
        copy[index] = newValue;
        return copy;
    }
}
```

### Pattern 3: Characterization test pins CURRENT (buggy) behavior, then is updated after the fix (D-01/D-05)

**What:** Before Defect A ('T' case missing) is fixed, a fixture containing a 'T' field pins
whatever the parser CURRENTLY does — which, per D-05's own analysis, is that the 'T' field consumes
zero bytes and every subsequent field in that record reads from the wrong offset. That means the
"current behavior" for a record with a trailing field after a 'T' field is a **wrong value**, and the
characterization test must assert that wrong value (not skip the field) to be a true regression net.

**Example (illustrative shape, not exact production code):**
```csharp
[TestCategory("KnownDefects")]
[TestMethod]
public void DefectA_TimestampFieldConsumesZeroBytes_MisalignsSubsequentField()
{
    // Comment ties this test to its fix: resolved when DbfReader.cs adds a 'T' case (Defect A).
    var path = new DbfFileBuilder()
        .WithField("TS", 'T', 8)
        .WithField("TAG", 'C', 4)
        .WithRecord(deleted: false, /* ts */ SomeKnownDateTime, /* tag */ "ABCD")
        .BuildToTempFile();

    var result = DbfReader.ReadDbf<TimestampFixture>(path);

    // PRE-FIX pinned value: TAG reads the bytes that "TS" should have consumed, NOT "ABCD".
    Assert.AreNotEqual("ABCD", result[0].TAG);
    // After the D-05 fix lands, this test is rewritten to assert TAG == "ABCD" and a new
    // positive assertion is added for the TS field's correctly-parsed DateTime value.
}
```

### Anti-Patterns to Avoid

- **Sentinel/repeating fixture data:** `"0000"`, `"AAAA"`, or an all-zero record defeats D-04's
  offset-sensitivity proof — a parser reading the wrong bytes still produces the "expected" value.
  Every fixture record must use heterogeneous, distinct, non-zero values per field (TEST-03).
- **Pinning the exact corrupted output** in the mutation test: couples the test to incidental byte
  layout. Use `Assert.AreNotEqual(knownGood, actual)`, per D-04.
- **Reusing `DbfFileBuilder`'s own offset-computation logic to validate itself:** that is exactly the
  circularity D-03 exists to prevent. The golden-bytes test must be independent.
- **Testing only through `ReadDbf<T>()`:** TEST-05/TEST-06 require the *same* fixtures to also be
  fed through `DtDbfReader.ReadDbf()` and `DbfFieldReader.ReadDbf()` — the divergences between
  readers (e.g., `'C'` field `Trim()` behavior) are real, current behavior to pin, not bugs to fix.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|--------------|-----|
| Parameterized per-field-type test cases | A hand-rolled loop over test data | `[DataTestMethod]` + `[DataRow(...)]` (MSTest, already a transitive dependency) | Gives named, individually-reportable test results per field type/value instead of one opaque loop; standard MSTest idiom, zero extra dependency. |
| Asserting collection/byte-array equality | Manual `for` loop comparing bytes | `CollectionAssert.AreEqual` (MSTest, byte[] included) | Built into `MSTest.TestFramework`; produces a useful diff message on failure instead of a bare `false`. |
| CI category exclusion | A custom `SkippableFact`-style attribute or `.runsettings` `TestCaseFilter` | `[TestCategory("Integration")]` + `dotnet test --filter "TestCategory!=Integration"` | D-08's own rejection list — bespoke skip logic and `.runsettings` indirection were explicitly considered and rejected for this exact reason. |
| DBF byte-level correctness oracle | A third-party DBF parsing NuGet package used "just to cross-check" | The hand-authored golden `byte[]` (D-03) | Already rejected in CONTEXT.md — an external library's own format quirks/interpretation choices would produce false negatives, and it's a test-only dependency to vet for zero benefit. |

**Key insight:** This phase's domain (byte-level format fixtures) has no mature off-the-shelf
library that fits — the deliberate choice (D-03) is to hand-build the one artifact that must be
independently correct (the golden bytes) and mechanically derive everything else from a
now-trusted builder. Do not reach for a package to shortcut this; the whole point of the phase is
that nothing here is trusted yet.

## Common Pitfalls

### Pitfall 1: `BinaryReader.PeekChar()` decodes with the reader's Encoding — not raw bytes

**What goes wrong:** `DbfReader.cs`/`DtDbfReader.cs`/`DbfFieldReader.cs` all use
`while (13 != br.PeekChar())` to detect the field-descriptor terminator. `BinaryReader.PeekChar()`
decodes the next byte(s) using the reader's `Encoding` (UTF-8 by default when constructed as
`new BinaryReader(stream)` with no explicit encoding). A byte >= 0x80 read as a lead byte of a
multi-byte UTF-8 sequence can throw `ArgumentException`/`DecoderFallbackException`, or `PeekChar()`
can return `-1` at end-of-stream and the loop condition `13 != -1` is still true — an infinite-ish
loop reading empty buffers (already flagged in `CONCERNS.md`).

**Why it happens:** `PeekChar()` is a text-decoding API, not a byte-peek API; it's being used here as
if it were `PeekByte()`, which .NET's `BinaryReader` does not have.

**How to avoid:** The builder's field-name bytes and any header padding bytes used in fixtures must
stay in the 0x00–0x7F range (this is naturally true anyway, since TEST-11/PROJECT.md already mandate
ASCII-only fixture data) so this landmine is not tripped **by the fixtures themselves**. Do not try to
fix `PeekChar()`'s behavior in this phase — that is bounds-checking work explicitly deferred to
Phase 2 (API-04). This phase's job is only to make sure the fixtures don't accidentally exercise the
bug in a way that produces a flaky/misleading characterization test.

**Warning signs:** A fixture-construction test hangs or throws `ArgumentException` from inside
`BinaryReader` internals rather than from parser logic — check for a non-ASCII byte leaking into a
field-descriptor region.

### Pitfall 2: `GCHandle`/`Marshal.PtrToStructure` round-trip requires EXACT byte count, no more, no less

**What goes wrong:** `Marshal.PtrToStructure(handle.AddrOfPinnedObject(), typeof(DBFHeader))` reads
exactly `Marshal.SizeOf(typeof(DBFHeader))` bytes (32) from the pinned buffer. If the builder emits a
header buffer even one byte short (e.g. an off-by-one in the golden fixture), `Marshal.PtrToStructure`
does not throw a clean "wrong size" error — it silently reads adjacent/garbage memory in unmanaged
interop scenarios, or (more commonly, since the buffer here is always exactly `br.ReadBytes(N)`-sized
by construction) `br.ReadBytes` simply returns fewer bytes than expected and the struct's trailing
fields marshal from zeroed padding, producing an incorrect-but-not-obviously-wrong header.

**Why it happens:** `[StructLayout(LayoutKind.Sequential, Pack = 1)]` + `Marshal.PtrToStructure`
trusts the caller's buffer size implicitly; there is no runtime length check against
`Marshal.SizeOf`.

**How to avoid:** The golden fixture (Pattern 1) and every builder-emitted header/descriptor must be
counted byte-for-byte against `Marshal.SizeOf(typeof(DBFHeader))` (32) and
`Marshal.SizeOf(typeof(FieldDescriptor))` (32) respectively — verified in this research by manual
byte-count of the struct definitions (see Code Examples' byte-layout table) and cross-checked against
a live hex dump of `sample.dbf`'s header/first field descriptor, which land at the exact expected
offsets (0x20 for the first field descriptor, 0x160/352 for the terminator). Add an assertion in
`DbfFileBuilder_MatchesKnownGoodBytes` that the emitted header is exactly 32 bytes and each field
descriptor is exactly 32 bytes, as a cheap early-failure signal distinct from the full byte-equality
check.

**Warning signs:** A test asserting a header property (e.g. `recordLen`) reads a value that's plausible
but wrong (off by a byte-shift amount) rather than obviously garbage — classic silent-misalignment
signature.

### Pitfall 3: `'C'` field `Trim()` divergence between `ReadDbf<T>()` and `DtDbfReader.ReadDbf()` is REAL, must be pinned as-is

**What goes wrong:** `DbfReader.cs:124-125` calls `.Trim()` on decoded string values;
`DtDbfReader.cs:122` does not. A fixture with a padded string field (`"ABC       "`, DBF fields are
fixed-width and space-padded) will correctly assert `"ABC"` via `ReadDbf<T>()` but must assert
`"ABC       "` (untrimmed, with trailing spaces) via the DataTable path — using the same source bytes.
Planning a single shared "expected string value" constant for both paths will produce one path's test
being subtly wrong.

**Why it happens:** The two readers were extended independently at different times with no shared
string-decoding helper.

**How to avoid:** Fixtures/tests that exercise both readers against the same bytes need **two**
separate expected-value constants for any `'C'` field with padding: one trimmed, one not. Flagged
explicitly in CONTEXT.md's `<code_context>` — do not "fix" this divergence in this phase; TEST-05 and
TEST-02 both require it pinned as current, real behavior.

### Pitfall 4: `DtDbfReader`'s `'N'` column-type inference has a genuine latent crash, not just a style issue

**What goes wrong:** `DtDbfReader.cs:56-58` — for an `'N'` field descriptor with `count == 0` (no
decimal places) where the **sampled first-record value happens to contain a `"."`** (e.g. because
`field.count` says integer but the actual on-disk bytes contain a decimal point — a real, if unusual,
malformed-but-parseable case), **neither** `if` branch assigns `col`:
```csharp
if (field.count > 0) col = new DataColumn(field.fieldName, typeof(decimal));
if (field.count == 0 && number.IndexOf(".") == -1) col = new DataColumn(field.fieldName, typeof(long));
```
`col` still holds the *previous* iteration's `DataColumn` object. `dt.Columns.Add(col)` then attempts
to add the same `DataColumn` instance under the wrong field name — `DataTable` throws
`DuplicateNameException` (or an `ArgumentException` about the column already belonging to another
table, depending on exact state) at that call, crashing `ReadDbf()` entirely for the whole file.

**Why it happens:** The type-inference logic samples one record's raw string value to disambiguate
`long` vs `decimal` for an `'N'` field, but the two `if` conditions aren't exhaustive — the pathological
case falls through both.

**How to avoid:** This is a `KnownDefects`-category candidate per D-02 ("expected to grow during
implementation" — this exact example was pre-identified in CONTEXT.md's `<code_context>`). Build a
fixture that deliberately triggers it (an `'N'` field, `count == 0`, whose first record's raw bytes
contain a `.`) and pin the crash (`Assert.ThrowsExactly<DuplicateNameException>(...)` or whatever the
actual thrown type turns out to be — verify empirically, don't assume) as current behavior. Do not fix
it in this phase unless it's trivial and clearly in-domain per D-02's triage rule; more likely this is
a Phase 2 `DbfFormatException`-era fix.

### Pitfall 5: MSTest 4.x source-breaking changes hit exactly the small footprint this phase touches

**What goes wrong:** `[VERIFIED: learn.microsoft.com, fetched directly this session]` — MSTest v4 is
**not binary-compatible** with v3/v2.2.10, and removes: `[ExpectedException]` (use
`Assert.ThrowsExactly<T>(() => ...)`), `Assert.ThrowsException` (deprecated API, fully removed),
`ClassCleanupBehavior.EndOfClass` (class cleanup now only runs at end-of-class, this enum member is
gone), `TestContext.Properties` type changes from `IDictionary` to `IDictionary<string,object>`
(`.Contains` → `.ContainsKey`). None of these appear in the current single test
(`DbfToolTests.cs`), so the existing test needs no migration — but every **new** test written in this
phase that asserts a thrown exception (the mutation test's future Phase-2 sibling, and
`KnownDefectsTests` for Pitfall 4 above) must use `Assert.ThrowsExactly<T>`, never `[ExpectedException]`
or `Assert.ThrowsException`, from the start.

**Why it happens:** Straightforward version-upgrade breaking-change surface; relevant here because
this phase is simultaneously upgrading the framework AND writing the first tests that would have used
the removed APIs.

**How to avoid:** Standardize on `Assert.ThrowsExactly<TException>(() => /* action */)` for any
exception-asserting test written in this phase (there may be a small number, e.g. around
`DateTime`'s `ArgumentOutOfRangeException` for invalid dates in TEST-07's edge cases, if that's
asserted directly rather than via the parser's internal catch).

**Warning signs:** A compile error referencing `ExpectedExceptionAttribute` or `ThrowsException` not
existing — the fix is mechanical (swap to `ThrowsExactly`), not a design problem.

### Pitfall 6: The `'T'` (timestamp) 8-byte encoding is Julian-day-plus-milliseconds, not a simple date format

**What goes wrong:** `[CITED: dbase.com/vfphelp.com format docs, cross-checked against
DtDbfReader.cs's existing correct implementation]` — a `'T'` field is 8 raw bytes: a little-endian
`Int32` Julian day number (`sys(1)`-style, days since a fixed epoch — NOT `YYYYMMDD`), followed by a
little-endian `Int32` milliseconds-since-midnight. `DtDbfReader.cs:149-151` already implements this
correctly (`julianToDateTime(lDate).AddTicks(lTime)` where `lTime = recReader.ReadInt32() * 10000L` —
converting milliseconds to .NET's 100ns ticks). Building a `'T'` fixture by hand requires computing the
correct Julian day integer for a chosen calendar date, not just writing `YYYYMMDD` ASCII digits (that
encoding is what `'D'` fields use, not `'T'`).

**Why it happens:** Two different DBF field types encode "a date" in incompatible binary shapes; easy
to reuse the `'D'`-field mental model by mistake when hand-authoring `'T'` fixture bytes.

**How to avoid:** When constructing a `'T'` fixture record, either (a) reuse `DtDbfReader.cs`'s own
`julianToDateTime` math inverted (compute Julian day from a `DateTime`) as a **test-helper-only**
function (not shared production code — this is fixture generation, not parsing, so it doesn't violate
the D-03 circularity concern), or (b) hand-derive one specific known Julian day number for a fixed
test date and hard-code it, documenting the source date. Do not attempt to encode a `'T'` field as
ASCII digits — it is binary, unlike every other DBF field type except the header/descriptor
themselves.

**Reference conversion (Julian Day Number for the Gregorian calendar), matching the parser's own
`julianToDateTime`:**
```csharp
// Test-helper only — inverse of DtDbfReader.julianToDateTime. Not shared with production code.
private static int ToJulianDayNumber(int year, int month, int day)
{
    int a = (14 - month) / 12;
    int y = year + 4800 - a;
    int m = month + 12 * a - 3;
    return day + (153 * m + 2) / 5 + 365 * y + y / 4 - y / 100 + y / 400 - 32045;
}
```

### Pitfall 7: `Sample.ASD` is a Memo field (`'M'`) — a type the parser cannot handle at all (D-10 scope discovery)

See `## Open Questions` — this is significant enough to warrant its own section, not just a pitfall
entry, but is cross-referenced here because it is fundamentally a "the code does something you don't
expect" finding, discovered by hex-dumping the actual committed fixture in this research pass.

## Code Examples

### DBF binary layout — verified byte-for-byte from two independent sources

`[VERIFIED: direct hex dump of DbfToolsTests/sample.dbf, this session]` cross-checked against
`[CITED: dbase.com/Knowledgebase/INT/db7_file_fmt.htm and independent-software.com/dbase-dbf-dbt-file-format.html]`.
Both agree exactly with `Structs/DbfHeader.cs` and `Structs/FieldDescriptor.cs`.

**Header (32 bytes, offsets in decimal):**
| Offset | Size | Field | `sample.dbf`'s actual value |
|---|---|---|---|
| 0 | 1 | version | `0xF5` — FoxPro 2.x **with memo** (explains the `'M'` field — see Open Questions) |
| 1-3 | 3 | updateYear/Month/Day | `0x6C 0x04 0x05` → 2008-04-05 |
| 4-7 | 4 (Int32 LE) | numRecords | `0x32 00 00 00` = 50 |
| 8-9 | 2 (Int16 LE) | headerLen | `0x61 0x01` = 353 = 32 + (10 fields × 32) + 1 terminator ✓ |
| 10-11 | 2 (Int16 LE) | recordLen | `0xB3 0x00` = 179 = 1 (delete flag) + sum of all 10 field lengths ✓ |
| 12-13 | 2 | reserved1 | `0x00 0x00` |
| 14 | 1 | incompleteTrans | `0x00` |
| 15 | 1 | encryptionFlag | `0x00` |
| 16-19 | 4 | reserved2 | zero |
| 20-27 | 8 | reserved3 | zero |
| 28 | 1 | MDX | `0x00` |
| 29 | 1 | language (codepage driver) | `0x03` = Windows ANSI / CP1252 — **direct evidence** the library's hardcoded ASCII assumption (out of scope this milestone per PROJECT.md) is provably wrong for this exact committed file, not just a theoretical risk |
| 30-31 | 2 | reserved4 | zero |

**Field descriptor (32 bytes each, 10 present in `sample.dbf`, starting at offset 32):**
| Field | Type | Len | Notes |
|---|---|---|---|
| CUST_NO | `N` | 20 | matches `Sample.CUST_NO` (`int`) |
| NAME | `C` | 30 | |
| STREET | `C` | 30 | |
| CITY | `C` | 15 | |
| STATE_PROV | `C` | 20 | |
| ZIP_PST_CD | `C` | 10 | |
| COUNTRY | `C` | 20 | |
| PHONE | `C` | 15 | |
| FRST_CNTCT | `D` | 8 | matches `Sample.FRST_CNTCT` (`DateTime`) |
| **ASD** | **`M`** | **10** | **Memo pointer field — see Open Questions. No `'M'` case exists anywhere in the parser.** |

Terminator `0x0D` confirmed at byte offset 352 (`32 + 10×32`); first record's delete-flag byte (`0x20`,
not deleted) confirmed immediately after at offset 353 — matching `headerLen` exactly.

### `[TestCategory]` filtering (TEST-10/D-08) — exact syntax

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
        // ... exercise the real file, local-only, never committed (D-09/TEST-11)
    }
}
```
CI invocation (verified this session to still route to classic VSTest mode, not MTP, given no
`global.json`/`EnableMSTestRunner` is set):
```bash
dotnet test --filter "TestCategory!=Integration"
```

### `Assert.ThrowsExactly` (MSTest 4.x — replaces the removed `[ExpectedException]`/`ThrowsException`)

```csharp
Assert.ThrowsExactly<FormatException>(() => SomeParsingCall());
```

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|---------------|--------|
| MSTest 2.2.10 (`[TestMethod]`, `Assert.ThrowsException`, `[ExpectedException]`) | MSTest 4.3.2 (`Assert.ThrowsExactly<T>`, no `[ExpectedException]`) | MSTest v3 (2023) removed `[ExpectedException]`'s recommendation in favor of `ThrowsExactly`; v4 (2026) removed it outright | Any new exception-asserting test in this phase must use the v4 API from the start — see Pitfall 5. |
| `dotnet test` was VSTest-only | `dotnet test` has two modes (VSTest default, opt-in MTP via `global.json`) since .NET 10 SDK | .NET 10 SDK (installed on this machine: `10.0.301`) | Confirmed this repo has no `global.json`, so the default (VSTest) mode applies — D-07/D-08's filter syntax is unaffected, but this is now an explicit fact to preserve, not an assumption. |
| Test-only smoke assertion (`IsNotNull`/`Count > 0`) | Per-field value assertion via synthetic fixtures | This phase, by design | The entire point of TEST-02/TEST-03 — this row exists to make explicit that "current approach" for *this specific codebase* only becomes current once this phase ships. |

**Deprecated/outdated:**
- `[ExpectedException]` and `Assert.ThrowsException` — removed in MSTest v4; use `Assert.ThrowsExactly<T>`.
- `ClassCleanupBehavior.EndOfClass` — removed; class cleanup now only runs end-of-class (was already
  the recommended value, so this repo is unaffected either way since it has no `[ClassCleanup]` today).

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|----------------|
| A1 | `DuplicateNameException` (or a closely related `ArgumentException`) is the exact type thrown by `dt.Columns.Add(col)` in Pitfall 4's scenario | Common Pitfalls #4 | Low — the fixture/test will surface the actual thrown type empirically when first run; the test's `Assert.ThrowsExactly<T>` generic argument is a one-line fix if the guess is wrong. Not load-bearing for planning, only for the exact exception type in one `KnownDefects` test. |
| A2 | No other DBF field types (`M`, or any type beyond N/C/D/F/L/T) appear anywhere else in `sample.dbf` or are otherwise in scope | Code Examples, Open Questions | Low — verified by direct hex inspection of the full field-descriptor block (10 descriptors, all enumerated in the table above); this is actually `[VERIFIED]` not `[ASSUMED]`, listed here only because the *absence* of a companion `.dbt` file (checked via `Glob`, zero results) is inferred rather than exhaustively proven — a `.dbt` could theoretically exist outside the repo on the author's machine. |

**If this table is empty:** N/A — two low-risk items above; nothing here should block planning.

## Open Questions

1. **`Sample.ASD` is a Memo field (`'M'`) — D-10's framing ("give the property the correct CLR type")
   does not have a clean answer within this phase's scope.**
   - What we know (`[VERIFIED]`, direct hex dump of the committed `sample.dbf`): the `ASD` field
     descriptor's type byte is `0x4D` (`'M'`), length 10 — the standard width of a dBASE/FoxPro memo
     **block-pointer** field (an ASCII digit string naming a block number in a companion `.DBT` file,
     not the memo text itself). The DBF header's version byte is `0xF5` (FoxPro 2.x with memo),
     independently confirming a memo field is expected here. There is **no `.dbt` file** committed
     alongside `sample.dbf` (confirmed via `Glob` — zero matches for `*.dbt`/`*.DBT` anywhere in the
     repo), so even the raw 10-byte pointer value can be read, but the actual memo *text* it points to
     is permanently unavailable to this project.
   - What's unclear: D-10 was scoped assuming `ASD` was simply an unclassified-but-ordinary field
     (i.e., one of N/C/D/F/L/T that nobody had bothered to type correctly). It is not — **no case in
     the `switch (field.fieldType)` in either `DbfReader.cs` or `DtDbfReader.cs` handles `'M'` at all**
     (confirmed by reading both switch statements end-to-end; there is no `default` fallback either).
     Concretely: `property.SetValue` is never called for `ASD` via `ReadDbf<T>()` regardless of what
     CLR type the property declares, because no switch arm matches `'M'`. This is also why it does
     NOT trigger the "unmapped column desyncs the cursor" Defect B pattern in this specific file — `M`
     is the *last* field in the record, so the never-executed read simply means those bytes are
     silently ignored, with no field after it to misalign. (A memo field in the *middle* of a record
     would trigger cursor desync exactly like Defect B, but that's not this fixture's shape.)
   - Recommendation: the planner has three legitimate options, and CONTEXT.md does not commit to one —
     this must be resolved during planning (or bounced back to a quick discuss-phase follow-up, at the
     planner's discretion per the severity):
     1. **Type `ASD` as `object` (its current declared type) and explicitly pin-test that it stays
        `null`/unset after `ReadDbf<T>()`** — i.e., treat "memo fields are silently ignored" as the
        correct current behavior to characterize, and document in a code comment why (no `'M'` case
        exists, this is out of scope per the "no new DBF parsing features" milestone boundary).
        This satisfies "the harness pins current behavior" (D-01) most literally and requires zero
        parser changes.
     2. **Remove the `ASD` property from `Sample` entirely**, documenting that memo fields aren't a
        supported type in v1 and this fixture's 10th column is untestable without a `.DBT` file this
        project will never have (real POS data — TEST-11 concern by extension). This is defensible
        since `Sample` is a test fixture class, not a production contract.
     3. **Add a minimal `'M'` case that reads the 10-byte pointer as a raw string (not dereferencing
        the `.DBT` file)** and type `ASD` as `string`, documenting explicitly that this is the *raw
        block-pointer digits*, not memo content. This is arguably a "new parsing feature" and should
        be weighed against the milestone's explicit "no new DBF parsing features" boundary before
        choosing it — flag to the user if this path is taken, since it's a gray area against
        REQUIREMENTS.md's stated scope.
     Option 1 is the path of least resistance and most consistent with the phase's stated goal
     (pin current behavior, don't add features) — but it is presented as a recommendation, not a
     locked decision, since CONTEXT.md's D-10 text implies the author expected a simpler outcome than
     what the hex dump revealed.

2. **Does `sample.dbf`'s `0xF5` version byte (FoxPro 2.x with memo) affect any other Phase 2/3 work
   (e.g., a future "unsupported DBF version" validation)?**
   - What we know: `CONCERNS.md` already flags "No DBF Format Version Support" as a gap, suggesting a
     future check like `if (header.version != 0x03 && header.version != 0x83) throw ...` — such a
     check, if ever added, would need to also allow `0xF5` or it would reject the project's own
     committed test fixture.
   - What's unclear: whether any Phase 2/3 work plans to add version validation at all (API-04's
     "bounds-checked reads" is about offsets/lengths, not the version byte specifically, per current
     REQUIREMENTS.md wording).
   - Recommendation: no action needed in Phase 1 — flag for whichever later phase's research pass
     covers API-04, so the `0xF5` fact isn't rediscovered from scratch.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|--------------|-----------|---------|----------|
| .NET SDK | Building/running `DbfToolsTests` (net8.0) | Yes | 9.0.315 and 10.0.301 both installed | Either SDK builds net8.0 fine; no fallback needed. |
| `global.json` (MTP opt-in) | Would change `dotnet test` default mode if present | Absent (confirmed) | — | N/A — its absence is the desired state; do not add one with a `test.runner` key in this phase. |
| git | Fixture/test commits | Yes | 2.53.0 | — |
| Live NuGet registry access | Version verification for MSTest/coverlet/Test.Sdk | Yes (used in this research pass) | — | If unavailable at plan/execute time, fall back to the versions already verified and pinned in this document (4.3.2 / 18.7.0 / 10.0.1) rather than re-guessing. |

**Missing dependencies with no fallback:** none.
**Missing dependencies with fallback:** none — `global.json` absence is a desired-state check, not a
missing dependency.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | MSTest, upgrading 2.2.10 → 4.3.2 (this phase, TEST-09) |
| Config file | none — plain `DbfToolsTests.csproj` (`Microsoft.NET.Sdk`), no `.runsettings` (D-08 explicitly rejects adding one) |
| Quick run command | `dotnet test --filter "TestCategory!=Integration"` |
| Full suite command | `dotnet test` (same suite; `Integration`-tagged tests are opt-in locally via `DBFTOOLS_ALOHA_PATH`, never required for "full" to be green) |

### Phase Requirements → Test Map

This phase's deliverable IS the test suite, so this table maps each `TEST-XX` requirement to the
concrete test artifact that satisfies it, per the file layout in `## Architecture Patterns`.

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|---------------------|-------------|
| TEST-01 | `DbfFileBuilder` constructs valid DBF bytes from caller spec | unit | `dotnet test --filter "FullyQualifiedName~DbfFileBuilderTests"` | ❌ Wave 0 |
| TEST-02 | Every field type (N,C,D,F,L,T) asserted by value via `ReadDbf<T>()` | unit | `dotnet test --filter "FullyQualifiedName~FieldTypeTests"` | ❌ Wave 0 |
| TEST-03 | Heterogeneous non-sentinel fixture data across records | unit (data-driven, `[DataRow]`) | same as TEST-02 | ❌ Wave 0 |
| TEST-04 | Deleted records (`0x2A`) skipped | unit | `dotnet test --filter "FullyQualifiedName~DeletedRecordTests"` | ❌ Wave 0 |
| TEST-05 | `ReadDbf()`→`DataTable` path, including column types | unit | `dotnet test --filter "FullyQualifiedName~DataTableReaderTests"` | ❌ Wave 0 |
| TEST-06 | `DbfFieldReader` Min/MaxValues correctness | unit | `dotnet test --filter "FullyQualifiedName~DbfFieldReaderTests"` | ❌ Wave 0 |
| TEST-07 | Edge cases: empty table, boundary numerics, padded strings, invalid dates | unit | `dotnet test --filter "FullyQualifiedName~EdgeCaseTests"` | ❌ Wave 0 |
| TEST-08 | `sample.dbf` resolved relative to test assembly, no `d:\` path | unit/smoke | `dotnet test --filter "FullyQualifiedName~DbfToolTests"` | ✅ exists, needs edit |
| TEST-09 | MSTest 4.x + coverlet upgrade | build config | `dotnet build DbfToolsTests` (no runtime test, verified by successful restore+build+test run) | N/A — csproj edit |
| TEST-10 | Integration tests excluded by category filter in CI | CI config | `dotnet test --filter "TestCategory!=Integration"` (must show 0 Integration tests attempted, not `Inconclusive`) | ❌ Wave 0 |
| TEST-11 | No real POS data committed | process/manual | `git status` on a clean clone shows no `.dbf`/`.dbt` beyond `sample.dbf` | N/A — verified via `git status`, not a test |

### Sampling Rate
- **Per task commit:** `dotnet test --filter "TestCategory!=Integration"` (fast — this suite is
  synthetic in-memory fixtures, no I/O beyond the temp-file convenience and the one existing
  `sample.dbf` smoke test).
- **Per wave merge:** same command — there is only one test project and no slow integration suite in
  the default run.
- **Phase gate:** Full suite (`TestCategory!=Integration`) green before `/gsd-verify-work`; the
  roadmap's 5 success criteria (see Phase Requirements table above, TEST-01 through TEST-11) are the
  actual acceptance bar.

### Wave 0 Gaps
- [ ] `DbfToolsTests/Fixtures/DbfFileBuilder.cs` — the builder itself (TEST-01), nothing exists yet.
- [ ] `DbfToolsTests/Fixtures/KnownGoodBytes.cs` — the hand-authored golden fixture (D-03).
- [ ] All new test class files listed in `## Architecture Patterns` → Recommended Project Structure —
      none exist yet; only `DbfToolTests.cs` and `sample.cs` currently exist.
- [ ] Bumped `PackageReference` versions in `DbfToolsTests.csproj` (TEST-09) — must land before any
      new test using `Assert.ThrowsExactly` (Pitfall 5) will compile.

*(Not "None" — this entire phase is the Wave 0 gap-filling for the whole project's test infrastructure.)*

## Security Domain

### Applicable ASVS Categories

This phase's software artifact is a test project exercising a library against a **trusted-input threat
model** (explicitly stated in PROJECT.md/REQUIREMENTS.md: "Threat model is trusted input from POS
systems the author controls — not attacker-supplied"; fuzz testing and elaborate format validation are
explicitly Out of Scope for the whole milestone). Most ASVS categories genuinely do not apply to a
local test-fixture harness with no network surface, no auth surface, and no user input surface.

| ASVS Category | Applies | Standard Control |
|----------------|---------|--------------------|
| V2 Authentication | No | No auth surface in a test project. |
| V3 Session Management | No | N/A. |
| V4 Access Control | No | N/A. |
| V5 Input Validation | Partial | Not a hardening requirement this phase (deferred to Phase 2's `DbfFormatException`/bounds-checking, API-03/API-04) — but the `DbfFileBuilder`'s escape hatches (D-03a) are a form of *deliberate* malformed-input generation, and must not themselves be exploitable as a path-traversal vector: `BuildToTempFile()` must use `Path.GetTempPath()` + a generated GUID filename, never a caller-supplied or fixture-derived string, to avoid an accidental `../`-style path issue in test cleanup code. |
| V6 Cryptography | No | No secrets, no crypto in this phase (GitHub Packages PAT handling is Phase 6). |

### Known Threat Patterns for this stack

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|------------------------|
| Path traversal via a fixture/temp-file helper accepting an unvalidated filename | Tampering | `DbfFileBuilder.BuildToTempFile()` generates its own filename (`Guid.NewGuid()` + `Path.GetTempPath()`); never accept a caller-supplied path fragment. |
| Committing real Aloha POS data via a careless fixture path (TEST-11) | Information Disclosure | `DBFTOOLS_ALOHA_PATH` is an env var, structurally uncommittable (D-09) — no file to `.gitignore` incorrectly. `git status` check after any local Integration-test run before committing is the operational control. |
| Accepting untrusted DBF byte content as a security boundary | (N/A — explicitly out of scope) | Not applicable this phase; PROJECT.md's threat model explicitly excludes hostile/attacker-supplied DBF files from this milestone's concern. Do not add fuzz-style adversarial fixtures beyond what D-04's offset-sensitivity test already requires — that would be scope creep against an explicit Out of Scope line item. |

## Sources

### Primary (HIGH confidence)
- `api.nuget.org` v3-flatcontainer registry — live version listings for `mstest.testframework`,
  `mstest.testadapter`, `microsoft.net.test.sdk`, `coverlet.collector` (queried directly this
  session, 2026-07-13).
- `mstest.testadapter.4.3.2.nuspec` / `mstest.testframework.4.3.2.nuspec` — fetched directly, TFM
  dependency groups confirm `.NETFramework4.6.2` as the floor.
- Direct hex dump of `DbfToolsTests/sample.dbf` (this session, via `od`) — header, all 10 field
  descriptors, terminator, and first record's byte offsets independently computed and cross-checked
  against `Structs/DbfHeader.cs`/`Structs/FieldDescriptor.cs`.
- Repo inspection: `DbfTools/DbfReader.cs`, `DbfTools/DtDbfReader.cs`, `DbfTools/DbfFieldReader.cs`,
  `DbfTools/Structs/DbfHeader.cs`, `DbfTools/Structs/FieldDescriptor.cs`, `DbfToolsTests/*` — read in
  full this session.
- [Microsoft Learn — MSTest migration from v3 to v4](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-mstest-migration-v3-v4) — fetched directly, breaking-change list.
- [Microsoft Learn — Testing with 'dotnet test'](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test) — fetched directly, `TestingPlatformDotnetTestSupport` default-false confirmation.
- `dotnet --list-sdks` / `git --version` — local environment probe, this session.

### Secondary (MEDIUM confidence)
- [dbase.com — dBASE .DBF File Structure](https://www.dbase.com/Knowledgebase/INT/db7_file_fmt.htm) — header/field-descriptor byte layout, cross-checked against the live hex dump (agreement is exact).
- [independent-software.com — dBASE File Format](http://independent-software.com/dbase-dbf-dbt-file-format.html) — corroborating source for the same layout.
- [vfphelp.com — Visual FoxPro Data and Field Types](https://www.vfphelp.com/help/html/67c1d841-7fa8-4e98-afaf-e4b167a52447.htm) — `'T'` field's 8-byte Julian-day + milliseconds encoding, cross-checked against `DtDbfReader.cs`'s existing (correct) implementation.
- `.planning/research/PITFALLS.md`, `.planning/research/STACK.md` (this project's own prior research pass, 2026-07-13) — reused directly for MSTest stack decision and general netstandard2.0/reflection pitfalls; not re-derived from scratch.

### Tertiary (LOW confidence)
- None used without a corroborating primary/secondary source in this research pass.

## Metadata

**Confidence breakdown:**
- Standard stack (MSTest/coverlet/Test.Sdk versions): HIGH — live registry query + direct nuspec inspection, not training data.
- Architecture (`DbfFileBuilder` design, byte layout): HIGH for the byte layout (verified against the actual committed fixture); MEDIUM for the exact fluent-API shape (Claude's discretion per CONTEXT.md, no single correct answer).
- Pitfalls: HIGH for the ones grounded in direct code/file reading (Pitfalls 1-4, 6, 7); HIGH for MSTest 4.x breaking changes (official migration doc, fetched directly).
- The `Sample.ASD` Memo-field finding (Open Questions #1): HIGH confidence in the *fact* (hex-verified), open on the *resolution* (a planning decision, not a research gap).

**Research date:** 2026-07-13
**Valid until:** NuGet package versions should be re-verified if planning/execution is delayed more
than ~30 days (fast-moving line — MSTest.TestFramework 4.3.2 was published the same day as this
research). The DBF format facts (byte layout, `'T'` encoding, `sample.dbf`'s own contents) do not
expire.
