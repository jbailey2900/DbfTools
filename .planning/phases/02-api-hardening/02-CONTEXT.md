# Phase 2: API Hardening - Context

**Gathered:** 2026-07-13
**Status:** Ready for planning

<domain>
## Phase Boundary

Make the library's public contract honest. Callers can distinguish a parse failure from an empty
table; bad offsets throw instead of reading garbage; no CLI-parsing dependency ships in the package;
the public surface is audited down to what consumers actually need, and every public member is
documented.

**Breaking changes are free here.** This is the one window before v1.0.0 freezes the contract.
Every decision below that touches the public surface is now-or-never — after v1.0.0, each becomes a
SemVer major.

Requirements: **API-01 .. API-08** (8 requirements, all mapped to this phase).

**In scope beyond the literal requirements — two defects Phase 1 pinned and explicitly deferred
here** (see D-06, D-07). Both are `KnownDefects`-category tests that currently PASS while asserting
the *wrong* behavior. Fixing them means deliberately editing those tests — that is by design (D-02
of Phase 1): the fix lands as a visible test diff, not silent behavior drift.

**Not in scope:** TFM alignment, `Directory.Packages.props`, centralized version pinning (all Phase
5). The netstandard2.0 retarget itself (Phase 3). Encoding/codepage support, Memo/.DBT support,
fuzzing, resource-limit guards (out of scope for the milestone).

</domain>

<decisions>
## Implementation Decisions

### Exception contract (API-02, API-03)

- **D-01 — `DbfFormatException : InvalidDataException`, with a structured `Reason` enum and a byte
  `Offset`.** The `JsonException.LineNumber`/`BytePositionInLine` pattern, not a bare message string.

  - **Why structured, not message-only:** Phase 1's `DbfFileBuilder.FlipByte` corrupts fixtures at
    *precise byte offsets*, and roadmap criterion #2 names "truncated **or** offset-corrupt" as
    distinguishable cases. A `Reason` enum lets the regression tests assert *which* corruption was
    detected (`ex.Reason == DbfFormatReason.Truncated`) instead of string-matching a message.
  - **Derive from `InvalidDataException`** — this is the BCL's own precedent for corrupt binary
    containers (`ZipArchive`, `DeflateStream`). NOT `FormatException` (that's for value-conversion
    parsing like `int.Parse`). NOT bare `Exception`. `InvalidDataException` deliberately does *not*
    derive from `IOException`, so a caller's `catch (IOException)` won't accidentally swallow a
    format bug.
  - **Three standard constructors only** (parameterless, message, message + innerException).
    **Skip the `SerializationInfo`/`StreamingContext` ctor entirely** — that pattern exists for
    BinaryFormatter-era remoting/AppDomain serialization, which is obsolete even under net48 and has
    no use case here. This matters because Phase 3 retargets to netstandard2.0.
  - **The `Reason` enum must be append-only forever.** Add members; never reorder or remove.
  - **Rejected:** a message-only exception (tests could only assert *that* it threw). **Rejected:** a
    subtype hierarchy (`DbfTruncatedException`, `DbfUnsupportedVersionException`, …) — no BCL
    binary-format reader does this, Crossbow will only ever `catch (DbfFormatException)` and log, and
    it invites taxonomy creep as each new corruption case demands a subtype decision.

- **D-02 — A missing file throws the NATIVE `FileNotFoundException`. Delete the `File.Exists`
  pre-check.** This settles the roadmap's unruled third case. Criterion #2 rules on only two:
  malformed → throw `DbfFormatException`; valid-but-empty → empty list, no throw. Missing file is
  neither — the parser never looked at a byte, so a *format* exception would be lying about what
  failed. Let `File.OpenRead` throw. This is what the BCL does throughout (`ZipArchive`,
  `File.ReadAllText`), and it is a net **deletion** of code, not an addition.
  - Applies to all three entry points, which today each return an empty collection on a missing file
    (`DbfReader.cs:17-20`, `DbfFieldReader.cs:15-16`).

- **D-03 — IO-layer errors propagate UNWRAPPED.** `FileNotFoundException`,
  `DirectoryNotFoundException`, `UnauthorizedAccessException`, `IOException` are surfaced as
  themselves. `DbfFormatException` is reserved *exclusively* for "I opened the file and its bytes
  don't parse as a valid DBF."

- **D-04 — All three entry points share ONE contract.** `ReadDbf<T>()`, `ReadDataTable()`, and
  `DbfFieldReader.ReadDbf()` behave identically on failure. Divergent per-method behavior is exactly
  the dishonesty this phase exists to remove. (Today they differ wildly: one swallows everything to
  `Console.WriteLine`, one bare-rethrows, one has a `finally` and no `catch`.)

- **D-05 — A failed parse throws and returns NOTHING. No partial results.** Today
  `ReadDbf<T>()` catches, prints, and returns whatever partial `records` list it had accumulated —
  a half-populated success value. That ends. Matches `ZipArchive`/`DeflateStream`: a corrupt input
  yields an exception, never a partially-filled result.

### Bounds-check depth (API-04)

- **D-06 — "Bundle 2": crash-floor + explicit value sanity.** In scope:

  | # | Check | Why |
  |---|---|---|
  | a | File is ≥ 32 bytes before marshalling `DbfHeader` | Today `br.ReadBytes(32)` on a 10-byte file returns 10 bytes and `Marshal.PtrToStructure` reads past the buffer |
  | b | Replace `while (13 != br.PeekChar())` with a raw-byte, EOF-safe descriptor loop | `PeekChar()` returns `-1` at EOF and `13 != -1` is TRUE → a file missing its `0x0D` terminator **loops forever**. `PeekChar()` also DECODES using the reader's encoding (UTF-8 by default), so a high byte can throw or misbehave. Three sites: `DbfReader.cs:36`, `DtDbfReader.cs:35`, `DbfFieldReader.cs:35` |
  | c | `recordLen > 0` and `headerLen >= 32` checked **before use**, throwing a named `DbfFormatException` carrying the offending value | Both are `Int16` — negative values are representable. Without this they fail only *incidentally*, via a wrapped CLR exception with a useless message |
  | e | Any `ReadBytes(n)` returning fewer than `n` bytes throws | This is what catches the truncated-file case |

- **D-07 — Explicitly OUT of the bounds-check scope, as FORMAT VALIDATION** (PROJECT.md puts
  "elaborate format validation" out of scope while requiring bounds checks — this is where that line
  falls):
  - **fieldLen-sum vs. `recordLen` cross-check** — a mismatch doesn't cause an out-of-bounds read;
    the record is still read as exactly `recordLen` bytes into a managed buffer either way.
  - **DBF version-byte rejection** (`header.version != 0x03 / 0x83`) — doesn't prevent a garbage
    read, and actively risks false-positive rejection of a legitimate-but-uncatalogued Aloha variant.
    That would be a regression against the real consumer.
  - **Per-field bounds-checking inside the record's `MemoryStream`** — redundant. A short field read
    inside an already-bounded buffer degrades to a shorter-than-expected string, which is a data
    quirk, not a memory-safety issue.
  - **Upfront `numRecords * recordLen` vs. file-length preflight** — functionally redundant with (e);
    catches the same truncation, just earlier. Starts treating `numRecords` as ground truth, which
    edges toward format validation.

  **Grounding:** the threat model is **TRUSTED INPUT, bounds-checked** (PROJECT.md Key Decisions).
  Files come from Aloha POS systems the author controls, not attackers. Do not add hostile-input
  hardening, fuzzing, or resource-limit guards.

### Pin 4 — unsupported type byte on a MAPPED property (API-04)

- **D-08 — THROW `DbfFormatException` with `Reason = UnsupportedFieldType`**, carrying the field
  name, the offending type byte, and the byte offset.

  **The blast radius is narrower than it first appears, and that is why throwing is right.**
  `DbfReader.cs:72-78` already read-and-discards for *undeclared* columns (Phase 1's Defect B fix) —
  type-agnostic, cursor stays aligned. So this throw fires **only when the target class explicitly
  declares a property for a column whose type byte the switch doesn't handle** (N, C, D, F, L, T are
  the handled set). That is arguably always a bug in the model class.

  **What it replaces:** today that exact case consumes **ZERO bytes** and silently misaligns every
  field after it. Crossbow receives garbage and never knows. Throwing converts silent corruption into
  a loud, catchable failure — precisely this phase's goal.

- **D-09 — The unmapped/undeclared path stays SILENT (unchanged).** Phase 1's Defect B fix stands:
  a column with no matching property is read-and-discarded regardless of its type byte. Do **not**
  extend the throw to unmapped columns — that would break reads of any Aloha table that merely
  *contains* a Memo column Crossbow ignores.
  - **Rejected:** silent read-and-discard for declared properties too (the researcher's
    recommendation, and the pattern `DbfFieldReader.cs:86-88` already uses). Rejected because it
    leaves the property at its POCO default with no signal — the caller believes a field populated
    when it never was. Given breaking changes are free *right now* and never again, the loud option
    wins.
  - **Rejected:** `NotSupportedException` — a truer statement ("this library doesn't do Memo") but it
    forces callers to catch two types and sits outside the `DbfFormatException` contract D-01
    establishes.
  - **Rejected:** a "skipped fields" diagnostic collection — new API surface on a stateless static
    method, in a phase shedding surface area.

- **⚠️ CONSUMER-VISIBLE BEHAVIOR CHANGE — for the Phase 7 migration note (DOCS-02).** If a real
  Aloha table has a column of an unhandled type (`'M'`, `'I'`, `'B'`, `'Y'`, …) **and Crossbow's
  model class declares a property for it**, that read now THROWS where it previously returned
  misaligned garbage. This is a fix surfacing, not a new break — but it is a live behavior change.
  Record it alongside the Defect B change already flagged.

### Pin 3 — `DtDbfReader`'s non-exhaustive `'N'` type inference (a latent CRASH)

- **D-10 — DELETE the first-record text sniff. Trust `field.count` alone.** The fix is a *deletion*,
  not a patch.

  `DtDbfReader.cs:56-58` infers a `DataColumn`'s CLR type by sampling the **first record's raw
  text**. If `field.count == 0` but that sampled text contains a `.`, neither inference `if` fires —
  the local `col` still holds the *previous* column's already-table-owned `DataColumn`, and
  `dt.Columns.Add(col)` throws `ArgumentException` ("Column 'FIRST' already belongs to this table"),
  killing the read for the entire file.

  `field.count` is the DBF format's **own declared scale** (the decimal-places byte in the field
  descriptor). Trusting it is deterministic across all records rather than guessing from record 1,
  and it removes the defect at the root instead of adding a fallback branch to a heuristic that is
  unsound by construction.
  - **Rejected:** making the sniff exhaustive with a widen-to-decimal fallback — keeps two
    overlapping type-inference mechanisms and only moves the crash surface (a *later* record with a
    different shape than record 1 still breaks downstream parsing).
  - **Rejected:** throwing on ambiguity — punishes the caller for an ambiguity the parser can resolve
    deterministically.

- **D-11 — FOLD IN a related latent bug the research surfaced in the same code path.** Even after
  D-10, `DtDbfReader`'s row-fill (~lines 113-114) calls `long.Parse(number)` when `field.count == 0`,
  while the `isNumber()` gate uses `decimal.TryParse` — which **accepts values containing a decimal
  point**. So a *later* record (not just record 1) with a stray `.` in a `count == 0` column still
  throws a raw, unwrapped `FormatException`. **Not pinned by any existing test.** Fix it and add a
  fixture. It is the same defect class, same file, and the file is already open.

### Public API surface (API-07)

- **D-12 — MINIMAL surface: `DbfReader` and nothing else.**

  | Type | v1.0.0 visibility |
  |---|---|
  | `DbfReader` (`ReadDbf<T>`, `ReadDataTable`) | **public** |
  | `DbfFormatException` + its `Reason` enum | **public** (callers must catch it) |
  | `DbfFieldReader` | **internal** |
  | `FieldDescriptor` | **internal** |
  | `DbfHeader` | **internal** |

  - **Why:** the package is **private** and effectively single-consumer. Crossbow calls exactly one
    method, `ReadDbf<T>(path)`. Keeping the marshalled structs public would **freeze the
    `[StructLayout(Pack = 1)]` layout — camelCase interop field names (`fieldName`, `fieldLen`,
    `numRecords`) and all — into the permanent v1.0.0 contract**, at the one moment in the project's
    life when that is free to avoid. The .NET Framework Design Guidelines treat a struct's field
    layout as an observable contract, not an implementation detail.
  - **`[InternalsVisibleTo]` is required for three projects:** `DbfToolsTests` (its `DbfFileBuilder`
    calls `Marshal.SizeOf(typeof(DbfHeader))` directly — needed regardless of this decision),
    `Dbf2ClassGenerator` (consumes `DbfFieldReader` + reads `FieldDescriptor` fields), and
    `DbfToCsv`. One line each. **Missing one breaks that project's build — do not forget.**
  - **API-01 is still satisfied literally:** `DbfFieldReader.ReadDbf()` returns
    `List<FieldDescriptor>` instead of `ArrayList`. It is simply an *internal* signature now. No
    `ArrayList` remains anywhere in the library (criterion #1).
  - **Rejected:** a public `DbfFieldReader` returning a clean public `DbfField` DTO (PascalCase
    `Name`/`Type`/`Length`/`DecimalCount`, structs internal) — genuinely the right shape *if* schema
    analysis were a supported public feature, and it is what `DbfDataReader`/`NDbfReader` do. But
    nothing outside this repo consumes it, and the milestone is explicitly reducing moving parts.
  - **Rejected:** status quo with everything public. Converts a free decision into a permanent one
    for no benefit.

- **D-13 — Naming fixes (free now, breaking later):**
  - `DBFHeader` → **`DbfHeader`**. The file is *already* named `DbfHeader.cs`; only the type
    disagrees. Matches .NET acronym casing (3+ letters are Pascal-cased).
  - **Delete the public `isNumber`** (`DtDbfReader.cs:201`) — a camelCase accidental leak of an
    internal helper. Dedupe with `DbfReader.cs`'s separate `private static IsNumber` (the two are
    near-duplicates). Keep exactly one, `private`/`internal`.
  - `ReadDbf(string)` → **`ReadDataTable(string)`**. Today the generic and non-generic overloads
    differ only by generic-ness, which makes call sites ambiguous to read and makes the API-08 XML
    docs awkward (two members sharing a name for unrelated return shapes). **Crossbow is unaffected**
    — it calls `ReadDbf<T>()`. Only `DbfToCsv` changes, and it is already being touched (D-14).
  - `DbfReader` stays a `partial class` split across `DbfReader.cs` / `DtDbfReader.cs`. Purely
    organizational, no SemVer implication, cleanly separates the two output shapes.

### Console-tool fallout (API-01, API-05)

- **D-14 — KEEP THE SOLUTION GREEN.** Phase 2 absorbs the *exact minimum* edits to keep both console
  tools compiling — and nothing more. TFM alignment and `Directory.Packages.props` remain Phase 5.

  **This is forced by the project's own downstream gates:** Phase 3 stands up a CI workflow that
  builds + tests the solution on every push (blocking), and Phase 4 criterion #2 requires a **fresh
  clone to build the solution** with zero dangling-project warnings. A library-only Phase 2 breaks
  `dotnet build DbfTools.sln` **on the very commit that lands API-01/API-05** and leaves it broken
  through two phases — which is precisely the "doesn't build from a clean checkout" disease this
  milestone exists to cure.

- **D-15 — `DbfToCsv` breaks for TWO INDEPENDENT REASONS. Both must be fixed.** ⚠️ This is the
  landmine — verified against the csproj, not assumed.

  `DbfToCsv.csproj` declares **no** `PackageReference` to `CommandLineParser` at all — only a
  `ProjectReference` to `DbfTools`. Under NuGet's PackageReference model, `compile` and `runtime`
  assets are **not** in the default `PrivateAssets` set, so they **flow transitively** across
  `ProjectReference` edges. `DbfToCsv/Program.cs` is therefore borrowing *two different things* from
  `DbfTools` today:

  1. **the `Options` type itself** — `DbfTools/Options.cs` declares `public class Options` in the
     **global namespace** (no `namespace` block), compiled into `DbfTools.dll`, and
     `DbfToCsv/Program.cs:6` does `Parser.Default.ParseArguments<Options>(args)`.
  2. **the `CommandLine` namespace and `Parser` type themselves** — flowed transitively from
     `DbfTools`'s own `PackageReference`, which is why `Program.cs:3`'s `using CommandLine;` resolves
     today with no direct reference.

  Deleting `Options.cs` fixes neither on its own. **`DbfToCsv.csproj` needs its OWN direct
  `<PackageReference Include="CommandLineParser" Version="2.9.1" />` regardless of how the `Options`
  question is resolved.** That is not Phase 5 polish; it is the mechanical minimum.

- **D-16 — MOVE `Options.cs` into `DbfToCsv`; don't rewrite it.** `git mv DbfTools/Options.cs
  DbfToCsv/Options.cs`, wrap it in `namespace DbfToCsv`, mark the class `internal`. Its help text
  ("Path to the source .dbf file" / "destination .csv file") is already DbfToCsv-flavored — it was
  correctly authored and merely misfiled. A rewrite reaches an identical end state through a noisier
  diff and a git-blame trail implying authorship that didn't happen.
  - **Rejected:** switching `DbfToCsv` to `System.CommandLine`, or dropping the parser for two
    positional args. Legitimate, but that is tool modernization — Phase 5's job.
  - `Dbf2ClassGenerator` is **unaffected** by API-05: it declares its own `CommandLineParser`
    `PackageReference` and its own verb-based option classes. Criterion #4 says `CommandLineParser`
    must not appear in the **library** project — not that it leaves the repo.

- **D-17 — The API-01 ripple into `Dbf2ClassGenerator` is one signature.** `Common.cs`'s
  `GenerateCSharpClass(DbfFieldReader, ArrayList, string)` → `List<FieldDescriptor>`, and its now-dead
  `using System.Collections;` drops out. **Both call sites (`Tasks/SingleRun.cs:44`,
  `Tasks/BatchRun.cs:37,39`) declare their intermediate with `var`, so they adapt automatically** —
  verified. Single-file, single-signature, low-risk.

### Nullable + LangVersion (API-06)

- **D-18 — Clear the nullable warnings now; the `LangVersion` raise is anticipatory.**
  `DbfTools.csproj` **already carries `<Nullable>enable</Nullable>`** on net8.0 — criterion #4's real
  ask is *zero nullable warnings*, which the current code does not deliver (e.g. `BinaryReader br =
  null;`, `object value = null;` — the latter is dead code and should just be removed). Pin
  `<LangVersion>` explicitly now so the Phase 3 netstandard2.0 retarget (whose C# 7.3 default
  *rejects* nullable reference types) is a TFM change and nothing else. Deleting the `File.Exists`
  pre-checks (D-02) and the `catch`-and-return-partial (D-05) removes several of the nullable
  offenders outright.

### Claude's Discretion

- Exact member names of the `DbfFormatReason` enum, and its granularity (subject to D-01's
  append-only rule).
- The precise `DbfFormatException` message wording and how field name / type byte / offset are
  formatted into it.
- Test class/file decomposition for the new throws-assertions, and which existing fixtures get reused
  vs. newly built via `DbfFileBuilder`.
- Whether `using` statements replace the `try`/`finally` + `.Close()` resource handling (and the
  `GCHandle.Alloc` → `try`/`finally` → `Free()` leak fix) as part of this phase — both are in these
  exact files and are cheap; fold them in if they land cleanly.
- Whether the property-lookup reflection cache (hoisting `typeof(T).GetProperty` out of the
  per-record loop) is worth doing here. It is a pure-internal optimization with no contract impact —
  take it only if it falls out naturally, since it is not a requirement.

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Phase scope and requirements
- `.planning/ROADMAP.md` § "Phase 2: API Hardening" — the 5 success criteria. Note criterion #2's
  precise wording ("truncated or offset-corrupt … throws `DbfFormatException` … while … zero records
  returns an empty list without throwing — a test asserts both, **distinctly**") drives D-01.
- `.planning/ROADMAP.md` § "Sequencing Rationale" — why Phase 2 must precede the netstandard2.0
  retarget (retarget an API that is already final, so a failure is unambiguously about targeting).
- `.planning/REQUIREMENTS.md` § "API Hardening (API)" — API-01 through API-08.
- `.planning/PROJECT.md` § "Constraints" and § "Key Decisions" — **especially the "Threat model =
  trusted input, bounds-checked" decision**, which is the calibration input for D-06/D-07. Also the
  three "(emerged, Phase 1)" Active requirements, which are Pins 3 and 4 and the Defect B migration
  note.

### Prior phase context (locked decisions — do NOT re-litigate)
- `.planning/phases/01-characterization-test-harness/01-CONTEXT.md` — D-03a (the `DbfFileBuilder`
  escape hatches were designed FOR this phase's malformed-file tests), D-04 (the offset-sensitivity
  mutation test **will be rewritten here** to expect a throw rather than `AreNotEqual` — this is
  anticipated, scoped work), D-06 (MSTest 4.x: `Assert.ThrowsExactly`, `[ExpectedException]` is
  **removed** — the throws-API change lands exactly here), D-02 (the `KnownDefects` category).

### Code under change
- `DbfTools/DbfReader.cs` — `ReadDbf<T>()`. The `catch (Exception) { Console.WriteLine(...) }` +
  partial-return at lines 215-224 (D-05). The `File.Exists` pre-check at 17-20 (D-02). The
  `PeekChar()` loop at 36 (D-06b). The type switch at 83-209 needing its `default:` arm (D-08). The
  unmapped-column read-and-discard at 72-78 — **Phase 1's Defect B fix; leave it alone** (D-09).
  Dead `object value = null;` at 82 (D-18).
- `DbfTools/DtDbfReader.cs` — the `'N'` inference crash at 56-58 (D-10); the `long.Parse` row-fill
  bug at ~113-114 (D-11); the bare `catch (Exception) { throw; }` at ~185; the public `isNumber` leak
  at 201 (D-13).
- `DbfTools/DbfFieldReader.cs` — `ArrayList` → `List<FieldDescriptor>` (API-01). Its existing
  `default:` read-and-discard arm at 86-88 is the precedent D-08 *departs from* — note the departure
  deliberately.
- `DbfTools/Structs/DbfHeader.cs` — `DBFHeader` → `DbfHeader` (D-13). `Pack = 1` layout is
  **load-bearing** — rename the type, never the fields' order or size.
- `DbfTools/Structs/FieldDescriptor.cs` — becomes `internal` (D-12). Same layout warning.
- `DbfTools/Options.cs` + `DbfTools/DbfTools.csproj` — deleted / `PackageReference` removed (API-05).

### Files that MUST change in lockstep (D-14, D-15, D-16, D-17)
- `DbfToCsv/DbfToCsv.csproj` — needs its **own** `CommandLineParser` `PackageReference` (D-15).
- `DbfToCsv/Program.cs` — lines 3 and 6; also `ReadDbf` → `ReadDataTable` (D-13).
- `DbfToCsv/Options.cs` — new home for the moved file (D-16).
- `Dbf2ClassGenerator/Common.cs` — `GenerateCSharpClass`'s `ArrayList` parameter → `List<FieldDescriptor>` (D-17).
- `DbfToolsTests/KnownDefectsTests.cs` — **Pin 3 and Pin 4's tests must be deliberately rewritten**
  to assert the new correct behavior (they currently PASS while asserting the bugs). Same fixture
  bytes; only the expectations change. This is the visible test diff that makes the fix explicit.

### Codebase maps
- `.planning/codebase/CONCERNS.md` — the bounds-checking, resource-disposal, `GCHandle` leak, and
  exception-swallowing sections all describe THIS phase's work. **Caveat: it was written before the
  threat model was narrowed** — it recommends hostile-input hardening (path-traversal guards, version
  rejection, resource limits) that PROJECT.md has since ruled OUT OF SCOPE. Read it for the defect
  inventory, not for the recommended depth. D-06/D-07 are authoritative on depth.

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- **`DbfToolsTests/Fixtures/DbfFileBuilder`** — already has everything this phase's malformed-file
  tests need, by design (Phase 1 D-03a): explicit `headerLen`/`recordLen`/`numRecords` overrides, raw
  byte injection, `Build()` → `byte[]`, `FlipByte(bytes, offset, value)`, `WriteToTempFile`. **Do not
  hand-author malformed bytes** — the builder was built for exactly this.
  `KnownDefectsTests.cs:112-119` shows the post-`Build()` byte-patch idiom (it patches a field
  descriptor's type byte from `'C'` to `'M'` at offset 75 to synthesize Pin 4's fixture).
- **The 34-test Phase 1 suite is the regression net.** Criterion #1 is that every fixture test still
  passes **by value** after the refactor. Run it after each atomic change, not just at the end.
- **`DbfToolsTests/GlobalUsings.cs`** — `global using Microsoft.VisualStudio.TestTools.UnitTesting;`
  is established; new test files need no MSTest `using`.

### Established Patterns
- **MSTest 4.x throws-assertion API is `Assert.ThrowsExactly<T>(() => ...)`.** `[ExpectedException]`
  was REMOVED in 4.x. `KnownDefectsTests.cs:241` already uses `ThrowsExactly` — copy that shape.
- Struct marshalling via `GCHandle.Alloc(buffer, GCHandleType.Pinned)` + `Marshal.PtrToStructure`.
  The `GCHandle` is `Free()`d without a `try`/`finally`, so an exception between `Alloc` and `Free`
  pins the buffer forever — and this phase *adds* throwing paths near those calls. Worth the
  `try`/`finally` (see Claude's Discretion).
- Fixture data must be **heterogeneous and non-sentinel** (Phase 1 D-04) — distinct, non-zero,
  non-repeating values per field, varying field lengths. A parser reading a wrong offset must produce
  a visibly wrong value.
- All strings ASCII. `Pack = 1`, no padding, fixed record stride with a 1-byte delete flag
  (`0x20` live / `0x2A` deleted).

### Integration Points
- **The library's ONLY external consumer is Crossbow**, calling `DbfReader.ReadDbf<T>(path)`. It is
  net48, same author, updated in lockstep. It is *not* in this repo and is *not* updated by this
  phase — but every behavior change here (D-02, D-05, D-08) must reach the Phase 7 migration note
  (DOCS-02).
- **In-repo consumers:** `DbfToCsv` (→ `ReadDataTable`) and `Dbf2ClassGenerator` (→ `DbfFieldReader`
  + `FieldDescriptor`). Both go behind `[InternalsVisibleTo]` under D-12 and both need edits (D-14).
- **The parser must stay netstandard2.0-compatible** (Phase 3). No `Span<T>`, no modern-only BCL
  surface, in anything written here.

### Landmines
- ⚠️ **`DbfToCsv` breaks for TWO reasons, not one** (D-15). Fixing only the `Options` class leaves a
  second, unrelated compile error on `using CommandLine;`.
- ⚠️ **`PeekChar()` decodes with the reader's encoding**, not raw bytes. Replacing it is not just an
  EOF guard — it is also removing a latent decoding hazard on high bytes.
- ⚠️ **The `KnownDefects` category now contains a MIX**: Defect A and Defect B's tests assert
  *correct* behavior (fixed in Phase 1); Pins 3 and 4 still assert *buggy* behavior. "All tests pass"
  does not mean "no known bugs" — read the category's comments before trusting a green run.
- ⚠️ **Phase 1's offset-sensitivity mutation test (`OffsetSensitivityTests.cs`) asserts
  `AreNotEqual(knownGood, actual)`** — i.e. it expects corruption to produce *different garbage*.
  Once D-06 lands, that corrupted fixture will **THROW** instead. This test MUST be rewritten. Phase
  1 anticipated this explicitly (D-04: "Known future churn, accepted"). It is not a regression.

</code_context>

<specifics>
## Specific Ideas

- **The exception `Reason` enum is what makes criterion #2 testable "distinctly."** The criterion's
  own wording distinguishes truncated from offset-corrupt. Without a structured reason, the test can
  only assert *something* threw and the two cases collapse into one. Pair each `Reason` member with
  at least one `DbfFileBuilder` fixture that provokes exactly it.
- **Pin 4's throw is the phase's thesis in miniature.** It replaces silent misaligned garbage with a
  loud, catchable failure. Where a similar choice arises elsewhere in the phase and the threat model
  doesn't forbid it, prefer loud.
- **But the loudness stops at the mapped/unmapped boundary** (D-09). Undeclared columns stay silent.
  The distinction is deliberate: a *declared* property for an unsupported column is a bug in the
  caller's model class; an *undeclared* one is just a column the caller doesn't care about.
- **Sequencing note for the planner:** D-12 (`internal` + `[InternalsVisibleTo]`) and D-14 (tool
  edits) touch the same projects. Landing the surface change without the tool edits in the same
  commit leaves the solution red. Keep them together, or order them so the build is green at every
  commit.

</specifics>

<deferred>
## Deferred Ideas

- **`Stream` / `byte[]` overload on `DbfReader`** — would remove the harness's temp-file dance. Phase
  1 deferred it *into* this phase, but it is **not** in API-01..API-08, and — uniquely among
  everything in this phase — it is **strictly additive**, so it carries **zero SemVer cost if added
  after v1.0.0**. It is the one item here that is *not* now-or-never. Deferred past v1.0.0; revisit
  alongside whatever actually needs the temp-file-free path.
- **A public `DbfField` DTO + public `DbfFieldReader`** (schema analysis as a supported public
  feature, the `DbfDataReader`/`NDbfReader` shape) — rejected for v1.0.0 under D-12 because nothing
  outside this repo consumes it. If DbfTools is ever reused beyond Crossbow, this is the right shape
  to add; adding a *new* public type later is additive and non-breaking.
- **A "skipped fields" diagnostic surface** on `ReadDbf<T>()` — rejected under D-08 as new API
  surface in a phase shedding it. Belongs to a separate observability effort, if ever.
- **Encoding / codepage support** — v2 (ENC-01). The ASCII assumption stands this milestone.
- **Actual Memo / `.DBT` support** — out of scope for the milestone. D-08 makes an unsupported Memo
  column *fail loudly*; it does not make it *work*.
- **TFM alignment, `Directory.Build.props`, `Directory.Packages.props`, `PublishTrimmed=false`** —
  Phase 5. Explicitly kept out of D-14's minimum.
- **Migration-note entries** (Phase 7, DOCS-02) — accumulate: Defect B's behavior change (flagged in
  Phase 1), plus D-02 (missing file now throws), D-05 (no partial results), D-08 (declared+unsupported
  column now throws), D-13 (`ReadDbf` → `ReadDataTable`), and the `DbfToolsNet` → `DbfTools` namespace
  change.

</deferred>

---

*Phase: 2-API Hardening*
*Context gathered: 2026-07-13*
