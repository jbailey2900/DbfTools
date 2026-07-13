---
phase: 02-api-hardening
plan: 02
subsystem: api
tags: [datatable-reader, bugfix, type-inference, api-rename]

# Dependency graph
requires:
  - phase: 02-api-hardening
    plan: 01
    provides: "DbfFormatException/DbfFormatReason contract, InternalsVisibleTo grants, dependency-shed DbfTools.csproj"
provides:
  - "DbfTools.DbfReader.ReadDataTable(string): the renamed DataTable entry point, deterministic column typing from field.count alone"
  - "A DataTable column-building loop that touches zero record bytes -- the precondition plan 04's bounds-check work depends on (RESEARCH.md Pitfall 5)"
  - "Pin 3 as a permanent regression guard (fixed) instead of a pinned crash; a new D-11 regression guard with no prior test coverage"
affects: [02-03, 02-04, 02-05]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "DataTable column types are decided from the DBF field descriptor's own declared scale byte (field.count) alone -- never from sampled record bytes. This is now the only type-inference mechanism in DtDbfReader.cs."
    - "Numeric row-fill always parses as decimal first, then converts to the declared column type (decimal or long) -- keeping the gate (decimal.TryParse) and the parse in agreement so no value the gate accepts can throw during conversion."

key-files:
  created: []
  modified:
    - DbfTools/DtDbfReader.cs
    - DbfToCsv/Program.cs
    - DbfToolsTests/DataTableReaderTests.cs
    - DbfToolsTests/DeletedRecordTests.cs
    - DbfToolsTests/EdgeCaseTests.cs
    - DbfToolsTests/FieldTypeTests.cs
    - DbfToolsTests/IntegrationTests.cs
    - DbfToolsTests/KnownDefectsTests.cs

key-decisions:
  - "The `string number;` local the plan described as sniff-only was actually shared across the sniff AND the row-fill loop's 'N'/'F' cases (same switch statement, no per-case braces, so two `var number` declarations would collide with CS0128). Resolved by re-declaring `string number;` once per field iteration inside the row-fill loop instead of once per method -- functionally identical, scoped correctly, and the column-building loop now touches zero record bytes as required."
  - "Zero-scale numeric row-fill now parses via `decimal.Parse` unconditionally and casts to `long` when `field.count == 0`, rather than branching to `long.Parse`. This makes the parse accept exactly the same value set the gate (`decimal.TryParse`-backed `IsNumber`) already accepts, closing D-11 without changing the gate itself."

requirements-completed: [API-02, API-04]

coverage:
  - id: D1
    description: "DataTable column-building loop types every column from field.count alone and touches zero record bytes"
    requirement: API-04
    verification:
      - kind: other
        ref: "grep -n recReader DbfTools/DtDbfReader.cs -- all occurrences fall within the record-processing loop (lines 90-184), none in the column-building loop (lines 43-79)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Row-fill numeric gate and numeric parse agree on the same value set (D-11)"
    verification:
      - kind: other
        ref: "grep -c long.Parse DbfTools/DtDbfReader.cs returns 0; KnownDefectsTests.Pin3_Fixed_StrayDecimalPointInLaterRecord_DoesNotThrow passes"
        status: pass
    human_judgment: false
  - id: D3
    description: "Exactly one numeric helper (IsNumber, private, PascalCase) survives; DataTable entry point renamed to ReadDataTable across all 10 in-repo call sites"
    requirement: API-02
    verification:
      - kind: other
        ref: "grep -c 'public static bool isNumber' DbfTools/DtDbfReader.cs returns 0; grep -c 'public static DataTable ReadDataTable' returns 1; grep -rn 'DbfReader.ReadDbf(' DbfToCsv/ DbfToolsTests/ --include=*.cs returns no matches"
        status: pass
    human_judgment: false
  - id: D4
    description: "Full solution builds green; Phase 1 regression suite plus the new D-11 guard all pass"
    verification:
      - kind: other
        ref: "dotnet build DbfTools.sln -v:q --nologo (0 errors); dotnet test DbfToolsTests/DbfToolsTests.csproj --filter TestCategory!=Integration (35/35 passed)"
        status: pass
    human_judgment: false

duration: 12min
completed: 2026-07-13
status: complete
---

# Phase 2 Plan 2: DataTable Reader Sniff Deletion + Entry-Point Rename Summary

**Deleted the DataTable reader's crash-prone first-record type-inference sniff, aligned the numeric row-fill parse with its own gate, deduped the lowercase `isNumber` leak, and renamed the entry point to `ReadDataTable` across all 10 in-repo call sites.**

## Performance

- **Duration:** 12 min
- **Started:** 2026-07-13T20:44:xx (immediately following 02-01)
- **Completed:** 2026-07-13T20:57:06Z
- **Tasks:** 2
- **Files modified:** 8 (1 library file, 1 console entry point, 6 test files)

## Accomplishments

- Deleted `DtDbfReader.cs`'s first-record type-inference sniff (D-10). Column types for `'N'` fields
  now come deterministically from the field descriptor's own declared scale byte (`field.count`)
  alone. The column-building loop reads zero record bytes, which is the exact precondition
  RESEARCH.md's Pitfall 5 requires before plan 04's short-read bounds check can land safely for a
  zero-record file.
- Fixed the sibling row-fill numeric bug (D-11): the numeric gate (`decimal.TryParse`-backed
  `IsNumber`) accepted a decimal point even in a zero-scale column, but the old code then called
  `long.Parse` on that same text, throwing a raw unwrapped `FormatException` on ANY record carrying
  the mismatch -- not just the first. The parse now always goes through `decimal.Parse` first and
  converts to `long` when `field.count == 0`, so gate and parse agree.
- Deduped the public lowercase `isNumber(string)` leak (D-13): deleted it, routed all three
  `DtDbfReader.cs` call sites (numeric row-fill, date three-way guard, float row-fill) to the private
  PascalCase `IsNumber(string)` already declared in `DbfReader.cs` (same partial class, no
  qualification needed).
- Renamed the DataTable entry point `ReadDbf(string)` -> `ReadDataTable(string)` (D-13) and rewired
  all 10 in-repo call sites (`DbfToCsv/Program.cs` plus 6 test files) without touching any call to
  the unrelated generic `ReadDbf<T>(string)` overload.
- Rewrote Pin 3 in `KnownDefectsTests.cs` from a pinned-crash test to a pinned-fix regression guard,
  and added a brand-new D-11 regression guard (`Pin3_Fixed_StrayDecimalPointInLaterRecord_DoesNotThrow`)
  covering a crash path no prior test exercised (a stray decimal point in a record OTHER than the
  first, which the deleted sniff never even looked at).
- Full solution builds green across all 5 projects; the regression suite is 35/35 (34 Phase 1
  baseline + the new D-11 guard) -- exactly the count the plan's acceptance criteria required.

## Task Commits

Each task was committed atomically:

1. **Task 1: Delete the first-record type-inference sniff and fix the row-fill conversion bug** - `4706e1f` (fix)
2. **Task 2: Rewire all 10 DataTable call sites and rewrite the Pin 3 test to assert the fix** - `43eb97e` (test)

**Plan metadata:** (pending -- final docs commit follows this summary)

## Files Created/Modified

- `DbfTools/DtDbfReader.cs` - Deleted the first-record sniff (seek, pre-read, sample-driven `'N'` case); column typing now derives from `field.count` alone with zero record bytes read. Fixed the numeric row-fill arm to parse via `decimal.Parse` + cast rather than `long.Parse`. Deleted the duplicate `isNumber` helper; all three call sites route to `DbfReader.cs`'s private `IsNumber`. Renamed `ReadDbf(string)` to `ReadDataTable(string)`.
- `DbfToCsv/Program.cs` - Updated its single call site to `ReadDataTable`.
- `DbfToolsTests/DataTableReaderTests.cs` - Updated call site to `ReadDataTable`.
- `DbfToolsTests/DeletedRecordTests.cs` - Updated call site to `ReadDataTable`.
- `DbfToolsTests/EdgeCaseTests.cs` - Updated 4 call sites to `ReadDataTable`.
- `DbfToolsTests/FieldTypeTests.cs` - Updated call site to `ReadDataTable`.
- `DbfToolsTests/IntegrationTests.cs` - Updated call site to `ReadDataTable`.
- `DbfToolsTests/KnownDefectsTests.cs` - Updated 3 call sites to `ReadDataTable`; rewrote Pin 3's test and doc comments to assert the fix; added a new fixture (`_pin3LaterRecordPath`) and test for the D-11 regression guard.

## Decisions Made

- **The shared `string number;` local was not sniff-only, contrary to the plan's action text.**
  Reading the file in full (per the read-first instruction) showed `number` was declared once at
  method scope and reused by the sniff AND by the row-fill loop's `'N'` and `'F'` switch cases (no
  per-case braces in the switch, so two independent `var number` declarations in the same switch
  would collide with `CS0128`). Resolved by re-declaring `string number;` once per field iteration
  inside the row-fill `foreach` loop instead of once per method call. This is functionally identical
  to the original shared variable, keeps the column-building loop free of any `number`-related code,
  and satisfies the "zero record bytes in the column-building loop" requirement exactly as specified.
- Chose `decimal.Parse` + conditional cast (`field.count > 0 ? parsed : (long)parsed`) over a
  branching `long.Parse` fallback for the numeric row-fill, so the parse never rejects a value the
  gate (`IsNumber`) already accepted. Truncation-toward-zero on cast is the same behavior `(long)`
  always exhibits and matches what the D-11 regression test asserts (`45.6` -> `45`).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] The plan's premise about the `string number;` local's scope was incorrect**
- **Found during:** Task 1 (delete the sniff)
- **Issue:** The plan's action text said to delete "the `string number;` local that only the sniff used," but reading the full method showed the SAME method-scoped local was also read and reassigned in the row-fill loop's `'N'` and `'F'` switch cases. Deleting it outright (as literally instructed) would have broken those two case arms, since redeclaring `var number` independently in each of two case labels sharing one switch block (no case-level braces) produces a C# `CS0128` "variable already defined" compile error.
- **Fix:** Removed the OUTER, method-scoped `string number;` declaration (satisfying the letter and spirit of the sniff-deletion instruction) and instead declared `string number;` once per field iteration, at the top of the row-fill `foreach (FieldDescriptor field in fields)` loop -- the scope the two case arms that actually need it live inside. This is functionally identical to a shared variable (fresh per iteration, same as before) and keeps the column-building loop (which no longer needs `number` at all) completely free of it.
- **Files modified:** `DbfTools/DtDbfReader.cs`
- **Verification:** `dotnet build DbfTools/DbfTools.csproj -v:q --nologo` exits 0; `grep -n recReader DbfTools/DtDbfReader.cs` confirms zero record-byte reads inside the column-building loop; the full regression suite (35/35) passes, including both row-fill `'N'` and `'F'` cases exercised by existing FieldTypeTests/DataTableReaderTests fixtures.
- **Committed in:** `4706e1f` (Task 1 commit)

---

**Total deviations:** 1 auto-fixed (1 bug in the plan's own described mechanics, not in the shipped code)
**Impact on plan:** None on scope or behavior -- the fix produces exactly the column-building loop the plan's acceptance criteria require (zero record bytes read) while keeping the row-fill loop's numeric and float cases compiling and working correctly. No architectural change; purely a variable-scoping correction discovered by reading the file in full before editing, as the plan's own read-first instructions required.

## Issues Encountered

None beyond the deviation documented above.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- The DataTable reader's column-building loop is now provably free of record-byte reads (`grep -n
  recReader` confirms every occurrence lives inside the record-processing loop). This is the exact
  precondition plan 04's bounds-check work (RESEARCH.md Pitfall 5) needs before it can safely add a
  short-read throw without regressing the zero-record empty-table case.
- `EdgeCaseTests.EmptyTable_ReadDbfDataTable_HasZeroRowsButPreservesColumnsAndTypes` (renamed call
  site only, assertions unchanged) still passes -- proving the deterministic `field.count`-based
  typing produces the exact same 4 correctly-typed columns as the old sniff did for the empty-table
  case, with none of the sniff's crash risk.
- Pin 3 is now a permanent regression guard against reintroducing sample-based type inference; a new
  D-11 guard exists where none did before. Pin 4 (unsupported type-byte residue) remains deferred and
  unmodified, tracked for a later Phase 2 plan per PROJECT.md's Active requirements.
- All 10 in-repo call sites of the DataTable entry point now compile against `ReadDataTable`; no
  external consumer exists to migrate (Crossbow calls the generic `ReadDbf<T>()` overload, untouched).

## Self-Check: PASSED

All modified files verified present on disk and containing the expected changes (`DbfTools/DtDbfReader.cs`
confirmed renamed to `ReadDataTable`, `isNumber` confirmed absent, `long.Parse` confirmed absent), and
both commit hashes (`4706e1f`, `43eb97e`) confirmed present in `git log --oneline`.

---
*Phase: 02-api-hardening*
*Completed: 2026-07-13*
