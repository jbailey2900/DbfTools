# Phase 1: Characterization Test Harness - Context

**Gathered:** 2026-07-13
**Status:** Ready for planning

<domain>
## Phase Boundary

Build the regression oracle. The parser is a byte-level binary reader with effectively zero
coverage (one test asserting `IsNotNull` and `Count > 0`). This phase produces synthetic,
byte-level DBF fixtures that assert **every field value of every record by value**, so that
every subsequent change — the `ArrayList` swap, the exception contract, bounds checks, the
netstandard2.0 retarget — fails a test instead of silently corrupting data.

**Scope expanded during discussion (see D-05):** this phase now also FIXES two parser defects
the scouting pass uncovered. This is a deliberate, user-approved deviation from the roadmap's
Phase 1/Phase 2 split. The sequencing rationale is preserved: the harness is built and current
behavior is pinned BEFORE either fix is applied, so neither fix is made blind.

</domain>

<decisions>
## Implementation Decisions

### Defect handling — what the fixtures assert

Two real defects were found in `DbfTools/DbfReader.cs` during the codebase scout:

- **Defect A — no `'T'` case.** The `switch` on `field.fieldType` (DbfReader.cs:80-190) handles
  N, C, D, F, L only. A `'T'` (timestamp) field consumes **zero bytes** from the record's
  `BinaryReader`, so every subsequent field in that record reads from the wrong offset. The
  DataTable path (`DtDbfReader.cs:145`) handles `'T'` correctly — the two readers diverge.
- **Defect B — unmapped columns misalign the cursor.** `if (property == null) continue;`
  (DbfReader.cs:73-76) skips to the next field **before** reading the current field's bytes. Any
  DBF column with no matching property on `T` silently shifts every field after it.

- **D-01:** Characterization tests **pin actual current behavior first** (Feathers-style), so the
  harness lands GREEN and is a real regression net. Tests do NOT assert aspirational behavior
  and Phase 1 does NOT end red.
- **D-02:** A `KnownDefects` test category exists as the standing home for defect-pinning tests —
  explicit method names and comments tying each to the fix that resolves it. It survives past the
  two defects below as the home for **any further defect the harness surfaces while being built**
  (likely, since nothing here has ever been asserted by value).
- **D-05:** **Both Defect A and Defect B are FIXED in this phase**, in this strict order:
  1. Build `DbfFileBuilder` and the fixture suite.
  2. Pin current (buggy) behavior — harness green.
  3. Apply the `'T'` case + the unmapped-column cursor fix.
  4. Re-assert: fixtures now assert **correct** values for all of N, C, D, F, L, T via
     `ReadDbf<T>()`, satisfying roadmap success criterion #1 literally.

  **Rejected:** deferring the fixes to Phase 2 and splitting `'T'` coverage across the two
  readers. **Rejected:** fixing `'T'` only and leaving Defect B pinned.

- **⚠ CONSUMER-VISIBLE BEHAVIOR CHANGE — flag for the Crossbow cutover.** The Defect B fix changes
  what `ReadDbf<T>()` returns whenever an Aloha table contains a column that Crossbow's model class
  does not declare. Crossbow is silently reading **misaligned garbage** in that case today. The fix
  is strictly correct, but it is a live behavior change, not a no-op. It MUST be recorded in the
  Phase 7 migration note (DOCS-02) alongside the other breaking changes.

### DbfFileBuilder design (TEST-01)

- **D-03:** **Fluent builder + one hand-authored hex-literal golden seed file.**
  - The bootstrap problem is the crux: if the builder computes header lengths, descriptor offsets,
    the `0x0D` terminator, record stride, and the `0x1A` EOF marker itself, a bug in the BUILDER
    yields a file the equally-wrong parser happily reads — the test passes while both are wrong.
  - **Break the circularity with ONE small, hand-authored `byte[]`/hex-literal fixture**, verified
    by eye against the spec layout already encoded in `Structs/DbfHeader.cs` (32-byte header) and
    `Structs/FieldDescriptor.cs` (32 bytes/descriptor). A single
    `DbfFileBuilder_MatchesKnownGoodBytes` test pins the builder's output against it. Prove the
    builder once; every other fixture then leans on the proven builder.
  - **Rejected:** validating against the committed `DbfToolsTests/sample.dbf` — its byte layout has
    never been audited, so expectations reverse-engineered from it would reuse the same possibly
    wrong assumptions as the parser. Circularity would survive. Reserved/padding-byte drift also
    causes false mismatches.
  - **Rejected:** a third-party OSS DBF reader as oracle (NDbfReader/DbfDataReader) — a genuinely
    independent check, but adds a test-only dependency to vet in a milestone explicitly trying to
    REDUCE moving parts, and the oracle's own format quirks produce false negatives.
  - **Rejected:** hand-authoring every fixture's bytes — doesn't scale to 6 field types + deleted
    records + DataTable + Phase 2's corruption variants.

- **D-03a — escape hatches are REQUIRED.** The builder must be able to emit deliberately MALFORMED
  files: explicit override of `headerLen` / `recordLen` / `numRecords`, raw-byte injection, and/or
  post-`Build()` byte mutation. Phase 1 needs this for the deleted-record and offset-corruption
  fixtures; **Phase 2 needs the same tool** for truncated/offset-corrupt files that must throw
  `DbfFormatException`. Design the escape hatches now — do not let Phase 2 fall back to
  hand-authored bytes.

- **D-03b — in-memory, with a build-to-temp-file convenience.** `ReadDbf<T>(string dbfFile)` takes
  a **file path** and internally calls `File.Exists` + `File.OpenRead`. There is no stream-based
  entry point. The builder stays in-memory (`byte[]` / `MemoryStream`) but exposes a
  build-to-temp-file helper (with test cleanup). **Adding a stream/byte[] overload to `DbfReader`
  is Phase 2 API work and is explicitly NOT in this phase.**

### Offset-sensitivity proof (roadmap success criterion #2)

- **D-04:** **A permanent mutation test, plus a documented fixture-data rule.**
  - The criterion's wording — "causes a test to FAIL" — describes an executable check, so a
    doc-only proof cannot satisfy it alone.
  - The test takes a known-good fixture's bytes, flips ONE byte (increment `recordLen`, or shift a
    field's stored offset/length), runs the parser, and asserts the result **differs** from the
    pinned known-good expectation.
  - **Assert `AreNotEqual(knownGood, actual)` — do NOT pin the exact garbage value.** Pinning the
    corrupted output couples the test to incidental byte layout and forces updates for unrelated
    reasons; `AreNotEqual` encodes only the property actually being guaranteed.
  - **Complementary documented rule (necessary for the test's premise to hold):** fixture data must
    be **heterogeneous and non-sentinel** — distinct non-zero non-repeating values per field, and
    varying field lengths. If every number is `0` or every string is `"AAAA"`, a parser reading the
    wrong offset still produces the expected values and the whole suite is vacuous.
  - **Known future churn, accepted:** Phase 2 adds bounds checks and `DbfFormatException`, so a
    corrupted fixture will THROW rather than return garbage. This test will be rewritten then.
    That is anticipated, scoped work — not brittleness from a bad design.
  - **Rejected:** Stryker.NET — targets source-level mutants, not fixture-byte corruption (an
    indirect proxy for this criterion); 30+ min runtimes; adds a CI dependency before CI even
    exists (Phase 3); and the project already rejected gameable blanket quality gates.
  - **Rejected:** discipline alone, and one-time manual proof — neither is re-checked, so a later
    refactor toward sentinel data regresses the guarantee silently.

### Test framework + CI gating (TEST-08, TEST-09, TEST-10, TEST-11)

- **D-06 — MSTest 4.x.** The deciding constraint: **MSTest 4.x's floor is net462**, so Phase 3's
  net48 test project is covered by the same line. TEST-09's "4.x" is accurate, not a stale
  requirement. Upgrade `MSTest.TestAdapter` + `MSTest.TestFramework` from 2.2.10, with
  `Microsoft.NET.Test.Sdk` and `coverlet.collector` (3.2.0) bumped to match.
  - **⚠ PLANNER MUST PIN EXACT VERSIONS at plan time by checking the live feed.** Research quoted
    adapter `4.3.0` / framework `4.2.3`; that split is odd enough that it must be verified rather
    than trusted.
  - **Breaking changes from 2.2.10 to expect:** `Assert.ThrowsException` → `Assert.ThrowsExactly`;
    `[ExpectedException]` removed; `ClassCleanupBehavior.EndOfClass` removed; `Assert.AreEqual`
    object/nullable overload changes. The current suite is ONE test method, so blast radius is
    trivial here — **but Phase 2 writes the `DbfFormatException` throws-assertions, so the
    throws-API change lands exactly where it matters.**
  - **Rejected:** staying on MSTest 3.x — contradicts TEST-09 and defers an upgrade that must be
    redone before Phase 3 anyway.

- **D-07 — KEEP the classic csproj shape. Do NOT adopt `<Project Sdk="MSTest.Sdk">`.** The terse
  MSTest.Sdk project SDK defaults to **Microsoft.Testing.Platform**, which changes `dotnet test
  --filter` to `dotnet test -- --filter ...` and complicates the net48 story. Phase 3's two-job CI
  matrix (ubuntu net8.0 + windows net48) depends on the plain VSTest `--filter` syntax. Stay on
  `Microsoft.NET.Sdk` + explicit `PackageReference` entries.

- **D-08 — CI exclusion by category filter.** `[TestCategory("Integration")]` on the real-Aloha
  tests + `dotnet test --filter "TestCategory!=Integration"`. This is the literal wording of
  TEST-10, needs zero new files, excludes at DISCOVERY (nothing runs, nothing reports
  Inconclusive), and works identically on both Phase 3 CI jobs.
  - **Rejected:** `.runsettings` with `<TestCaseFilter>` (indirection for a single boolean; silently
    ignored if `--settings` is omitted) and MSBuild-conditional compilation (hides tests from Test
    Explorer; solves a runtime concern at compile time).
  - Note: MSTest has no out-of-the-box declarative attribute that reports **Skipped** on an env
    check. `ConditionBaseAttribute` could be subclassed to build one, but that is bespoke code for
    a problem the category filter already solves. Not worth building.

- **D-09 — Aloha table path via environment variable `DBFTOOLS_ALOHA_PATH`.** Decided by TEST-11
  ("no real POS data is EVER committed"; git history is permanent). An env var **structurally
  cannot be committed** — there is no file to `.gitignore` and no file to accidentally `git add -f`.
  It is naturally absent in CI with zero extra config. Every file-based alternative (gitignored
  `.runsettings` with `TestRunParameters`, `appsettings.local.json`) carries a non-zero
  accidental-commit risk for a path or for data.
  - When the env var is unset, the integration test calls
    `Assert.Inconclusive("Set DBFTOOLS_ALOHA_PATH to run this test")`. This only affects LOCAL runs —
    CI never executes Integration-tagged tests at all, so the "Inconclusive fails the build" problem
    named in TEST-10 is moot there.

- **D-10 — `Sample.ASD` gets typed correctly.** `DbfToolsTests/sample.cs` declares
  `public object ASD` — an untyped column nobody classified. An `object` property matches **no**
  switch branch, so it is currently silently never populated. Read `sample.dbf`'s field descriptor
  for `ASD`, determine its real DBF type, and give the property the correct CLR type. This is
  exactly the class of bug the phase exists to surface.

- **D-11 — TEST-08:** remove the hardcoded `d:\sample.dbf` (DbfToolTests.cs:11); resolve the
  already-committed `DbfToolsTests/sample.dbf` relative to the test assembly. Ensure it is copied to
  the output directory.

### Claude's Discretion

- Exact fluent API surface of `DbfFileBuilder` (method names, chaining shape).
- Test class/file decomposition and method naming, beyond the `KnownDefects` category requirement.
- Which specific byte to flip in the mutation test, and which fixture it targets.
- The concrete heterogeneous values chosen for fixture data (subject to the D-04 non-sentinel rule).

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Phase scope and requirements
- `.planning/ROADMAP.md` § "Phase 1: Characterization Test Harness" — the 5 success criteria.
  **Note:** criterion #1 (all of N, C, D, F, L, T asserted via `ReadDbf<T>()`) is achievable ONLY
  because D-05 pulls the `'T'` fix into this phase. Without that fix it is literally unsatisfiable.
- `.planning/ROADMAP.md` § "Sequencing Rationale" — why tests must precede every other change.
- `.planning/REQUIREMENTS.md` § "Testing (TEST)" — TEST-01 through TEST-11, the 11 requirements
  mapped to this phase.
- `.planning/PROJECT.md` § "Constraints" and § "Key Decisions" — locked project-level decisions
  (ASCII encoding assumption; struct layouts are load-bearing; no PII in git; synthetic fixtures are
  the CI oracle).

### Code under test (read before writing fixtures)
- `DbfTools/DbfReader.cs` — `ReadDbf<T>()`. **Defect A** at the `switch` (lines 80-190, no `'T'`).
  **Defect B** at lines 73-76 (`if (property == null) continue;` before the byte read).
- `DbfTools/DtDbfReader.cs` — `ReadDbf()` → `DataTable`. Handles `'T'` correctly (line 145) via
  `julianToDateTime`. Also note: this path does **NOT** `Trim()` `'C'` values, while `ReadDbf<T>()`
  **DOES** (DbfReader.cs:124-125). That divergence must be pinned by value, not smoothed over.
- `DbfTools/DbfFieldReader.cs` — `ReadDbf()` → `ArrayList` + `MinValues`/`MaxValues` (TEST-06).
- `DbfTools/Structs/DbfHeader.cs` — the 32-byte header layout. **Authoritative for the builder.**
- `DbfTools/Structs/FieldDescriptor.cs` — the 32-byte descriptor layout. **Authoritative for the
  builder.**

### Existing test surface (being replaced/extended)
- `DbfToolsTests/DbfToolTests.cs` — the single existing test; hardcodes `d:\sample.dbf` (TEST-08).
- `DbfToolsTests/sample.cs` — the `Sample` model; `public object ASD` (D-10).
- `DbfToolsTests/sample.dbf` — committed real fixture, 9304 bytes. Byte layout **never audited** —
  do NOT use it as the builder's correctness oracle (D-03).
- `DbfToolsTests/DbfToolsTests.csproj` — net8.0, MSTest 2.2.10, coverlet 3.2.0 (D-06, D-07).

### Codebase maps
- `.planning/codebase/TESTING.md` — current test patterns and the enumerated coverage gaps.

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `DbfToolsTests/sample.dbf` — a real committed DBF. Useful as a **smoke/round-trip** input and for
  resolving `Sample.ASD`'s true type (D-10). **Not** trustworthy as the builder's byte-level oracle.
- `Structs/DbfHeader.cs` + `Structs/FieldDescriptor.cs` — the marshalled layouts are the
  authoritative spec reference the builder must emit against. Reuse the field order directly.
- `DbfToolsTests/GlobalUsings.cs` — `global using Microsoft.VisualStudio.TestTools.UnitTesting;`
  is already established; new test files need no MSTest `using`.

### Established Patterns
- Struct marshalling via `GCHandle.Alloc(buffer, GCHandleType.Pinned)` +
  `Marshal.PtrToStructure` — the builder must produce bytes that survive this exact round-trip.
- `[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]` is **load-bearing**.
  `Pack = 1` means no padding — the builder must emit tightly packed bytes with zero alignment gaps.
- All strings are ASCII (`Encoding.ASCII.GetString`). Fixture data must stay in the ASCII range.
- Records are **fixed-stride with no delimiters**: a 1-byte deleted flag (`0x20` normal / `0x2A`
  deleted) followed by fixed-length fields. This is precisely why a wrong offset reads adjacent
  field data as if it were valid — and why D-04's non-sentinel rule matters.
- Test naming: `[ComponentName]Tests` class, `Test[Action]` methods.

### Integration Points
- The builder feeds all three public entry points: `DbfReader.ReadDbf<T>(path)`,
  `DbfReader.ReadDbf(path)` → `DataTable`, and `DbfFieldReader.ReadDbf(path)` → `ArrayList` + stats.
- All three take a **path**, not a stream — hence D-03b's temp-file convenience.
- The fixture/builder code must be consumable from a **net48** test project in Phase 3. Keep the
  builder free of modern-only APIs (no `Span<T>`, no file-scoped namespaces if that project is
  non-SDK) so it can be shared or linked rather than forked.

### Landmines
- `br.PeekChar()` is used to find the `0x0D` field terminator. `BinaryReader.PeekChar()` decodes
  using the reader's encoding (UTF-8 by default) — a high byte can throw or misbehave here. The
  builder's emitted bytes interact with this directly.
- `DtDbfReader.cs:57-58`: for an `'N'` column with `count == 0` where the sampled value CONTAINS a
  `"."`, **neither** `if` branch assigns `col` — so the previous column's `DataColumn` object is
  added twice, and `dt.Columns.Add(col)` throws on the duplicate name. A latent crash worth a
  fixture (candidate for `KnownDefects` per D-02).

</code_context>

<specifics>
## Specific Ideas

- **Build order is non-negotiable (D-05):** harness → pin current behavior (green) → apply the two
  fixes → re-assert correct values. The whole point of "tests first" is that neither fix is made
  blind. A plan that fixes before pinning violates the phase's own rationale.
- The `KnownDefects` category is expected to **grow during implementation**. Nothing in this parser
  has ever been asserted by value, so the harness will likely surface more defects (the
  `DtDbfReader` duplicate-column crash above is one candidate). Each new find gets pinned there and
  triaged — fix now if trivial and in-domain, else defer to Phase 2 and record it in this file.
- The `'C'`-field `Trim()` divergence between the two readers is REAL current behavior. Pin it by
  value in both paths. Do not silently normalize it.

</specifics>

<deferred>
## Deferred Ideas

- **Stream / `byte[]` overload on `DbfReader`** — would remove the temp-file dance in the harness
  entirely. Genuinely attractive, but it is a public API change and belongs with the Phase 2 API
  work (API-01..API-08). Phase 1 uses temp files.
- **`DbfFormatException` + bounds checks** — Phase 2 (API-03, API-04). The offset-corruption
  fixtures built in Phase 1 (D-04) are the direct inputs for those tests; the mutation test gets
  rewritten there to expect a throw rather than `AreNotEqual`.
- **`ArrayList` → `List<FieldDescriptor>`** — Phase 2 (API-01). Phase 1 pins `DbfFieldReader`'s
  current `ArrayList` return by value so that swap is provably safe.
- **Migration-note entry for the Defect B behavior change** — Phase 7 (DOCS-02). Flagged in D-05.
- **Encoding / codepage support** — v2 (ENC-01). ASCII assumption stands this milestone.

</deferred>

---

*Phase: 1-Characterization Test Harness*
*Context gathered: 2026-07-13*
