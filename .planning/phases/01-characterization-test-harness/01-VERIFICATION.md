---
phase: 01-characterization-test-harness
verified: 2026-07-13T15:30:00Z
status: passed
score: 11/11 must-haves verified
behavior_unverified: 0
overrides_applied: 0
---

# Phase 1: Characterization Test Harness Verification Report

**Phase Goal:** The parser has a trustworthy regression oracle — every DBF field type, the DataTable
path, deleted-record skipping, and edge cases are asserted BY VALUE, so any subsequent behavior change
fails a test instead of silently corrupting data.
**Verified:** 2026-07-13T15:30:00Z
**Status:** passed
**Re-verification:** No — initial verification

## Goal Achievement

### Observable Truths (ROADMAP Success Criteria)

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| SC-1 | A test constructs a DBF file byte-by-byte via `DbfFileBuilder`, feeds it to `ReadDbf<T>()`, and asserts exact value of every field of every record for N, C, D, F, L, T | ✓ VERIFIED | `DbfToolsTests/FieldTypeTests.cs#ReadDbf_AssertsExactFieldValuesPerRecord` — single fixture, all 6 field types (QTY/N, AMOUNT/N-decimal, CODE/C, DESCR/C, ADATE/D, TSTAMP/T mid-record, RATE/F, ACTIVE/L), 3 records, `Assert.AreEqual` on every field. Ran green: `dotnet test --filter "FullyQualifiedName~FieldTypeTests"` → 4/4 passed. |
| SC-2 | Deliberately corrupting one byte of a record offset or record stride causes a test to FAIL (proving non-sentinel, offset-sensitive fixtures) | ✓ VERIFIED | `DbfToolsTests/OffsetSensitivityTests.cs` — two mutation cases: `FlippingRecordStrideByte_...` (header recordLen byte +1) and `FlippingFieldLengthDescriptorByte_...` (CODE fieldLen byte −1), both asserting `Assert.AreNotEqual` between known-good and corrupted parse output. Ran green: 2/2 passed. |
| SC-3 | A fixture with a deleted record (`0x2A`) reads back with that record absent; `ReadDbf()`→`DataTable` returns expected column types and cell values for the same fixture | ✓ VERIFIED | `DbfToolsTests/DeletedRecordTests.cs` — interleaved live/deleted records (4 total, 2 live), asserted absent across all 3 readers including extreme-value min/max probe. `DbfToolsTests/DataTableReaderTests.cs` — column-type assertions (`typeof(long)`, `decimal`, `string`, `DateTime`, `bool`, `double`) and per-cell values including 'T' and the DBNull-date/Trim divergences. Ran green: 3/3 + 4/4 passed. |
| SC-4 | `dotnet test` passes on a machine with no `d:\sample.dbf`, resolving the committed fixture relative to the test assembly | ✓ VERIFIED | `DbfToolsTests/DbfToolTests.cs` uses `Path.Combine(AppContext.BaseDirectory, "sample.dbf")`; zero occurrences of `d:\sample.dbf` (case-insensitive) in `DbfToolsTests/*.cs` (grep confirmed 0 across all 12 files). `DbfToolsTests.csproj` has `<None Include="sample.dbf" CopyToOutputDirectory="PreserveNewest" />`. Full suite ran green with the code never referencing the machine-local `d:\` path (which independently still exists on this dev machine but is provably unused). |
| SC-5 | Real-Aloha integration tests excluded from a CI-style run by category filter (not `Assert.Inconclusive`); run is green; `git status` on a clean clone shows no POS data tracked | ✓ VERIFIED | `IntegrationTests.cs` — both methods tagged `[TestCategory("Integration")]`. `dotnet test --filter "TestCategory=Integration" --list-tests` discovers exactly the 2 integration tests (proving the reverse filter `TestCategory!=Integration` excludes them at discovery, not via Inconclusive). `.gitignore` refuses `*.dbf/*.dbt/*.cdx/*.fpt/*.idx` with `!DbfToolsTests/sample.dbf` negation. `git ls-files "*.dbf" "*.dbt"` → exactly `DbfToolsTests/sample.dbf`. `git check-ignore` confirms sample.dbf is NOT ignored, an arbitrary `.dbf` IS ignored. `git status --porcelain` shows no untracked POS data. |

**Score:** 5/5 ROADMAP success criteria verified (0 present-but-behavior-unverified)

### Plan-Level Must-Haves (additional, non-overlapping with SC above)

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | `DbfFileBuilder`'s byte output is proven against an independent hand-authored oracle (D-03), not the parser | ✓ VERIFIED | `DbfFileBuilderTests.cs#DbfFileBuilder_MatchesKnownGoodBytes` — `CollectionAssert.AreEqual(KnownGoodBytes.MinimalDbf, actual)`. `DbfFileBuilder.cs` contains no `using DbfTools;` (confirmed by reading the file). `KnownGoodBytes.cs` header comment documents the independence rule. |
| 2 | Builder emits deliberately malformed files via escape hatches (`OverrideHeaderLen`/`OverrideRecordLen`/`OverrideNumRecords`) | ✓ VERIFIED | All three methods present in `DbfFileBuilder.cs` (lines 74-92), exercised by `EdgeCaseTests.cs`'s empty-table case (implicit zero via no `.WithRecord()` calls) and available for Phase 2. |
| 3 | Test project runs on MSTest 4.x in classic VSTest mode | ✓ VERIFIED | `DbfToolsTests.csproj`: `MSTest.TestAdapter`/`MSTest.TestFramework` 4.3.2, `Microsoft.NET.Test.Sdk` 18.7.0, `coverlet.collector` 10.0.1. No `global.json` at repo root (confirmed absent). No `EnableMSTestRunner`/`TestingPlatformDotnetTestSupport` in csproj. `dotnet test --filter "..."` (classic syntax) works. |
| 4 | The `Sample` model no longer declares a property for the untestable Memo column | ✓ VERIFIED | `sample.cs` declares exactly 9 properties, none `object`-typed; header comment documents the Memo finding. |
| 5 | `DbfFieldReader.ReadDbf()`'s current `ArrayList` return and Min/Max statistics are pinned by hand-computed value | ✓ VERIFIED | `DbfFieldReaderTests.cs` — `ReadDbf_ReturnsFieldDescriptorsByValue` casts each entry to `FieldDescriptor` and asserts by value; `ReadDbf_ComputesHandComputedMinMaxForIntegerNFields` asserts hand-computed min/max; `ReadDbf_ExcludesDecimalNFieldFromMinMaxStatistics` confirms the decimal-field exclusion. |
| 6 | Edge cases (empty table, boundary numerics, padded/empty strings, invalid dates) pinned by value across all three readers | ✓ VERIFIED | `EdgeCaseTests.cs` — 6 test methods covering all 4 classes plus the 3-reader missing-file contract, including the OverflowException-swallowing defect discovery, properly reported. |
| 7 | Defect A ('T' zero-byte read) and Defect B (unmapped-column cursor desync) pinned as current WRONG behavior BEFORE any fix, then fixed and re-guarded (D-05 build order) | ✓ VERIFIED | `KnownDefectsTests.cs` — git commit history (`0daae9c`, `9e503f8`, `29811cb`, `4f222a1`, all confirmed present via `git cat-file -t`) shows plan 07 pinned wrong behavior, plan 08 fixed `DbfReader.cs` (verified: `case 'T':` present, calls `julianToDateTime` not duplicated, unmapped-column guard reads `field.fieldLen` bytes before `continue`), then rewrote the same tests to assert correct behavior. Pins 3/4 (deferred defects) remain green and tagged, properly deferred to Phase 2 per the SUMMARYs. |
| 8 | Struct layouts (`[StructLayout(Pack=1)]`) untouched by the Phase 2-prep fixes | ✓ VERIFIED | `git diff --exit-code DbfTools/Structs/` exits 0 (no commits ever touched these files since initial commit `4106596`). Read both struct files directly — layouts match the original untouched shape. |
| 9 | Consumer-visible behavior change (Defect B fix) documented for Phase 7's migration note | ✓ VERIFIED | Documented in `01-07-SUMMARY.md` and re-confirmed in `01-08-SUMMARY.md` under "Consumer-Visible Behavior Change (Phase 7 / DOCS-02)". |
| 10 | No debt markers (TBD/FIXME/XXX) left unresolved in phase-modified files | ✓ VERIFIED | Grep for `TBD|FIXME|XXX|TODO|HACK|PLACEHOLDER` across `DbfToolsTests/` and `DbfTools/DbfReader.cs` returned zero real matches (one false positive: a fixture literal string `"XXXXX"` used as synthetic test data, not a debt marker). |
| 11 | Whole non-Integration harness runs green after all changes | ✓ VERIFIED | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` → **34/34 passed**, 0 failed, 0 skipped. `dotnet test --filter "TestCategory=KnownDefects"` → 6/6 passed (D-01: harness ends green). |

**Score:** 11/11 must-haves verified (5 ROADMAP SC + 6 additional plan-level truths merged/deduplicated into the summary table below; see full count in frontmatter)

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `DbfToolsTests/Fixtures/DbfFileBuilder.cs` | Fluent byte emitter, independent of parser | ✓ VERIFIED | Exists, 309 lines, no `using DbfTools;`, all required methods present (`WithField`, `WithRecord`, `Override*`, `FlipByte`, `ToJulianDayNumber`, `BuildToTempFile`, `WriteToTempFile`) |
| `DbfToolsTests/Fixtures/KnownGoodBytes.cs` | Hand-authored 66-byte oracle | ✓ VERIFIED | Exists, byte-for-byte literal with documentation of independence rule |
| `DbfToolsTests/DbfFileBuilderTests.cs` | Proves builder against oracle | ✓ VERIFIED | 3 tests, all passing, `CollectionAssert.AreEqual`, `Marshal.SizeOf` guards |
| `DbfToolsTests/sample.cs` | 9-property Sample model, no Memo property | ✓ VERIFIED | Exactly 9 properties, documented Memo omission |
| `DbfToolsTests/DbfToolTests.cs` | Assembly-relative path, by-value assertions | ✓ VERIFIED | `AppContext.BaseDirectory`, `Assert.AreEqual` on CUST_NO/NAME/CITY/FRST_CNTCT |
| `DbfToolsTests/FieldTypeTests.cs` | All 6 field types by value | ✓ VERIFIED | Single fixture, N/C/D/F/L/T, plus unmapped-column tolerance test |
| `DbfToolsTests/OffsetSensitivityTests.cs` | Byte-flip mutation test | ✓ VERIFIED | 2 tests, stride + content-offset cases, both green |
| `DbfToolsTests/DeletedRecordTests.cs` | Interleaved delete-flag skip, 3 readers | ✓ VERIFIED | 3 tests, extreme-value min/max probe |
| `DbfToolsTests/DataTableReaderTests.cs` | Column types + cell values, Trim divergence | ✓ VERIFIED | 4 tests, includes 'T' cross-check and DBNull-date pin |
| `DbfToolsTests/DbfFieldReaderTests.cs` | ArrayList + Min/Max pinned by value | ✓ VERIFIED | 3 tests, hand-computed min/max, decimal-exclusion pin |
| `DbfToolsTests/EdgeCaseTests.cs` | 4 edge-case classes + 3-reader missing-file contract | ✓ VERIFIED | 6 tests covering all required classes |
| `DbfToolsTests/IntegrationTests.cs` | Env-gated, category-filtered real-Aloha tests | ✓ VERIFIED | 2 tests, both tagged, structure-only assertions, no PII |
| `.gitignore` | POS-data refusal rules | ✓ VERIFIED | `*.dbf/*.dbt/*.cdx/*.fpt/*.idx` refused, `sample.dbf` negated |
| `DbfToolsTests/KnownDefectsTests.cs` | 4 defect pins, 2 fixed + 2 deferred | ✓ VERIFIED | 6 tests: Defect A/B (fixed, regression guards), Pin 3/4 (deferred, still pinning wrong behavior) |
| `DbfTools/DbfReader.cs` | 'T' case + unmapped-column read-and-discard fix | ✓ VERIFIED | Both fixes present and correctly scoped; no `default:` arm, no `case 'M'`, no ArrayList swap, no renames |
| `DbfToolsTests/DbfToolsTests.csproj` | MSTest 4.3.2 stack, sample.dbf copy-to-output | ✓ VERIFIED | Confirmed versions and CopyToOutputDirectory item |

### Key Link Verification

| From | To | Via | Status | Details |
|------|-----|-----|--------|---------|
| `DbfFileBuilder` bytes | `DbfReader`'s Marshal round-trip | 32-byte header/descriptor, Pack=1 | ✓ WIRED | `DbfFileBuilderTests` passes; all downstream fixture tests parse successfully via `DbfReader.ReadDbf<T>()` |
| `KnownGoodBytes` | independent oracle | hand-authored, not builder-generated, not sample.dbf-derived | ✓ WIRED | Verified by code inspection — no generation call chain to builder or sample.dbf |
| `sample.dbf` | test DLL output dir | `CopyToOutputDirectory=PreserveNewest` | ✓ WIRED | `DbfToolTests.cs` test passes using `AppContext.BaseDirectory` resolution |
| `DbfReader.cs`'s new `'T'` case | `DtDbfReader.cs`'s `julianToDateTime` | shared `partial class DbfReader` | ✓ WIRED | `grep -c "julianToDateTime" DbfReader.cs` ≥ 1; `grep -c "private static DateTime julianToDateTime" DbfReader.cs` = 0 (not duplicated) |
| `FieldTypeTests`'s TSTAMP assertion | `DataTableReaderTests`'s TSTAMP assertion | same Julian-day encoding, cross-checked | ✓ WIRED | `Assert.AreEqual(ExpectedTstamps[recordIndex], (DateTime)_table!.Rows[recordIndex]["TSTAMP"])` present and passing |

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|-------------|-------------|-------------|--------|----------|
| TEST-01 | 01-01 | `DbfFileBuilder` constructs valid DBF files byte-by-byte | ✓ SATISFIED | `DbfFileBuilder.cs` + `DbfFileBuilderTests.cs` |
| TEST-02 | 01-03, 01-07, 01-08 | Per-field VALUE assertions for all types incl. T | ✓ SATISFIED | `FieldTypeTests.cs`, `KnownDefectsTests.cs` |
| TEST-03 | 01-03, 01-07, 01-08 | Heterogeneous, non-sentinel fixture data | ✓ SATISFIED | `OffsetSensitivityTests.cs` mutation proof; all fixtures use distinct values |
| TEST-04 | 01-04 | Deleted records skipped | ✓ SATISFIED | `DeletedRecordTests.cs` |
| TEST-05 | 01-04 | DataTable path with inferred column types | ✓ SATISFIED | `DataTableReaderTests.cs` |
| TEST-06 | 01-05 | `DbfFieldReader` min/max statistics | ✓ SATISFIED | `DbfFieldReaderTests.cs` |
| TEST-07 | 01-05 | Edge cases covered | ✓ SATISFIED | `EdgeCaseTests.cs` |
| TEST-08 | 01-02 | Hardcoded `d:\sample.dbf` removed | ✓ SATISFIED | `DbfToolTests.cs` uses `AppContext.BaseDirectory` |
| TEST-09 | 01-01 | MSTest upgraded to 4.x | ✓ SATISFIED | csproj confirms 4.3.2 |
| TEST-10 | 01-06 | Integration tests excluded by category filter | ✓ SATISFIED | `IntegrationTests.cs` + filter discovery test |
| TEST-11 | 01-06 | No real POS data committed | ✓ SATISFIED | `.gitignore` + `git ls-files` verification |

**No orphaned requirements.** All 11 TEST-* requirement IDs from REQUIREMENTS.md map to a plan in this phase and are satisfied.

### Anti-Patterns Found

None. Grep scan for `TBD|FIXME|XXX|TODO|HACK|PLACEHOLDER` across all Phase 1 test files and the modified `DbfTools/DbfReader.cs` returned zero debt markers (one benign false-positive match on a fixture literal `"XXXXX"` used as synthetic test data).

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| Full non-Integration suite green | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` | 34 passed, 0 failed | ✓ PASS |
| KnownDefects category green (D-01) | `dotnet test --filter "TestCategory=KnownDefects"` | 6 passed, 0 failed | ✓ PASS |
| Integration tests excluded at discovery | `dotnet test --filter "TestCategory=Integration" --list-tests` | exactly 2 tests discovered (confirms reverse filter excludes them) | ✓ PASS |
| Commit hashes exist | `git cat-file -t 0daae9c 9e503f8 29811cb 4f222a1` | all resolve to `commit` | ✓ PASS |
| Struct layouts untouched | `git diff --exit-code DbfTools/Structs/` | exit 0, files match original commit | ✓ PASS |
| PII guard | `git ls-files "*.dbf" "*.dbt"` | exactly `DbfToolsTests/sample.dbf` | ✓ PASS |
| No global.json (classic VSTest mode preserved) | `ls global.json` | not found | ✓ PASS |

### Human Verification Required

None. This phase is entirely codebase-verifiable — no UI, no visual behavior, no external services, no real-time behavior. All truths were confirmed by direct code inspection and live test execution.

### Gaps Summary

No gaps. All 5 ROADMAP success criteria and all 11 TEST-* requirements are verified against the actual codebase (not SUMMARY claims). The full non-Integration test suite runs green (34/34), the KnownDefects category is green (6/6, confirming D-01's "harness lands green" requirement), both defects (A and B) were pinned before being fixed per the mandated D-05 build order, and the two deferred defects (Pin 3: DtDbfReader's non-exhaustive 'N' inference; Pin 4: mapped-unsupported-type zero-byte read) are properly recorded as deferred to Phase 2 (API-03/API-04) rather than silently dropped — this matches the phase's explicit scope boundary and does not constitute a Phase 1 gap.

The consumer-visible behavior change from the Defect B fix (Crossbow was silently reading misaligned garbage for tables with undeclared columns) is documented in both 01-07-SUMMARY.md and 01-08-SUMMARY.md for Phase 7's migration note (DOCS-02).

---

_Verified: 2026-07-13T15:30:00Z_
_Verifier: Claude (gsd-verifier)_
