# DbfTools

## What This Is

DbfTools is a .NET library that reads legacy dBASE/DBF files — parsing the binary
format byte-by-byte via struct marshalling — and maps records into typed objects or
an ADO.NET `DataTable`. This milestone is not about new features. It hardens the
existing library, brings it to current standards, and ships it as a properly
versioned NuGet package on GitHub Packages so downstream projects can consume it as
a normal `PackageReference`.

The immediate consumer is **Crossbow**, a .NET Framework 4.8 console app that reads
Aloha POS DBF tables and cannot function without this library.

## Core Value

**Crossbow can build from a clean checkout on a fresh machine with no manual DLL steps.**

If everything else slips, that must hold. Today it does not: Crossbow links against a
hand-obfuscated DLL from February 2024 that lives in a gitignored `bin/` folder on one
machine and cannot be reproduced by CI.

## Context

### Why now

A separate project — consolidating the Crossbow POS tool and its ingest API into one
repo — is **blocked on this**. Crossbow calls `DbfReader.ReadDbf<T>(path)` to read
Aloha POS DBF tables, and currently consumes DbfTools as a prebuilt DLL via a hint path:

```
..\..\DbfTools\DbfToolsNet\bin\Release\DbfToolsNet_Secure\DbfToolsNet.dll
```

That path breaks the moment Crossbow moves repos. DbfTools is the foundation and needs
to be solid before anything is built on top of it.

### What the code actually is (established by inspection, 2026-07-13)

**`DbfTools` and `DbfToolsNet` are the same parser.** A file-by-file diff of all five
shared sources (`DbfReader.cs`, `DbfFieldReader.cs`, `DtDbfReader.cs`,
`Structs/DbfHeader.cs`, `Structs/FieldDescriptor.cs`) found only:
- a namespace difference (`DbfTools` vs `DbfToolsNet`),
- three explicit `using` lines the Framework project needs because it is a non-SDK
  project without `ImplicitUsings`,
- trivial whitespace.

There is **zero behavioral difference** — no `#if` blocks, no framework-specific code.
They diverged solely because `DbfToolsNet` is a legacy non-SDK csproj on net48 while
`DbfTools` is SDK-style on net8.0. This is exactly what `netstandard2.0` solves.

**`_Secure` is not a build configuration.** It appears in no `.csproj`, `.sln`, or
`.props`. It is the output folder .NET Reactor writes to (`<AssemblyName>_Secure`).
Two Reactor projects exist (`DbfTools.nrproj`, `DbfToolsNet/DbfToolsNet.nrproj`,
UTF-16, ~22 KB each) configured for obfuscation, control-flow level 9, and string
encryption.

The DLL Crossbow links against is dated **2024-02-22**, is **not tracked by git**, and
sits in a **gitignored `bin/` folder**. The hint path is the symptom; the
unreproducible obfuscated artifact is the disease. Obfuscation is also actively
hazardous here: the parser maps DBF columns to properties **by name via reflection**
(`PropertyInfo.SetValue`), and obfuscation renames symbols and encrypts strings.

**Test coverage is effectively zero.** One test method asserts only `IsNotNull` and
`Count > 0` — it validates not a single field value. Every type converter
(`N`, `C`, `D`, `F`, `L`, `T`), deleted-record skipping, date parsing, the min/max
statistics, and the entire `DataTable` path are unverified. `DbfToolsNet` — the
assembly Crossbow actually ships — has no tests at all. The test hardcodes
`d:\sample.dbf`, so it passes on one machine and fails everywhere else, even though an
identical `sample.dbf` is already committed at `DbfToolsTests/sample.dbf`. The `Sample`
model has a field typed `public object ASD` — a column nobody classified.

### Repo state

- GitHub: `jbailey2900/DbfTools`, **private**, default branch `master`.
- **No CI workflows exist** (`.github/workflows/` absent).
- README is a single line.
- Projects: `DbfTools` (net8.0), `DbfToolsNet` (net48, legacy csproj), `DbfToCsv`
  (net10.0), `Dbf2ClassGenerator` (net8.0), `DbfToolsTests` (net8.0, MSTest).

## Requirements

### Validated

<!-- Inferred from existing code — shipped and relied upon in production by Crossbow. -->

- ✓ Parse DBF header and field descriptors via struct marshalling — existing
- ✓ `ReadDbf<T>()` maps DBF records to typed objects by reflection — existing
- ✓ `ReadDbf()` maps DBF records to an ADO.NET `DataTable` with inferred column types — existing
- ✓ Skip records flagged as deleted (`*` / 0x2A) — existing
- ✓ Convert DBF field types N, C, D, F, L, T — existing
- ✓ `DbfFieldReader` computes min/max statistics for numeric fields — existing
- ✓ Consumable from .NET Framework 4.8 (via the DbfToolsNet copy) — existing
- ✓ DbfToCsv converts a DBF file to CSV — existing
- ✓ Dbf2ClassGenerator generates a C# class from a DBF schema (single + batch) — existing
- ✓ Prove parser correctness with synthetic byte-level fixtures covering every DBF field type — Phase 1
- ✓ Add optional local integration tests against real Aloha tables that skip when absent — Phase 1
- ✓ Fix the hardcoded `d:\sample.dbf` test path to use the committed fixture — Phase 1
- ✓ Fix Defect A: `'T'` (timestamp) fields consumed zero bytes, misaligning every subsequent field — Phase 1
- ✓ Fix Defect B: an unmapped column's `continue` skipped its bytes, desyncing the record cursor — Phase 1

### Active

<!-- This milestone. Hypotheses until shipped and validated. -->

- [ ] Consolidate to a single `netstandard2.0` library; delete `DbfToolsNet`
- [ ] Remove .NET Reactor obfuscation entirely (delete both `.nrproj` files)
- [ ] Remove `CommandLineParser` dependency and `Options.cs` from the library
- [ ] Replace `ArrayList` with `List<FieldDescriptor>` in `DbfFieldReader`
- [ ] Stop swallowing exceptions in `ReadDbf<T>()`; let errors propagate
- [ ] Bounds-check binary reads so a bad offset throws rather than reading adjacent memory
- [ ] **(emerged, Phase 1)** Fix `DtDbfReader`'s non-exhaustive `'N'` type inference — a `count == 0`
      field whose first record contains a `.` re-adds an owned `DataColumn` and throws
      `ArgumentException`, killing the read for the whole file. Pinned green in `KnownDefectsTests`.
- [ ] **(emerged, Phase 1)** Fix the unsupported-type-byte residue — a MAPPED property whose column
      carries a type byte the switch has no case for (e.g. `'M'` Memo) still reads zero bytes and
      misaligns every following field. Defect B's fix covers unmapped columns only. Needs a
      read-and-discard `default` arm (Phase 2 / API-04). Pinned green in `KnownDefectsTests`.
- [ ] **(emerged, Phase 1)** Document the Defect B consumer-visible behavior change in the Phase 7
      migration notes (DOCS-02) — Crossbow's results WILL change for tables with undeclared columns.
- [ ] Publish to GitHub Packages as a versioned NuGet package via CI on git tag
- [ ] Solve private-repo package restore auth (`read:packages` PAT + `nuget.config`)
- [ ] Modernize `DbfToCsv` and `Dbf2ClassGenerator` onto consistent TFMs against the consolidated library
- [ ] Disable `PublishTrimmed` on `DbfToCsv` (dormant landmine vs. reflection-based mapping)
- [ ] Ship as **v1.0.0** (SemVer, tag-triggered), MIT licensed
- [ ] Prove the published package restores AND runs from a .NET Framework 4.8 consumer

### Out of Scope

- **New parsing features** — this milestone is hardening only; no new DBF capabilities
- **Fuzz testing** — input comes from POS systems the user controls; not attacker-supplied
- **Resource-limit guards / elaborate format validation** — same reason; bounds checks
  are the agreed depth. (Note: this deliberately narrows the original "hostile input"
  framing after establishing the real threat model.)
- **Committing real Aloha POS data to git** — permanent PII/payment-data exposure;
  real tables stay outside the repo
- **Keeping obfuscation** — buys nothing for a private package consumed by its own
  author, makes the build unreproducible, and endangers reflection-by-name mapping
- **Multi-targeting `net8.0` alongside `netstandard2.0`** — deferred; `netstandard2.0`
  alone serves both net48 and modern .NET. Revisit only if perf demands it.
- **Making the package public** — stays private for now
- **The Crossbow cutover itself** — lives in a different repo. This milestone ends at a
  published package proven restorable and runnable from net48. Swapping Crossbow's hint
  path for a `PackageReference` is tracked as a separate effort.

## Constraints

- **Compatibility**: The library MUST remain consumable from **.NET Framework 4.8** —
  Crossbow is net48 and is not being migrated. This is what forces `netstandard2.0`.
- **Consumer coupling**: Crossbow calls `DbfReader.ReadDbf<T>(path)`. Breaking changes
  are permitted because the same author controls both repos, but Crossbow must be
  updated in lockstep (namespace `DbfToolsNet` → `DbfTools`).
- **Reflection-based mapping**: The parser maps columns to properties by name. Anything
  that renames symbols (obfuscation, aggressive trimming) will silently break it.
- **Binary layout**: Struct layouts must exactly match the DBF spec.
  `[StructLayout(LayoutKind.Sequential, Pack = 1)]` is load-bearing — reordering or
  resizing fields breaks file reading.
- **Private package auth**: GitHub Packages on a private repo requires a `read:packages`
  PAT to **restore**, not just publish. Every machine and CI runner that builds Crossbow
  needs this configured.
- **No PII in git**: Real Aloha POS tables must never be committed. Git history is
  effectively permanent.
- **Encoding**: All string fields are parsed as ASCII. This assumption is embedded
  throughout and is not being revisited this milestone.

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Consolidate to ONE library targeting `netstandard2.0`; delete `DbfToolsNet` | Diff proved the two projects are the same parser with zero behavioral difference. `netstandard2.0` serves both net48 and modern .NET from one source. | ✓ **Validated — Phase 4.** The 8 `DbfToolsNet/` files and the solution entry are gone; `dotnet sln list` shows 4 projects; the 69 net48 + 75 net8.0 fixtures pass unchanged against the single `netstandard2.0` library. |
| Package id + namespace stays `DbfTools` | Cleaner name than a `Net`-suffixed netstandard library. Cost is a one-line `using` change in Crossbow. | — Pending |
| Drop .NET Reactor obfuscation | It is the root cause of the unreproducible build, buys nothing for a self-consumed private package, and endangers reflection-by-name property mapping. | ✓ **Validated — Phase 4.** Both `.nrproj` files deleted; a CI guard step in the `test` job now fails the build on any tracked `.nrproj` or on any `_Secure` / `DbfToolsNet` / `.NET Reactor` reference in a build input — proven to DETECT, not merely assert: it went red on the real files before the deletion and green after (D-06). |
| Breaking changes permitted; ship v1.0.0 | Author controls both repos, so consumer moves in lockstep. Enables fixing `ArrayList`, exception swallowing, and missing bounds checks properly rather than bolting on parallel APIs. | — Pending |
| Threat model = trusted input, bounds-checked | Files come from POS systems the author controls, not attackers. Bounds-check reads; skip fuzzing and resource-limit guards. Narrows the original "hostile input" brief. | — Pending |
| Synthetic byte-level fixtures are the correctness oracle | Real Aloha tables can't be committed (PII), but CI must cover every field type. Synthetic fixtures are the only way to do both — and they're better anyway, since we control the expected values exactly. | ✓ **Validated — Phase 1.** `DbfFileBuilder` emits DBF bytes with zero dependency on the parser (no bootstrap circularity), proven byte-identical to an independent hand-authored oracle. It then caught two real defects. |
| Real Aloha tables = optional, local, skip-when-absent | Keeps genuine POS data out of git permanently while preserving a real-data smoke test. | ✓ **Validated — Phase 1.** Path lives only in `DBFTOOLS_ALOHA_PATH`; excluded from CI at *discovery* time by category filter, not at runtime. `.gitignore` refuses all DBF-family extensions with one negation for the synthetic fixture. |
| Console tools stay and get modernized | `DbfToCsv` and `Dbf2ClassGenerator` remain useful; they move onto consistent TFMs against the consolidated library. | — Pending |
| SemVer, tag-triggered releases | Push `v1.0.0` → CI builds, tests, packs, publishes. Explicit and controlled. | — Pending |
| Package is MIT licensed | Zero-friction standard expression. The repo stays private regardless; the license only matters if the code is ever shared. | — Pending |
| Milestone ends at a published, proven package — NOT at the Crossbow cutover | Crossbow is a different repo. Scoping this roadmap to what it actually controls keeps it honest. Definition of done: v1.0.0 restored and executed from a net48 consumer. | — Pending |
| "Compiling is not proof" — a net48 test project must EXECUTE against the library | netstandard2.0 builds clean against net48 but can still fail at runtime (facade assemblies, binding redirects). `DbfToolsNet` is the fallback and must not be deleted until the net48 smoke test is green. | ✓ **Validated — Phase 4.** Superseded: the net48 smoke test went green in Phase 3 (COMPAT-02, 69/69 under a real net48 desktop CLR), and the fallback was deleted only afterward, on that authority. |
| Characterization tests come FIRST, before any breaking change | The parser is byte-level with zero meaningful coverage. Refactoring it without a regression oracle is changing a binary parser blind. | ✓ **Validated — Phase 1, and it paid for itself immediately.** The regression net was built first (plans 02–07), and only then were Defects A and B fixed (plan 08). The net is what proved the fix consumed exactly the right byte count and reached no further than intended. |
| Real Aloha tables available locally for optional integration tests | Skip-when-absent tests give a genuine real-data smoke test; excluded from CI by category filter (MSTest's `Assert.Inconclusive` currently fails builds rather than skipping). | ✓ **Validated — Phase 1.** See above. |
| Pin known defects as PASSING tests rather than fixing or ignoring them | A test asserting today's buggy behavior turns Phase 2's fix into a visible, deliberate test edit instead of a silent behavior drift. Five defects are pinned green in `KnownDefectsTests`. | ✓ **Validated — Phase 1.** Caveat to carry: "34 tests pass" now includes tests that assert on *buggy* behavior on purpose. Read the category before trusting a green run. |
| Fix Defects A and B in Phase 1 despite it being a "test-only" phase | Both were discovered *by* the new fixtures and are pure correctness bugs, not behavior changes to be negotiated. Fixing them under a full regression net is safer than carrying them into a phase that is also restructuring the API. | ✓ **Shipped — Phase 1.** Defect B is a **consumer-visible behavior change**: Crossbow silently read misaligned garbage for undeclared columns and now reads correctly. Must reach Phase 7's migration notes (DOCS-02). |
| `DbfFormatException` derives from `System.Exception`, not `InvalidDataException` | The planned base type `System.IO.InvalidDataException` is `sealed` in the BCL and cannot be inherited. Deriving from `Exception` preserves the actual intent — a format defect must NOT be catchable as an `IOException`, so a caller's `catch (IOException)` cannot silently swallow it. | ✓ **Shipped — Phase 2.** Phase docs written before execution still say `InvalidDataException`; the code is source of truth. Carry into Phase 7 migration notes (DOCS-02). |
| Reject DBF columns whose names are illegal C# identifiers — never rewrite them | A code review proposed rewriting illegal names (`2ND_QTR` → `_2ND_QTR`). But the parser maps columns to properties **by name** via reflection, so a renamed property is never populated — that trades a loud compile error for silent data loss. Rejecting is loud; rewriting is not. | ✓ **Shipped — Phase 2.** Same class of hazard as obfuscation: anything that renames symbols silently breaks reflection-by-name mapping. |
| Numeric and date parsing pinned to `CultureInfo.InvariantCulture` | DBF numeric fields are ASCII with a `.` decimal separator by spec. The original code used culture-sensitive `decimal.Parse`, which on a comma-decimal locale parses `"1234.56"` as **123456** — silently corrupting money read from Aloha POS tables. | ✓ **Shipped — Phase 2.** Found by code review, not by the test suite: the existing tests were already invariant-pinned, so they passed while the parser would have returned garbage on a de-DE machine. |
| `DbfToolsNet` deleted (commit `ae6ec1827c423135da2fe6aeccbc325b7a651607`) — **DO NOT RESTORE THIS** | The deleted parser is the pre-Phase-1 parser, known to corrupt data: Defect A (`'T'`-field misalignment) and Defect B (unmapped-column cursor desync) — none of Phase 2's `DbfFormatException`, bounds checks, or culture-invariant parsing. Restoring it would silently reintroduce data corruption. | ✓ **Recorded — Phase 4.** Deletion commit `ae6ec1827c423135da2fe6aeccbc325b7a651607`. Last-resort binary hatch only, never restore from source: the Feb-2024 obfuscated DLL, md5 `7bc45e99994430fe0fdb45cd450e6941`, survives in three byte-identical copies in other repos (`POSabilitiesCytoplasm/DbfToolsNet.dll`, `HouseReport/HouseReport/bin/Release/DbfToolsNet.dll`, `HarborDocks.Labor/HarborDocks.Labor/bin/Release/DbfToolsNet.dll`). Carry-forward for Phase 7/DOCS-02: Crossbow must migrate `using DbfToolsNet` → `using DbfTools`. |

## Evolution

This document evolves at phase transitions and milestone boundaries.

**After each phase transition** (via `/gsd-transition`):
1. Requirements invalidated? → Move to Out of Scope with reason
2. Requirements validated? → Move to Validated with phase reference
3. New requirements emerged? → Add to Active
4. Decisions to log? → Add to Key Decisions
5. "What This Is" still accurate? → Update if drifted

**After each milestone** (via `/gsd-complete-milestone`):
1. Full review of all sections
2. Core Value check — still the right priority?
3. Audit Out of Scope — reasons still valid?
4. Update Context with current state

---
*Last updated: 2026-07-13 after Phase 1 (characterization-test-harness)*
