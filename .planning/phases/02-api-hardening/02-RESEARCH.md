# Phase 2: API Hardening - Research

**Researched:** 2026-07-13
**Domain:** .NET library API design — exception contracts, binary bounds-checking, nullable
reference types on netstandard2.0, public surface reduction, XML documentation
**Confidence:** HIGH

## Summary

Phase 2's decisions are almost entirely already locked in `02-CONTEXT.md` (D-01 through D-18) —
this research verifies those decisions against the ACTUAL source (not assumption), confirms the
.NET APIs they depend on are netstandard2.0-compatible, and fills in the mechanical detail the
planner needs to sequence tasks safely.

Three findings materially affect planning, beyond confirming what CONTEXT.md already decided:

1. **The zero-record / truncated-file distinction (criterion #2) resolves itself almost for
   free**, once D-06's bounds checks and D-10's deletion land. `DtDbfReader.ReadDbf()`'s record
   loop (`for (counter = 0; counter <= header.numRecords - 1; ...)`) never executes its body when
   `numRecords == 0` — no `ReadBytes` call happens, so no bounds-check throw can fire. The ONLY
   place a zero-record file currently touches record bytes at all is the doomed first-record
   type-inference sniff at `DtDbfReader.cs:43-58`, which D-10 deletes outright. After D-10, the
   empty-table path and the bounds-checked truncated-file path structurally cannot collide — this
   was empirically confirmed against the actual Phase 1 fixture test
   (`EdgeCaseTests.cs:132-143`), not assumed.
2. **`Marshal.PtrToStructure<T>(IntPtr)` (the generic overload) is netstandard2.0-compatible**
   `[VERIFIED: learn.microsoft.com]` and returns `T` directly (non-nullable for value types) — a
   direct, load-bearing fix for 6 of the library's 14 current nullable warnings (the `CS8605`
   "unboxing a possibly null value" warnings), with zero behavior change to the struct layout.
3. **The current build already emits exactly 14 nullable warnings** `[VERIFIED: dotnet build
   output, this session]` — not estimated. The full list (file:line, warning code) is reproduced
   below so the planner can scope this as a checklist, not an open-ended search.

**Primary recommendation:** Land the bounds-checks/exception/nullable/surface work as a small
number of atomic, always-green commits — per D-19 (sequencing note in CONTEXT.md), the
`internal` surface change (D-12) and the console-tool fixes (D-14/D-15/D-16/D-17) touch the same
projects and must not be split across a red-build boundary.

## Architectural Responsibility Map

This is a library + two CLI consumers, not a web app — tiers are binary-I/O layers, not
browser/server tiers.

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Exception type design (`DbfFormatException`) | Public API Layer (`DbfReader`, `DbfFieldReader` façades) | Binary I/O Layer (throws originate here) | Callers catch at the API layer; the exception is *defined* there so its constructor set matches BCL convention for a public contract type |
| Bounds-checking (header size, recordLen, EOF-safe descriptor loop) | Binary I/O Layer (`DbfReader.cs`, `DtDbfReader.cs`, `DbfFieldReader.cs`) | — | These are the only three places raw bytes are read from disk |
| `ArrayList` → `List<FieldDescriptor>` | Binary I/O Layer / Marshalling Layer | Consumer/CLI Layer (`Dbf2ClassGenerator`) | Return-type change originates in the reader, ripples one signature into the consumer |
| `CommandLineParser` removal | Consumer/CLI Layer (`DbfToCsv`) | — | CLI parsing never belonged in the Public API Layer; this is a pure relocation, not new design |
| Nullable annotations / zero warnings | Binary I/O Layer, Marshalling Layer, Public API Layer | — | Warnings originate in the marshalling calls and the reflection property lookups, both inside the library |
| Public surface reduction (`internal`) | Public API Layer | Consumer/CLI Layer (needs `[InternalsVisibleTo]`) | The struct/field-reader visibility change is a Public API Layer decision that has a mechanical consequence for every in-repo consumer |
| XML doc comments | Public API Layer | — | Only the two surviving public types (`DbfReader`, `DbfFormatException`) carry the documentation obligation under D-12 |

## User Constraints (from CONTEXT.md)

### Locked Decisions

**Exception contract (API-02, API-03)**

- **D-01** — `DbfFormatException : InvalidDataException`, with a structured `Reason` enum and a
  byte `Offset`. Structured, not message-only (so tests can assert `ex.Reason ==
  DbfFormatReason.Truncated` distinctly). Derive from `InvalidDataException` (BCL precedent:
  `ZipArchive`, `DeflateStream`; deliberately does NOT derive from `IOException` so a caller's
  `catch (IOException)` doesn't swallow a format bug). Three standard constructors only
  (parameterless, message, message+innerException) — **skip the `SerializationInfo`/
  `StreamingContext` ctor entirely** (BinaryFormatter-era pattern, obsolete even under net48, no
  use case, and Phase 3 retargets to netstandard2.0 anyway). The `Reason` enum is **append-only
  forever**. Rejected: message-only exception, subtype hierarchy per corruption case.
- **D-02** — A missing file throws the NATIVE `FileNotFoundException`. Delete the `File.Exists`
  pre-check. Applies to all three entry points (`DbfReader.cs:17-20`, `DbfFieldReader.cs:15-16`,
  and `DtDbfReader.cs:16-19` — `ReadDataTable` after the D-13 rename).
- **D-03** — IO-layer errors propagate UNWRAPPED (`FileNotFoundException`,
  `DirectoryNotFoundException`, `UnauthorizedAccessException`, `IOException`). `DbfFormatException`
  is reserved exclusively for "I opened the file and its bytes don't parse as a valid DBF."
- **D-04** — All three entry points (`ReadDbf<T>()`, `ReadDataTable()`,
  `DbfFieldReader.ReadDbf()`) share ONE failure contract. Today they differ wildly (one swallows
  to `Console.WriteLine`, one bare-rethrows, one has a `finally` and no `catch`).
- **D-05** — A failed parse throws and returns NOTHING. No partial results. Matches
  `ZipArchive`/`DeflateStream` precedent.

**Bounds-check depth (API-04)**

- **D-06** — "Bundle 2": crash-floor + explicit value sanity. In scope:
  | # | Check | Why |
  |---|---|---|
  | a | File ≥ 32 bytes before marshalling `DbfHeader` | `br.ReadBytes(32)` on a 10-byte file returns 10 bytes and `Marshal.PtrToStructure` reads past the buffer |
  | b | Replace `while (13 != br.PeekChar())` with a raw-byte, EOF-safe descriptor loop | `PeekChar()` returns `-1` at EOF and `13 != -1` is TRUE → infinite loop on a file missing its `0x0D` terminator. `PeekChar()` also decodes with the reader's encoding — high bytes can misbehave. Three sites: `DbfReader.cs:36`, `DtDbfReader.cs:35`, `DbfFieldReader.cs:35` |
  | c | `recordLen > 0` and `headerLen >= 32` checked before use, throwing a named `DbfFormatException` carrying the offending value | Both are `Int16` — negative values representable |
  | e | Any `ReadBytes(n)` returning fewer than `n` bytes throws | Catches the truncated-file case |
- **D-07** — Explicitly OUT of scope as FORMAT VALIDATION: fieldLen-sum vs. `recordLen`
  cross-check; DBF version-byte rejection; per-field bounds-checking inside the record's
  `MemoryStream`; upfront `numRecords * recordLen` vs. file-length preflight. Threat model is
  TRUSTED INPUT, bounds-checked (PROJECT.md). No hostile-input hardening, fuzzing, or
  resource-limit guards.

**Pin 4 — unsupported type byte on a MAPPED property (API-04)**

- **D-08** — THROW `DbfFormatException` with `Reason = UnsupportedFieldType`, carrying field name,
  offending type byte, byte offset. Fires only when the target class declares a property for a
  column whose type byte the switch doesn't handle (N, C, D, F, L, T are the handled set).
- **D-09** — The unmapped/undeclared path stays SILENT (unchanged) — Phase 1's Defect B fix
  stands. Do NOT extend the throw to unmapped columns. Rejected: silent read-and-discard for
  declared properties too; `NotSupportedException`; a "skipped fields" diagnostic collection.
- ⚠️ **CONSUMER-VISIBLE BEHAVIOR CHANGE for Phase 7 DOCS-02**: an Aloha table with an unhandled
  column type AND a Crossbow model property declared for it now THROWS where it previously
  returned misaligned garbage.

**Pin 3 — `DtDbfReader`'s non-exhaustive `'N'` type inference (latent CRASH)**

- **D-10** — DELETE the first-record text sniff. Trust `field.count` alone (the DBF format's own
  declared scale). `DtDbfReader.cs:56-58` samples the first record's raw text; if `field.count ==
  0` but the sampled text contains a `.`, neither inference `if` fires, `col` stays holding the
  *previous* column's already-table-owned `DataColumn`, and `dt.Columns.Add(col)` throws
  `ArgumentException`. The fix is a deletion, not a patch. Rejected: exhaustive sniff with
  fallback (moves the crash surface); throwing on ambiguity (punishes an avoidable case).
- **D-11** — FOLD IN a related bug in the same code path: row-fill (~`DtDbfReader.cs:113-114`)
  calls `long.Parse(number)` when `field.count == 0`, while the `isNumber()` gate uses
  `decimal.TryParse` — which accepts a decimal point. A LATER record (not just record 1) with a
  stray `.` in a `count == 0` column still throws a raw, unwrapped `FormatException`. Not pinned
  by any existing test. Fix it and add a fixture.

**Public API surface (API-07)**

- **D-12** — MINIMAL surface: `DbfReader` and nothing else.
  | Type | v1.0.0 visibility |
  |---|---|
  | `DbfReader` (`ReadDbf<T>`, `ReadDataTable`) | **public** |
  | `DbfFormatException` + its `Reason` enum | **public** |
  | `DbfFieldReader` | **internal** |
  | `FieldDescriptor` | **internal** |
  | `DbfHeader` | **internal** |
  Package is private and effectively single-consumer. Keeping the marshalled structs public would
  freeze `[StructLayout(Pack=1)]` camelCase interop field names into the permanent v1.0.0
  contract. `[InternalsVisibleTo]` is required for THREE projects: `DbfToolsTests` (its
  `DbfFileBuilder` calls `Marshal.SizeOf(typeof(DbfHeader))` directly), `Dbf2ClassGenerator`
  (consumes `DbfFieldReader` + `FieldDescriptor`), and `DbfToCsv`. One line each — missing one
  breaks that project's build. API-01 is still satisfied literally: `DbfFieldReader.ReadDbf()`
  returns `List<FieldDescriptor>` instead of `ArrayList`; it is simply an *internal* signature
  now. Rejected: public `DbfFieldReader` returning a clean public `DbfField` DTO; status quo with
  everything public.
- **D-13** — Naming fixes (free now, breaking later):
  - `DBFHeader` → `DbfHeader` (the file is already named `DbfHeader.cs`; only the type disagrees).
  - Delete the public `isNumber` (`DtDbfReader.cs:201`) — dedupe with `DbfReader.cs`'s separate
    `private static IsNumber`; keep exactly one, `private`/`internal`.
  - `ReadDbf(string)` → `ReadDataTable(string)`. Crossbow is unaffected (calls `ReadDbf<T>()`).
    Only `DbfToCsv` changes (already being touched by D-14).
  - `DbfReader` stays a `partial class` across `DbfReader.cs`/`DtDbfReader.cs`.

**Console-tool fallout (API-01, API-05)**

- **D-14** — KEEP THE SOLUTION GREEN. Phase 2 absorbs the exact minimum edits to keep both console
  tools compiling — nothing more (TFM alignment, `Directory.Packages.props` remain Phase 5).
  Forced by Phase 3's CI gate and Phase 4's "fresh clone builds" gate.
- **D-15** — `DbfToCsv` breaks for TWO INDEPENDENT REASONS. Both must be fixed. `DbfToCsv.csproj`
  declares NO `PackageReference` to `CommandLineParser` — only a `ProjectReference` to
  `DbfTools`. Compile+runtime assets flow transitively across `ProjectReference` edges (they are
  not in the default `PrivateAssets` set), so `DbfToCsv/Program.cs` borrows BOTH (1) the `Options`
  type itself (declared in `DbfTools/Options.cs`, global namespace) and (2) the `CommandLine`
  namespace/`Parser` type (flowed transitively from `DbfTools`'s own `PackageReference`).
  `DbfToCsv.csproj` needs its OWN direct `<PackageReference Include="CommandLineParser"
  Version="2.9.1" />` regardless of how the `Options` question is resolved.
- **D-16** — MOVE `Options.cs` into `DbfToCsv` (`git mv DbfTools/Options.cs DbfToCsv/Options.cs`),
  wrap in `namespace DbfToCsv`, mark `internal`. Do not rewrite it. Rejected: switching to
  `System.CommandLine` (Phase 5's job). `Dbf2ClassGenerator` is unaffected by API-05 — it already
  declares its own `CommandLineParser` `PackageReference` and its own verb-based option classes.
- **D-17** — The API-01 ripple into `Dbf2ClassGenerator` is ONE signature:
  `Common.cs`'s `GenerateCSharpClass(DbfFieldReader, ArrayList, string)` →
  `List<FieldDescriptor>`, dropping the now-dead `using System.Collections;`. Both call sites
  (`Tasks/SingleRun.cs:30,44`, `Tasks/BatchRun.cs:37,39`) declare their intermediate with `var`,
  so they adapt automatically — verified by direct read.

**Nullable + LangVersion (API-06)**

- **D-18** — Clear the nullable warnings now; the `LangVersion` raise is anticipatory.
  `DbfTools.csproj` already carries `<Nullable>enable</Nullable>` on net8.0 — criterion #4's real
  ask is ZERO nullable warnings, which the current code does not deliver. Pin `<LangVersion>`
  explicitly now so the Phase 3 netstandard2.0 retarget (whose C# 7.3 default rejects nullable
  reference types) is a TFM change and nothing else. Deleting the `File.Exists` pre-checks (D-02)
  and the `catch`-and-return-partial (D-05) removes several nullable offenders outright.

### Claude's Discretion

- Exact member names of the `DbfFormatReason` enum, and its granularity (subject to D-01's
  append-only rule).
- The precise `DbfFormatException` message wording and how field name / type byte / offset are
  formatted into it.
- Test class/file decomposition for the new throws-assertions, and which existing fixtures get
  reused vs. newly built via `DbfFileBuilder`.
- Whether `using` statements replace the `try`/`finally` + `.Close()` resource handling (and the
  `GCHandle.Alloc` → `try`/`finally` → `Free()` leak fix) as part of this phase — both are cheap;
  fold them in if they land cleanly.
- Whether the property-lookup reflection cache (hoisting `typeof(T).GetProperty` out of the
  per-record loop) is worth doing here — pure-internal optimization, take it only if it falls out
  naturally.

### Deferred Ideas (OUT OF SCOPE)

- `Stream`/`byte[]` overload on `DbfReader` — deferred past v1.0.0; strictly additive, zero SemVer
  cost later.
- A public `DbfField` DTO + public `DbfFieldReader` — rejected under D-12; revisit only if reused
  beyond Crossbow.
- A "skipped fields" diagnostic surface — rejected under D-08 as new API surface in a
  surface-shedding phase.
- Encoding/codepage support — v2 (ENC-01).
- Actual Memo/`.DBT` support — out of scope for the milestone; D-08 makes it fail loudly, not work.
- TFM alignment, `Directory.Build.props`, `Directory.Packages.props`, `PublishTrimmed=false` —
  Phase 5.
- Migration-note entries (Phase 7, DOCS-02) accumulate: Defect B (Phase 1), D-02, D-05, D-08,
  D-13's `ReadDbf`→`ReadDataTable`, and the `DbfToolsNet`→`DbfTools` namespace change.

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| API-01 | `DbfFieldReader.ReadDbf()` returns `List<FieldDescriptor>` instead of `ArrayList` | Verified current signature at `DbfFieldReader.cs:13`; D-12 makes the new signature `internal`; ripple confirmed into `Dbf2ClassGenerator/Common.cs:10` and both `Tasks/*.cs` call sites (auto-adapt via `var`) |
| API-02 | `ReadDbf<T>()` no longer swallows exceptions | Verified current swallow-and-print at `DbfReader.cs:215-224`; D-05 requires deletion, not a rethrow wrapper |
| API-03 | Dedicated `DbfFormatException` for malformed/unreadable input | D-01 design fully specified below with netstandard2.0-verified BCL precedent (`InvalidDataException`) |
| API-04 | All binary reads bounds-checked | D-06/D-08 checklist below, mapped to exact current file:line locations; D-10 interaction with the zero-record case verified against `EdgeCaseTests.cs` |
| API-05 | `CommandLineParser`/`Options.cs` removed from library | D-15/D-16 landmine verified directly against `DbfToCsv.csproj` (confirmed: zero `PackageReference` entries today) |
| API-06 | `<Nullable>enable</Nullable>` compiles with zero warnings | Full current warning list captured below via live `dotnet build` (14 warnings, exact file:line:code) |
| API-07 | Public surface audited down to `internal` where unneeded | D-12 visibility table + `[InternalsVisibleTo]` requirement confirmed against current consumer usage of `Marshal.SizeOf`/`FieldDescriptor` in `DbfToolsTests`, `Dbf2ClassGenerator`, `DbfToCsv` |
| API-08 | Public types/members carry XML docs | `<GenerateDocumentationFile>`/CS1591 pattern below; scoped to exactly 2 public types post-D-12 (`DbfReader`, `DbfFormatException`) |
</phase_requirements>

## Standard Stack

### Core

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| `System.IO.InvalidDataException` | BCL (netstandard2.0+) | Base class for `DbfFormatException` | `[VERIFIED: learn.microsoft.com]` Ships in `netstandard2.0`. Same base class the BCL itself uses for corrupt binary containers (`System.IO.Compression.ZipArchive`, `DeflateStream`). Does not derive from `IOException`. |
| `System.Runtime.InteropServices.Marshal.PtrToStructure<T>(IntPtr)` | BCL (netstandard2.0+) | Struct marshalling, replaces the non-generic `PtrToStructure(IntPtr, Type)` overload | `[VERIFIED: learn.microsoft.com]` The generic overload is in the `netstandard-2.0` applies-to list. Returns `T` directly for a value-type `T` (not a boxed, nullable `object`) — removes the `CS8605` unboxing warnings at zero behavior cost. |

### Supporting

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| `CommandLineParser` | 2.9.1 (already pinned in-repo) | CLI argument parsing | Only in `DbfToCsv` and `Dbf2ClassGenerator` — never in `DbfTools` (API-05). This is a RELOCATION of an existing, already-verified dependency, not a new install. |
| MSTest `Assert.ThrowsExactly<T>(...)` | 4.3.2 (already pinned, Phase 1) | Exception-throwing assertions | `[VERIFIED: learn.microsoft.com]` Generic, returns the thrown exception instance — use the return value to assert `ex.Reason`/`ex.Offset`, not just that *something* threw. `[ExpectedException]` was removed in MSTest 4.x; `KnownDefectsTests.cs:241` already uses this pattern. |

### Alternatives Considered

| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| `InvalidDataException` base | Bare `Exception`, `FormatException`, a custom hierarchy | Rejected per D-01 — `FormatException` is for value-conversion parsing (`int.Parse`), not corrupt binary containers; a hierarchy invites taxonomy creep |
| Generic `Marshal.PtrToStructure<T>` | Keep the non-generic `PtrToStructure(IntPtr, Type)` and suppress the warning | Suppression hides a real "possible null" signal and leaves dead code (`typeof(DbfHeader)` boxing/unboxing) — the generic overload is a strict improvement with no downside on netstandard2.0 |

**Installation:** No new packages. `DbfToCsv.csproj` needs one existing package pinned directly
(see D-15):
```xml
<PackageReference Include="CommandLineParser" Version="2.9.1" />
```

**Version verification:** `CommandLineParser 2.9.1` is already resolving successfully in this
solution today (`DbfTools/DbfTools.csproj:21`, `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj:18`)
— confirmed by reading both csproj files directly. No new registry lookup needed; this is an
existing, working, in-repo dependency being pinned in a third project.

## Package Legitimacy Audit

**No new packages are introduced by this phase.** The only package-reference change (D-15) is
adding a direct `PackageReference` for `CommandLineParser 2.9.1` to `DbfToCsv.csproj` — a package
already resolving cleanly elsewhere in this exact solution (`DbfTools.csproj`,
`Dbf2ClassGenerator.csproj`), confirmed by direct file read this session.

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|-------------|---------|-------------|
| CommandLineParser | nuget | Long-established (2.9.1 released 2021) | Very high (top-100 .NET CLI package) | github.com/commandlineparser/commandline | OK | Approved — already an existing, working in-repo dependency; relocation only |

**Packages removed due to [SLOP] verdict:** none.
**Packages flagged as suspicious [SUS]:** none.

## Architecture Patterns

### System Architecture Diagram

```
                     ┌─────────────────────────────────────────────┐
                     │  Consumer / CLI Layer                        │
                     │  DbfToCsv (CommandLineParser + Options.cs)    │
                     │  Dbf2ClassGenerator (its own CommandLineParser)│
                     └───────────────────┬───────────────────────────┘
                                          │ ProjectReference
                                          ▼
                     ┌─────────────────────────────────────────────┐
                     │  Public API Layer (DbfReader partial class)   │
                     │  ReadDbf<T>(path)  →  List<T>                 │
                     │  ReadDataTable(path) → DataTable               │
                     │  throws: FileNotFoundException / IOException   │
                     │          (unwrapped, D-03)                     │
                     │  throws: DbfFormatException (D-01, structured) │
                     └───────────────────┬───────────────────────────┘
                                          │ internal
                                          ▼
                     ┌─────────────────────────────────────────────┐
                     │  Binary I/O Layer                             │
                     │  1. Open file (native FileNotFoundException,   │
                     │     D-02 — no File.Exists precheck)             │
                     │  2. Bounds-check: file >= 32 bytes (D-06a)      │
                     │  3. Marshal DbfHeader (Marshal.PtrToStructure<T>│
                     │     — netstandard2.0-safe, no boxing)           │
                     │  4. Bounds-check: recordLen>0, headerLen>=32    │
                     │     (D-06c) -> throw DbfFormatException         │
                     │  5. Raw-byte EOF-safe field-descriptor loop     │
                     │     (D-06b, replaces PeekChar())                │
                     │  6. Record loop: only enters if numRecords > 0  │
                     │     -> ReadBytes(recordLen) short-read throws   │
                     │        DbfFormatException (D-06e)               │
                     │  7. Per-field switch: mapped+unsupported type   │
                     │     byte -> DbfFormatException (D-08);          │
                     │     unmapped column -> silent skip (D-09)       │
                     └───────────────────┬───────────────────────────┘
                                          │
                                          ▼
                     ┌─────────────────────────────────────────────┐
                     │  Marshalling Layer (internal after D-12)      │
                     │  DbfHeader / FieldDescriptor structs           │
                     │  [StructLayout(Pack=1)] — LOAD-BEARING, never  │
                     │  touch field order/size                        │
                     └─────────────────────────────────────────────┘
```

A reader traces the primary use case (Crossbow calling `ReadDbf<T>(path)`) top to bottom: CLI/
consumer layer never appears in this call (Crossbow calls the library directly) → Public API →
Binary I/O with its 7 numbered bounds-check gates in read order → Marshalling.

### Recommended Project Structure

No structural changes to the project layout — this phase edits existing files in place. One
addition:

```
DbfTools/
├── DbfReader.cs           # bounds checks + throw sites land here (D-06, D-08)
├── DtDbfReader.cs          # D-10/D-11 deletion + fix; renamed ReadDbf -> ReadDataTable (D-13)
├── DbfFieldReader.cs       # ArrayList -> List<FieldDescriptor> (API-01); becomes internal (D-12)
├── DbfFormatException.cs   # NEW — the exception + Reason enum (D-01)
├── AssemblyInfo.cs         # NEW — three [InternalsVisibleTo] attributes (D-12)
└── Structs/
    ├── DbfHeader.cs         # DBFHeader -> DbfHeader rename (D-13); becomes internal (D-12)
    └── FieldDescriptor.cs   # becomes internal (D-12)

DbfToCsv/
├── Options.cs               # NEW HOME — moved from DbfTools/Options.cs (D-16)
├── DbfToCsv.csproj          # NEW direct CommandLineParser PackageReference (D-15)
└── Program.cs                # ReadDbf -> ReadDataTable (D-13)
```

### Pattern 1: Structured format exception with an append-only reason code

**What:** A single exception type carrying a closed-but-growable enum, not a message-only
exception or a subtype-per-defect hierarchy.
**When to use:** Any binary/format parser where callers need to branch on *why* a parse failed
without string-matching a message. This is the same shape as `System.Text.Json.JsonException`
(`LineNumber`/`BytePositionInLine`), adapted to a byte-offset binary format instead of a
line/column text format.
**Example:**
```csharp
// Source: pattern adapted from System.Text.Json.JsonException (line/column) to a byte-offset
// binary format, per D-01. InvalidDataException base class confirmed netstandard2.0-compatible
// at https://learn.microsoft.com/en-us/dotnet/api/system.io.invaliddataexception
namespace DbfTools
{
    public enum DbfFormatReason
    {
        // Append-only forever (D-01). Do not reorder or remove members.
        FileTooShortForHeader,          // D-06a
        MissingFieldDescriptorTerminator, // D-06b (EOF before 0x0D)
        InvalidHeaderLength,             // D-06c (headerLen < 32)
        InvalidRecordLength,             // D-06c (recordLen <= 0)
        TruncatedRecordData,             // D-06e (short ReadBytes in the record loop)
        UnsupportedFieldType,            // D-08 (Pin 4)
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

        // Three standard ctors only (D-01) — no SerializationInfo/StreamingContext ctor.
        public DbfFormatException() : base() { }
        public DbfFormatException(string message) : base(message) { }
        public DbfFormatException(string message, Exception innerException)
            : base(message, innerException) { }
    }
}
```

### Pattern 2: EOF-safe raw-byte terminator loop (replaces `PeekChar()`)

**What:** Detect the field-descriptor-block terminator (`0x0D`) by reading raw stream bytes, not
by decoding through `BinaryReader.PeekChar()` (which applies the reader's text encoding and
returns `-1`, not throwing, at EOF).
**When to use:** Any loop scanning for a raw byte sentinel in a binary format.
**Example:**
```csharp
// Source: replaces DbfReader.cs:36 / DtDbfReader.cs:35 / DbfFieldReader.cs:35 per D-06b.
// PeekChar() decodes via Encoding and returns -1 (not throwing) at EOF, so
// `while (13 != br.PeekChar())` loops FOREVER on a file missing its terminator, and can also
// misbehave on a high byte because PeekChar() decodes rather than reading raw.
long descriptorStart = br.BaseStream.Position;
while (true)
{
    int next = br.BaseStream.ReadByte();      // raw byte, no encoding, -1 only at true EOF
    if (next == -1)
    {
        throw new DbfFormatException(
            DbfFormatReason.MissingFieldDescriptorTerminator, descriptorStart,
            "Field descriptor terminator (0x0D) not found before end of file.");
    }
    if (next == 0x0D)
    {
        break;
    }

    br.BaseStream.Seek(-1, SeekOrigin.Current); // un-consume the byte just peeked
    long fieldStart = br.BaseStream.Position;
    byte[] buffer = br.ReadBytes(DescriptorSize); // DescriptorSize = Marshal.SizeOf<FieldDescriptor>()
    if (buffer.Length < DescriptorSize)
    {
        throw new DbfFormatException(
            DbfFormatReason.TruncatedRecordData, fieldStart,
            $"Field descriptor truncated at offset {fieldStart}.");
    }
    // ... marshal buffer via Marshal.PtrToStructure<FieldDescriptor> as today
}
```

### Pattern 3: `[InternalsVisibleTo]` for a narrowed public surface

**What:** Expose `internal` types to specific in-repo consumers via assembly attribute, without
making them public.
**When to use:** Exactly D-12's situation — three in-repo consumers need types the public
contract should not freeze.
**Example:**
```csharp
// Source: standard .NET pattern (System.Runtime.CompilerServices.InternalsVisibleToAttribute).
// New file: DbfTools/AssemblyInfo.cs
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("DbfToolsTests")]
[assembly: InternalsVisibleTo("Dbf2ClassGenerator")]
[assembly: InternalsVisibleTo("DbfToCsv")]
```
Missing any one of the three breaks that project's build (D-12) — verify all three are present
as part of the same commit that flips visibility.

### Anti-Patterns to Avoid

- **Message-only exceptions for a format parser:** Forces callers into string-matching to
  distinguish corruption cases; rejected explicitly by D-01.
- **A `Reason` subtype hierarchy (`DbfTruncatedException`, `DbfUnsupportedVersionException`, …):**
  No BCL binary-format reader does this; invites taxonomy creep every time a new corruption case
  is discovered. Rejected by D-01.
- **Suppressing nullable warnings instead of fixing them:** API-06's bar is zero warnings achieved
  by correct code, not `#pragma warning disable` — the CONTEXT.md's own framing ("the correct
  fixes, not suppressions") and the phase description's wording both require this.
- **Silently reading-and-discarding a declared-but-unsupported field type:** This is the exact
  behavior D-08 replaces. The line between "loud" (mapped+unsupported → throw) and "quiet"
  (unmapped → skip) is deliberate — do not collapse it either direction (D-09).

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Struct-from-bytes marshalling with a nullable-safe return | A custom `unsafe`/`BitConverter`-based header reader | `Marshal.PtrToStructure<T>(IntPtr)` (generic overload) | Already netstandard2.0-safe, returns non-nullable `T` for value types, zero new code — see Standard Stack |
| Format-exception taxonomy | A subtype-per-defect exception hierarchy | One `DbfFormatException` + an append-only `Reason` enum | D-01's explicit rejection; matches `JsonException` precedent |
| Exposing internals to test/consumer projects | A public API surface just so tests/tools compile | `[InternalsVisibleTo]` | Standard BCL mechanism; keeps the public v1.0.0 contract minimal per D-12 |

**Key insight:** Every "don't hand-roll" here is really "don't hand-roll when the BCL already has
the exact tool" — this phase is corrective, not additive; nothing here needs a new dependency.

## Common Pitfalls

### Pitfall 1: The `KnownDefects` category is a MIX, not a uniform "all bugs"

**What goes wrong:** Assuming every test in `KnownDefectsTests.cs` documents an unfixed bug.
**Why it happens:** Phase 1 fixed Defect A and Defect B in that file (tests rewritten to assert
correct behavior) but deliberately left Pin 3 and Pin 4 pinning WRONG behavior, pending this
phase.
**How to avoid:** Read each test's doc comment before touching it. `DefectA_Fixed_...` and
`DefectB_Fixed_...` are regression guards — leave their assertions alone. `Pin3_...` and
`Pin4_...` are the tests THIS phase must rewrite to assert the new, correct (throwing) behavior.
**Warning signs:** A "green suite" claim without specifying which category was run.

### Pitfall 2: `OffsetSensitivityTests.cs` will start FAILING once D-06 lands — this is expected, not a regression

**What goes wrong:** Treating a newly-red `OffsetSensitivityTests` as a sign the bounds-check
implementation is wrong.
**Why it happens:** `FlippingRecordStrideByte_ShiftsSubsequentRecordsAndChangesParsedOutput`
(`OffsetSensitivityTests.cs:62-103`) asserts `Assert.AreNotEqual(goodRecords[1].Name,
corruptedRecords[1].Name)` — i.e., it currently expects corruption to produce *different garbage*.
Once D-06e's short-read throw lands, the corrupted fixture (recordLen off by one) will make a
later `ReadBytes(recordLen)` come up short and THROW instead of silently shifting.
**How to avoid:** Phase 1 anticipated this explicitly (its D-04: "known future churn, accepted").
Rewrite this test's assertion to `Assert.ThrowsExactly<DbfFormatException>(...)` as part of this
phase's own test work — it is in scope, not a side effect to investigate.
**Warning signs:** Treating this file as untouched "existing regression net" instead of as a file
this phase edits.

### Pitfall 3: `PtrToStructure(IntPtr, Type)` (the CURRENT non-generic overload) is on an
obsolescence track — but is still netstandard2.0-safe today

**What goes wrong:** Assuming the non-generic overload used today (`DbfReader.cs:31,40`) is
already broken or needs an urgent non-nullable-related fix beyond the warning itself.
**Why it happens:** Microsoft's docs flag `PtrToStructure(IntPtr, Object)` (the truly obsolete
one) with an `[Obsolete]` attribute in *some* older TFM monikers, which can be conflated with the
`(IntPtr, Type)` overload actually used here. `[VERIFIED: learn.microsoft.com]` — the `(IntPtr,
Type)` overload used in this codebase carries NO `[Obsolete]` attribute on any current TFM and
remains fully supported; it is the null-annotation on its `object?` RETURN VALUE that produces the
`CS8605` warnings this phase must clear, not deprecation.
**How to avoid:** Fix by switching to the generic `PtrToStructure<T>(IntPtr)` overload (Pattern 1
above) — this clears the warning AND is the more modern idiom, but is not fixing a
deprecated/broken API, just a nullable-annotation mismatch.
**Warning signs:** Over-scoping this into a bigger marshalling rewrite than the warning requires.

### Pitfall 4: `object value = null;` at `DbfReader.cs:82` looks load-bearing but is dead code

**What goes wrong:** "Fixing" the CS8600 warning on this line by making `value` nullable
(`object? value = null;`) instead of deleting it.
**Why it happens:** It sits inside the per-field `switch` and looks like part of the parsing
logic.
**How to avoid:** Read the full switch (`DbfReader.cs:83-209`) — `value` is never read or
reassigned anywhere in any `case` arm; every arm calls `property.SetValue(record, ...)` directly.
This is confirmed dead code (also flagged separately as `CS0219` "assigned but never used" in the
live build output). D-18 says delete it outright, not annotate it.
**Warning signs:** A diff that adds a `?` here instead of removing the line.

### Pitfall 5: D-10's deletion changes MORE than the crash — it also removes the only bounds-check
collision risk for the empty-table case

**What goes wrong:** Implementing D-06's bounds checks and D-10's deletion as fully independent
tasks, in either order, without noticing they interact.
**Why it happens:** They're filed under different requirement IDs (API-04 vs. the Pin-3 fix) and
described separately in CONTEXT.md.
**How to avoid:** `DtDbfReader.cs:43-58`'s first-record sniff is the ONLY code path that reads
record bytes before the main record loop. For a genuinely empty table (`numRecords == 0`), that
sniff still executes (it is not inside the `numRecords` loop) and today silently tolerates
whatever partial/empty read it gets. If D-06's "short `ReadBytes` throws" rule (item e) were
applied to reads generally rather than scoped to the main record loop, it would make the
CURRENTLY-PASSING `EmptyTable_ReadDbfDataTable_HasZeroRowsButPreservesColumnsAndTypes` test throw
— a regression against criterion #2's own "zero records → empty list, no throw" requirement.
D-10 deletes this sniff entirely, so after D-10 lands, D-06e's short-read throw applies ONLY
inside the `numRecords`-gated loop, where `numRecords == 0` never enters the loop body at all.
**Sequencing implication:** land D-10 in the same wave as D-06e, or before it, so there is never a
commit where the bounds-check is scoped broadly enough to catch the empty-table sniff.

### Pitfall 6: `GCHandle` leaks on exception are now MORE likely to manifest, not less

**What goes wrong:** Treating the `GCHandle.Alloc`/`.Free()` leak (no `try`/`finally`) as
pre-existing tech debt this phase doesn't need to touch.
**Why it happens:** It was true and low-risk before this phase, because the code rarely threw
between `Alloc` and `Free`.
**How to avoid:** This phase ADDS throwing paths near several `GCHandle.Alloc` call sites
(`DbfReader.cs:30,39`, `DtDbfReader.cs:29,38`, `DbfFieldReader.cs:29,38`) — the D-06c bounds checks
fire right around header/descriptor marshalling. An exception thrown between `Alloc` and `Free`
now pins the buffer forever. It is in "Claude's Discretion" whether to fix this, but doing so is
now higher-value than before this phase started, since the phase itself increases the number of
paths that can throw at exactly that point.

## Code Examples

### Zero-record file returns an empty list without throwing (already verified current behavior,
must survive the refactor unchanged)

```csharp
// Source: DbfToolsTests/EdgeCaseTests.cs:124-143 (Phase 1, existing passing test)
// This is the criterion #2 "empty" half. It must keep passing, unmodified, after Phase 2.
List<EmptyTableRecord> records = DbfReader.ReadDbf<EmptyTableRecord>(_emptyTablePath!);
Assert.AreEqual(0, records.Count);

DataTable table = DbfReader.ReadDataTable(_emptyTablePath!); // renamed per D-13
Assert.AreEqual(0, table.Rows.Count);
Assert.AreEqual(4, table.Columns.Count); // columns still inferred from field.count, per D-10
```

### Malformed/truncated file throws `DbfFormatException`, distinctly from the empty case
(criterion #2, the "throw" half — new test to write this phase)

```csharp
// Pattern: build a valid fixture, then use DbfFileBuilder's escape hatches to corrupt it in a
// way that maps to exactly one DbfFormatReason. All three escape hatches already exist
// (DbfFileBuilder.cs:74-92) — do not hand-author malformed bytes.

// Truncated file case (D-06e): OverrideNumRecords declares more records than are actually
// written, so the record loop's ReadBytes(recordLen) comes up short partway through.
string truncatedPath = new DbfFileBuilder()
    .WithField("CODE", 'N', 5, 0)
    .WithRecord(false, 100)
    .OverrideNumRecords(5) // claims 5 records; only 1 is actually written
    .BuildToTempFile();

var ex = Assert.ThrowsExactly<DbfFormatException>(
    () => DbfReader.ReadDbf<SomeRecord>(truncatedPath));
Assert.AreEqual(DbfFormatReason.TruncatedRecordData, ex.Reason);

// Offset-corrupt / structurally invalid header case (D-06c): OverrideRecordLen with a
// negative value.
string invalidLenPath = new DbfFileBuilder()
    .WithField("CODE", 'N', 5, 0)
    .WithRecord(false, 100)
    .OverrideRecordLen(-1)
    .BuildToTempFile();

var ex2 = Assert.ThrowsExactly<DbfFormatException>(
    () => DbfReader.ReadDbf<SomeRecord>(invalidLenPath));
Assert.AreEqual(DbfFormatReason.InvalidRecordLength, ex2.Reason);
```

### Missing file throws the NATIVE exception, not `DbfFormatException` (D-02)

```csharp
// The File.Exists precheck is DELETED (net code deletion, not addition). File.OpenRead throws
// its own FileNotFoundException, unwrapped (D-03).
string missingPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-missing.dbf");
Assert.ThrowsExactly<FileNotFoundException>(() => DbfReader.ReadDbf<SomeRecord>(missingPath));
```

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|---------------|--------|
| `Marshal.PtrToStructure(IntPtr, Type)` returning boxed `object?` | `Marshal.PtrToStructure<T>(IntPtr)` returning `T` directly | Generic overload available since .NET Framework 4.5.1 / all netstandard2.0+ targets | Removes 6 of the library's 14 current nullable warnings at zero behavior cost |
| `[ExpectedException(typeof(T))]` (MSTest attribute) | `Assert.ThrowsExactly<T>(() => ...)` | MSTest 4.x (already adopted, Phase 1) | Returns the exception instance so `Reason`/`Offset` can be asserted, not just "something threw" |
| `BinaryReader.PeekChar()` for sentinel-byte scanning | Raw `Stream.ReadByte()` + explicit EOF check | This phase (D-06b) | `PeekChar()` decodes via `Encoding` and never signals true EOF as distinct from "byte value happens not to be 13" in the loop condition as written; raw byte reads make EOF explicit and avoid any encoding hazard on high bytes |

**Deprecated/outdated:**
- `ArrayList` as a typed-collection stand-in — has been superseded by generic collections since
  .NET 2.0 (2005); this phase finally removes the library's last two uses (`DbfFieldReader.cs:13`,
  `Dbf2ClassGenerator/Common.cs:10`).

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | `CA2229` ("implement serialization constructors") may fire as a build warning on `DbfFormatException` because it inherits `[Serializable]` from `InvalidDataException` without its own serialization constructor | Common Pitfalls / Pattern 1 | Low — if it fires, it is a separate analyzer category from the `CS86xx` nullable warnings API-06 targets, and D-01 explicitly accepts this tradeoff; worst case is one extra warning to suppress with a documented reason, not a design change |
| A2 | The exact `DbfFormatReason` enum member names proposed (`FileTooShortForHeader`, `MissingFieldDescriptorTerminator`, `InvalidHeaderLength`, `InvalidRecordLength`, `TruncatedRecordData`, `UnsupportedFieldType`) are a recommendation, not a locked decision — CONTEXT.md leaves exact naming to Claude's Discretion | Standard Stack / Architecture Patterns / Code Examples | None if the planner treats these as a starting point rather than gospel; the append-only rule (D-01) means whatever names ship first are permanent, so the planner should confirm naming feels right before task execution begins |

**Everything else in this research is `[VERIFIED]` against the actual codebase (via `Read`,
`Grep`, or a live `dotnet build`) or `[VERIFIED: learn.microsoft.com]` against current Microsoft
documentation fetched this session.** No package-version or API-availability claim in this
document rests on unverified training-data recall.

## Open Questions

1. **Should the `DbfFormatException` constructor set include a convenience overload that takes
   `(DbfFormatReason, long offset)` without an explicit message, auto-formatting a default
   message from the reason and offset?**
   - What we know: D-01 mandates exactly the three standard BCL constructors
     (parameterless/message/message+inner) for the public contract.
   - What's unclear: Whether an additional INTERNAL convenience constructor/factory (not part of
     the public three) that formats "Reason: {reason} at offset {offset}" is worth adding so
     every throw site doesn't hand-roll message text.
   - Recommendation: Leave as Claude's Discretion at plan time — this is a pure internal
     ergonomics question with no contract impact, exactly the kind of decision CONTEXT.md already
     delegates.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET 8.0 SDK | Building/testing `DbfTools`, `DbfToolsTests`, `Dbf2ClassGenerator` | ✓ (confirmed — `dotnet build` ran successfully this session) | 8.x | — |
| MSTest 4.3.2 / Test SDK 18.7.0 / coverlet 10.0.1 | Running the Phase 1 regression suite | ✓ (already pinned, `DbfToolsTests.csproj`) | as pinned | — |
| `CommandLineParser` 2.9.1 | `DbfToCsv` (new direct reference), `Dbf2ClassGenerator` (existing) | ✓ (already resolving in this solution) | 2.9.1 | — |

No missing dependencies. This phase is code/config-only against an already-working build
environment.

## Validation Architecture

### Test Framework

| Property | Value |
|----------|-------|
| Framework | MSTest 4.3.2 (`MSTest.TestFramework`/`MSTest.TestAdapter`), classic VSTest mode |
| Config file | `DbfToolsTests/DbfToolsTests.csproj` (no separate test-runner config file; no `global.json`) |
| Quick run command | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` |
| Full suite command | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` (same command — the only excluded category is real-data `Integration`, which is env-gated and irrelevant to this phase) |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| API-01 | `DbfFieldReader.ReadDbf()` returns `List<FieldDescriptor>`, no `ArrayList` in the library | unit | `dotnet test --filter "FullyQualifiedName~DbfFieldReaderTests"` | ✅ (rewrite existing casts, `DbfToolsTests/DbfFieldReaderTests.cs`) |
| API-02 | `ReadDbf<T>()` propagates errors instead of swallowing | unit | `dotnet test --filter "FullyQualifiedName~EdgeCaseTests\|FullyQualifiedName~KnownDefectsTests"` | ✅ Wave: rewrite `EdgeCaseTests.cs`'s `BoundaryNumerics_...` test (currently pins the swallow) |
| API-03 | Malformed input throws `DbfFormatException`, distinctly from empty | unit | `dotnet test --filter "FullyQualifiedName~DbfFormatExceptionTests"` | ❌ Wave 0 — new file needed |
| API-04 | Bounds-checked reads: truncated/offset-corrupt throws | unit | `dotnet test --filter "FullyQualifiedName~DbfFormatExceptionTests\|FullyQualifiedName~OffsetSensitivityTests"` | ⚠️ `OffsetSensitivityTests.cs` exists but needs rewriting (Pitfall 2); new malformed-file cases need `DbfFormatExceptionTests.cs` |
| API-04 (Pin 3/4) | `DtDbfReader` 'N' inference no longer crashes; Pin 4 throws | unit | `dotnet test --filter "FullyQualifiedName~KnownDefectsTests"` | ✅ `KnownDefectsTests.cs` — rewrite `Pin3_...`/`Pin4_...` in place |
| API-05 | No `CommandLineParser`/`Options.cs` in the library; both console tools still build | build + smoke | `dotnet build DbfTools.sln` (solution-wide, confirms D-14's "keep it green") | N/A — build-level check, not a unit test |
| API-06 | Zero nullable warnings | build | `dotnet build DbfTools/DbfTools.csproj -v:q` (grep for `warning CS8` in output — must be empty) | N/A — build-level check |
| API-07 | Public surface minimal; `[InternalsVisibleTo]` present for 3 consumers | build | `dotnet build DbfTools.sln` (fails if any of `DbfToolsTests`, `Dbf2ClassGenerator`, `DbfToCsv` can't see an `internal` type it needs) | N/A — build-level check |
| API-08 | XML docs on all public members, zero CS1591 | build | `dotnet build DbfTools/DbfTools.csproj -v:q` (grep for `warning CS1591`) | N/A — build-level check |

### Sampling Rate

- **Per task commit:** `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` (must stay at or above the Phase 1 baseline of 34 tests, adjusted for Pin 3/4 rewrites and any new `DbfFormatExceptionTests` additions) + `dotnet build DbfTools.sln` for warning-count and solution-green checks.
- **Per wave merge:** Full suite + explicit warning-count check (`dotnet build DbfTools/DbfTools.csproj -v:q 2>&1 | grep -c "warning CS"` must be `0`).
- **Phase gate:** Full suite green, zero build warnings, `dotnet build DbfTools.sln` green (all 5 projects), before `/gsd-verify-work`.

### Wave 0 Gaps

- [ ] `DbfToolsTests/DbfFormatExceptionTests.cs` — new file, covers API-03/API-04's throw cases:
      one test per `DbfFormatReason` member, each built via `DbfFileBuilder`'s existing escape
      hatches (`OverrideHeaderLen`/`OverrideRecordLen`/`OverrideNumRecords`/`FlipByte`) — no new
      fixture infrastructure needed, `DbfFileBuilder.cs` already supports every case (D-06/D-07
      canonical_refs note this explicitly).
- [ ] `DbfToolsTests/OffsetSensitivityTests.cs` — needs REWRITING (not new), per Pitfall 2: both
      existing tests' `Assert.AreNotEqual` assertions become `Assert.ThrowsExactly<DbfFormatException>`
      once D-06e lands.
- [ ] `DbfToolsTests/KnownDefectsTests.cs` — Pin 3 and Pin 4 tests need REWRITING (not new), per
      D-10 and D-08 — same fixture bytes, corrected expectations (the established pattern from
      Phase 1's Defect A/B fixes, `KnownDefectsTests.cs:14-19`).
- [ ] `DbfToolsTests/EdgeCaseTests.cs` — the `BoundaryNumerics_MaxFitAndNegativeParseCorrectly_
      OverflowSilentlyTruncatesTheRead` test (currently pins the swallow-and-truncate defect,
      `EdgeCaseTests.cs:146-158`) needs rewriting once D-02/D-05 remove the swallow — decide
      whether `OverflowException` should now propagate unwrapped (per D-03, since it's a
      value-conversion error, not a format error) or become a `DbfFormatException`. **This is a
      genuine open design point the planner should resolve**: D-03 reserves `DbfFormatException`
      for "bytes don't parse as valid DBF," and an `int.Parse` overflow on a numeric field is
      arguably exactly that (a numeric field's declared width doesn't fit its target property
      type) — but D-06/D-07 scope bounds-checks to binary-structure integrity, not value-range
      validation, and D-07 explicitly rules OUT "elaborate format validation." Recommend treating
      this as an unwrapped `OverflowException` (D-03's default for anything not explicitly a
      structural/binary format defect) unless the planner decides otherwise.
- [ ] No test framework installation needed — MSTest 4.3.2 already in place from Phase 1.

## Security Domain

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-------------------|
| V2 Authentication | No | Library has no auth surface |
| V3 Session Management | No | Not applicable — stateless static parser |
| V4 Access Control | No | Not applicable |
| V5 Input Validation | Partial — scoped by explicit threat model | D-06/D-07's bounds-check bundle is the FULL extent of input validation in scope. PROJECT.md's threat model is TRUSTED INPUT (POS-system-generated files, not attacker-supplied) — full ASVS V5 hostile-input hardening (fuzzing, resource-limit guards, exhaustive format validation) is explicitly OUT OF SCOPE per D-07 and PROJECT.md's "Out of Scope" table. The bounds checks that ARE in scope (D-06a/b/c/e) exist to convert crashes/hangs/garbage-reads into clean exceptions for a TRUSTED-but-occasionally-malformed file, not to defend against a hostile actor. |
| V6 Cryptography | No | Not applicable — no crypto in this library |
| V12 File and Resources | Yes | `File.OpenRead` with the native, unwrapped `FileNotFoundException`/`UnauthorizedAccessException` (D-02/D-03) is the standard .NET pattern for file-access errors — no custom path validation is added or needed here (path-traversal hardening on `DbfToCsv`'s CLI input was flagged in `.planning/codebase/CONCERNS.md` but is explicitly out of scope: this milestone's threat model treats the file path as coming from the same trusted operator who runs the CLI, not from an untrusted network boundary) |

### Known Threat Patterns for this stack

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|----------------------|
| Buffer over-read via unchecked struct marshalling on a truncated file | Tampering / Denial of Service | D-06a/e: explicit length checks before `Marshal.PtrToStructure`, and a throw on any short `ReadBytes` — this phase's core deliverable |
| Infinite loop via missing sentinel byte in a malformed file | Denial of Service | D-06b: raw-byte EOF-safe loop replacing `PeekChar()`'s `-1`-forever behavior |
| Unbounded memory allocation from a hostile `recordLen`/`numRecords` value | Denial of Service | **Explicitly OUT of scope per D-07** — the threat model (trusted input) does not warrant resource-limit guards; noted here for completeness, not as a gap this phase should close |
| Silent data corruption reaching the caller with no signal | Repudiation (caller can't prove what happened) / Information Disclosure (garbage masquerading as real data) | D-01/D-05/D-08: throw loudly instead of returning partial/misaligned data — this phase's central thesis |

**Note on scope:** CONTEXT.md and PROJECT.md are explicit and consistent that this is a
BOUNDS-CHECKED-BUT-TRUSTED-INPUT threat model, not a hostile-input-hardening one. The Security
Domain findings above intentionally mirror that boundary — do not let ASVS V5's usual "validate
all input as if hostile" framing pull scope back into `.planning/codebase/CONCERNS.md`'s more
aggressive recommendations (version-byte rejection, path-traversal guards, resource-limit caps),
which PROJECT.md has already ruled out for this milestone.

## Sources

### Primary (HIGH confidence)

- `D:\Dropbox\VS2022\DbfTools\DbfTools\DbfReader.cs` — read in full this session (232 lines)
- `D:\Dropbox\VS2022\DbfTools\DbfTools\DtDbfReader.cs` — read in full this session (222 lines)
- `D:\Dropbox\VS2022\DbfTools\DbfTools\DbfFieldReader.cs` — read in full this session (107 lines)
- `D:\Dropbox\VS2022\DbfTools\DbfTools\Structs\DbfHeader.cs`, `FieldDescriptor.cs` — read in full
- `D:\Dropbox\VS2022\DbfTools\DbfTools\Options.cs`, `DbfTools.csproj` — read in full
- `D:\Dropbox\VS2022\DbfTools\DbfToCsv\DbfToCsv.csproj`, `Program.cs` — read in full (confirms D-15's landmine directly)
- `D:\Dropbox\VS2022\DbfTools\Dbf2ClassGenerator\Common.cs`, `Dbf2ClassGenerator.csproj`, `Tasks/SingleRun.cs`, `Tasks/BatchRun.cs` — read in full (confirms D-17's ripple)
- `D:\Dropbox\VS2022\DbfTools\DbfToolsTests\KnownDefectsTests.cs`, `OffsetSensitivityTests.cs`, `EdgeCaseTests.cs`, `Fixtures\DbfFileBuilder.cs`, `DbfToolsTests.csproj` — read in full
- Live `dotnet build DbfTools/DbfTools.csproj -v:q` — this session — exact list of 14 current nullable/CS warnings captured with file:line:code
- `https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.marshal.ptrtostructure` — fetched this session, confirms generic `PtrToStructure<T>(IntPtr)` applies to `netstandard-2.0`, returns non-nullable `T` for value types
- `.planning/phases/02-api-hardening/02-CONTEXT.md` — the phase's own locked decisions (D-01…D-18), themselves already grounded in source-file citations
- `.planning/phases/01-characterization-test-harness/01-VERIFICATION.md` — confirms Phase 1's actual delivered state (34/34 tests green, Pin 3/4 deferred correctly)

### Secondary (MEDIUM confidence)

- `https://learn.microsoft.com/en-us/dotnet/core/testing/mstest-analyzers/mstest0039` and related MSTest docs pages (via WebSearch) — confirm `Assert.ThrowsExactly<T>` returns the exception instance
- WebSearch results on `System.IO.InvalidDataException` — confirm base class, constructor set, `[Serializable]` attribute (cross-checked against the fact that `KnownDefectsTests.cs:241` already exercises `Assert.ThrowsExactly<ArgumentException>` successfully in this exact test project, proving the throws-assertion pattern works end-to-end today)

### Tertiary (LOW confidence)

- CA2229 analyzer-firing prediction for `DbfFormatException`'s missing serialization constructor (Assumption A1) — not verified by an actual build with the new exception type present, since it does not exist yet

## Metadata

**Confidence breakdown:**
- Standard stack (exception base class, generic marshalling overload): HIGH — both verified against live Microsoft documentation this session, cross-checked against netstandard2.0 applies-to lists
- Architecture / bounds-check placement: HIGH — every current file:line citation was read directly from source this session, not recalled from CONTEXT.md alone
- Nullable-warning inventory: HIGH — captured from a live `dotnet build` run this session, exact and exhaustive (14/14), not estimated
- Pitfalls (especially D-10/D-06e interaction): HIGH — traced through actual current code paths (`DtDbfReader.cs`'s loop bounds, `EdgeCaseTests.cs`'s passing empty-table test) to a verified conclusion, not inferred
- `DbfFormatReason` enum naming: LOW/discretionary — explicitly flagged as Claude's Discretion in CONTEXT.md and in the Assumptions Log here; treat as a strong starting proposal, not a locked contract

**Research date:** 2026-07-13
**Valid until:** Stable for the life of this phase (all findings are either fixed BCL API surface
on netstandard2.0, which does not change, or direct citations of this repository's own current
source, which this phase itself will modify). Re-verify the `dotnet build` warning count if any
task in this phase is re-planned after partial completion — the count will have changed.
