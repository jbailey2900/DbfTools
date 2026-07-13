---
phase: 01-characterization-test-harness
plan: 04
subsystem: testing
tags: [mstest, dbf, binary-parsing, deleted-records, datatable, characterization-testing]

# Dependency graph
requires: [01-01]
provides:
  - DeletedRecordTests (interleaved deleted-record proof across all three readers)
  - DataTableReaderTests (DataTable column-type + cell-value assertions, including 'T' by value)
affects: [01-07, 01-08]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Interleaved deleted/live records (not trailing-only) prove the delete-flag skip is flag-driven, not an artifact of dropping the last record."
    - "Extreme-value probing: give deleted records values far outside the live range so a failed skip visibly moves DbfFieldReader's Min/MaxValues."
    - "Two distinct expected-string constants for a padded 'C' field (trimmed vs untrimmed) instead of one shared constant, so neither reader's expectation is smuggled from the other's."

key-files:
  created:
    - DbfToolsTests/DeletedRecordTests.cs
    - DbfToolsTests/DataTableReaderTests.cs
  modified: []

key-decisions:
  - "DeletedRecordTests fixture: QTY ('N', count=0) is the only field DbfFieldReader tracks; deleted records set QTY to 999000 (far above the live 150-275 range) and 1 (far below) as an unmistakable leak probe."
  - "DataTableReaderTests fixture includes a 'T' field (DateTime(2023,5,10,14,30,0) and DateTime(2024,1,1,9,15,0)) asserted by exact value -- this is the only path where 'T' can be pinned before plan 08's DbfReader.cs fix, and is the target that fix must match."
  - "DataTableReaderTests Record 1's ADATE uses year 1899 (<=1900) to pin DtDbfReader.cs's DBNull.Value default branch, in contrast to Record 0's year 2023 which exercises the normal assignment branch."

requirements-completed: [TEST-04, TEST-05]

coverage:
  - id: D1
    description: "Deleted records (0x2A) flagged interleaved with live records are absent from ReadDbf<T>(), ReadDbf() -> DataTable, and DbfFieldReader output, proven by per-field/per-cell value assertions plus an extreme-value min/max probe."
    requirement: "TEST-04"
    verification:
      - kind: unit
        ref: "DbfToolsTests/DeletedRecordTests.cs#ReadDbfGeneric_SkipsInterleavedDeletedRecords_SurvivingRecordsMatchLiveValuesByField"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/DeletedRecordTests.cs#ReadDbf_DataTablePath_SkipsInterleavedDeletedRecords_SurvivingRowsMatchLiveValuesByCell"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/DeletedRecordTests.cs#DbfFieldReader_ExcludesDeletedRecordsExtremeValues_FromMinMax"
        status: pass
    human_judgment: false
  - id: D2
    description: "The DataTable path's inferred column types (long, decimal, string, DateTime x2, bool, double) and per-cell values are asserted by value for a heterogeneous fixture including a binary-encoded 'T' field; the 'C' Trim divergence and 'D' DBNull.Value default are pinned in both directions."
    requirement: "TEST-05"
    verification:
      - kind: unit
        ref: "DbfToolsTests/DataTableReaderTests.cs#ReadDbf_InfersExactColumnCountAndTypes"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/DataTableReaderTests.cs#ReadDbf_Record0_AssertsExactCellValuesByType"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/DataTableReaderTests.cs#ReadDbf_Record1_PinsDBNullDateAndUntrimmedCode"
        status: pass
    human_judgment: false

duration: 6min
completed: 2026-07-13
status: complete
---

# Phase 1 Plan 4: Deleted Records and DataTable Reader Summary

**Interleaved deleted-record coverage across all three readers, plus by-value DataTable column-type and cell-value assertions -- including the only readable 'T' timestamp path before plan 08's fix, and the 'C' Trim divergence pinned in both directions.**

## Performance

- **Duration:** 6 min
- **Tasks:** 2
- **Files modified:** 2 (2 created)

## Accomplishments
- `DeletedRecordTests.cs` -- interleaved 4-record fixture (live, deleted, live, deleted) with a
  file-local `DeletedRecordRow` POCO. Deleted records carry extreme `QTY` values (999000 high,
  1 low) against a live range of 150-275, so a failed delete-flag skip would visibly move
  `DbfFieldReader`'s `MinValues`/`MaxValues`. Asserts exact surviving-record values by field
  through `ReadDbf<T>()`, by cell through `ReadDbf()` -> `DataTable`, and confirms
  `MinValues["QTY"] == 150` / `MaxValues["QTY"] == 275` through `DbfFieldReader`.
- `DataTableReaderTests.cs` -- 2-record heterogeneous fixture (`N`/`N`/`C`/`D`/`T`/`L`/`F`) asserting
  every inferred column's `DataType` (`long`, `decimal`, `string`, `DateTime` x2, `bool`, `double`)
  and every cell value by exact value, including a binary-encoded `T` field decoded via
  `DtDbfReader.cs`'s Julian-day + milliseconds logic (the reference implementation plan 08 mirrors
  into `DbfReader.cs`). Pins the `C` Trim divergence with two distinct expected-string constants and
  the `D` field's `DBNull.Value` default for a year <= 1900.
- Full non-Integration test suite: 16 passed, 0 failed (up from 7 before this plan).

## Task Commits

Each task was committed atomically:

1. **Task 1: Prove deleted records (0x2A) are skipped, on every reader** - `a4c3441` (test)
2. **Task 2: Assert the DataTable path's column types and cell values, including the Trim divergence** - `6a528fe` (test)

**Plan metadata:** pending (docs: complete plan)

## Files Created/Modified
- `DbfToolsTests/DeletedRecordTests.cs` - Interleaved deleted-record proof across `ReadDbf<T>()`, `ReadDbf()` -> `DataTable`, and `DbfFieldReader`, with an extreme-value min/max leak probe
- `DbfToolsTests/DataTableReaderTests.cs` - DataTable column-type + cell-value assertions for a heterogeneous fixture including `T`, pinning the `C` Trim and `D` DBNull divergences

## Decisions Made
- Extreme QTY values (999000 / 1) chosen to sit far outside the live 150-275 range so any leak from a failed delete-flag skip is unmistakable in `DbfFieldReader`'s min/max, not just in record count.
- `DataTableReaderTests` fixture's `T` field values use whole-second times (no fractional milliseconds) so `TimeOfDay.TotalMilliseconds` round-trips exactly through the Julian-day encode/decode pair without floating-point rounding risk.
- Kept `DataTableReaderTests`'s two `C`-value records (`"AB"`, `"ZQ"`) distinct per-record rather than reusing one value, consistent with D-04, while still tying the trimmed/untrimmed constants together via `.Trim()` to document (not merely assert) the relationship.

## Deviations from Plan

None - plan executed exactly as written. All acceptance criteria (both readers exercised for
deleted records, per-field `Assert.AreEqual` beyond counts, all required `DataType` assertions,
a by-value `T` assertion, two distinct `C`-field constants, absence of `ExpectedException`/
`Assert.ThrowsException`) were verified via grep and test runs before each commit. Both test
files passed on the first `dotnet test` run with no debugging iterations needed.

## Issues Encountered
None.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- The DataTable path's `T` value is now pinned by exact value in `DataTableReaderTests.cs` --
  plan 08's `DbfReader.cs` fix has a concrete target to match via the shared `julianToDateTime` helper.
- Deleted-record skipping is now proven on all three readers with an interleaved, extreme-value
  fixture, closing out TEST-04/TEST-05 and contributing to ROADMAP SC-3.
- No blockers.

---
*Phase: 01-characterization-test-harness*
*Completed: 2026-07-13*

## Self-Check: PASSED

All created files verified present on disk; both task commit hashes (a4c3441, 6a528fe) verified present in git log.
