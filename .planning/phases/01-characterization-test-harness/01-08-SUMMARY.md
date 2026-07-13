---
phase: 01-characterization-test-harness
plan: 08
subsystem: testing
tags: [dbf, binary-parsing, mstest, characterization-testing, reflection]

# Dependency graph
requires:
  - phase: 01-characterization-test-harness (plans 02-07)
    provides: A full by-value regression net across every field type, both reader paths, deleted
      records, min/max statistics, edge cases, byte-flip offset sensitivity, and the four pinned
      known-defect tests (Defect A, Defect B, Pin 3, Pin 4) that this plan's fixes needed to go RED
      against.
  - phase: 01-characterization-test-harness (plan 01)
    provides: DbfFileBuilder / KnownGoodBytes fixture primitives used to build this plan's new
      TSTAMP and unmapped-column fixtures.
provides:
  - DbfTools/DbfReader.cs now parses 'T' (timestamp) columns correctly and tolerates unmapped
    columns without desyncing the record cursor -- Defect A and Defect B are FIXED.
  - ROADMAP success criterion #1 satisfied in full -- one fixture, all six field types (N, C, D,
    F, L, T), every field of every record asserted by exact value via ReadDbf<T>().
  - Permanent regression guards for both fixed defects in KnownDefectsTests.cs.
  - A positive unmapped-column-tolerance test in FieldTypeTests.cs (general guarantee, not just the
    absence of the specific pinned misalignment).
affects: [02-refactor-phase (Pin 3/Pin 4 still deferred here -- API-03/API-04), 07-docs (DOCS-02
  migration note: Defect B fix is a consumer-visible behavior change for Crossbow)]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Read-before-decide for cursor-consuming fields: the 'T' case reads its 8 bytes UNCONDITIONALLY
       before checking property type, and the unmapped-column guard reads-and-discards
       field.fieldLen bytes BEFORE its continue -- both changes keep the binary cursor correct
       regardless of what happens with the value afterward."
    - "Fixed-defect regression guard: a KnownDefects-tagged test that pinned WRONG behavior is
       rewritten in place (same fixture bytes, corrected expectations, renamed with a _Fixed_
       infix) rather than deleted, so it becomes the permanent guard against the defect returning."

key-files:
  created: []
  modified:
    - DbfTools/DbfReader.cs
    - DbfToolsTests/KnownDefectsTests.cs
    - DbfToolsTests/FieldTypeTests.cs

key-decisions:
  - "Chose option (a) from the plan's either/or: kept the fixed Defect A/B tests in
     KnownDefectsTests.cs under [TestCategory(\"KnownDefects\")], with an updated class-level
     comment recording that they are now permanent regression guards for FIXED defects (rather than
     moving them into FieldTypeTests.cs and dropping the tag) -- keeps all defect history
     centralized in one file per the plan-07-established pattern."
  - "TSTAMP placed between ADATE and RATE (not at the end) in FieldTypeTests' fixture, per the
     plan's explicit reasoning: a 'T' field at the end would prove nothing, since a zero-byte read
     has nothing left to misalign."
  - "Expected TSTAMP values stored in a static DateTime[] indexed by recordIndex rather than added
     as [DataRow] parameters, because DateTime is not a compile-time constant and cannot be a
     DataRow attribute argument."
  - "The unmapped-column tolerance test's FIRST/THIRD 'C' values are sized to exactly match their
     field widths (6 bytes each) to avoid any ambiguity from the parser's known Trim() behavior on
     ReadDbf<T>()'s 'C' path."

patterns-established: []

requirements-completed: [TEST-02, TEST-03]

coverage:
  - id: D1
    description: "Defect A fixed: DbfReader.cs's switch gained a case 'T' that reads 8 bytes (Julian
      day + ms-since-midnight) and calls the shared julianToDateTime helper from DtDbfReader.cs
      (no duplication), assigning to DateTime properties only, but always consuming the 8 bytes."
    requirement: "TEST-02"
    verification:
      - kind: unit
        ref: "DbfToolsTests/KnownDefectsTests.cs#DefectA_Fixed_TimestampFieldParsesCorrectly_CodeFieldNoLongerMisaligned"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/FieldTypeTests.cs#ReadDbf_AssertsExactFieldValuesPerRecord"
        status: pass
    human_judgment: false
  - id: D2
    description: "Defect B fixed: the unmapped-column guard in DbfReader.cs now reads and discards
      field.fieldLen bytes before its continue, so undeclared columns no longer desync the cursor
      for every field that follows them (equal-length and different-length cases both proven)."
    requirement: "TEST-03"
    verification:
      - kind: unit
        ref: "DbfToolsTests/KnownDefectsTests.cs#DefectB_Fixed_UnmappedColumn_NoLongerDesyncsCursor_EqualLengthOrphanAndOmega"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/KnownDefectsTests.cs#DefectB_Fixed_UnmappedColumn_NoLongerDesyncsCursor_DifferentLength_MagnitudeTracksFieldLen"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/FieldTypeTests.cs#ReadDbf_ToleratesUnmappedColumn_DeclaredPropertiesStillReadCorrectly"
        status: pass
    human_judgment: false
  - id: D3
    description: "ROADMAP success criterion #1 satisfied in full: one byte-by-byte DbfFileBuilder
      fixture, fed to ReadDbf<T>(), asserts the exact value of every field of every record across
      all six field types (N, C, D, F, L, T), with TSTAMP placed mid-record to prove exact 8-byte
      consumption and a cross-check that ReadDbf<T>() and the DataTable path agree."
    requirement: "TEST-02"
    verification:
      - kind: unit
        ref: "DbfToolsTests/FieldTypeTests.cs#ReadDbf_AssertsExactFieldValuesPerRecord"
        status: pass
    human_judgment: false
  - id: D4
    description: "The entire non-Integration harness (34 tests: 33 pre-existing + 1 new tolerance
      test) is GREEN after the parser change, and the load-bearing struct layouts
      (DbfTools/Structs/*.cs) are untouched."
    verification:
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj --filter \"TestCategory!=Integration\" (34 passed, 0 failed)"
        status: pass
      - kind: other
        ref: "git diff --exit-code DbfTools/Structs/ (exit 0)"
        status: pass
    human_judgment: false

duration: 4min
completed: 2026-07-13
status: complete
---

# Phase 1 Plan 8: Defect A/B Fix and Full-Type Characterization Summary

**DbfReader.cs now parses 'T' timestamps and tolerates unmapped columns without desyncing the record cursor, closing the two defects plan 07 pinned, with ROADMAP success criterion #1 satisfied by a single fixture asserting all six field types by exact value.**

## Performance

- **Duration:** 4 min
- **Started:** 2026-07-13T14:40:45-04:00 (first commit)
- **Completed:** 2026-07-13T14:44:09-04:00 (last commit)
- **Tasks:** 3
- **Files modified:** 3

## Accomplishments
- Added a `case 'T':` arm to `DbfReader.cs`'s switch that reads exactly 8 bytes (little-endian Int32 Julian day + little-endian Int32 milliseconds-since-midnight, converted to ticks) unconditionally, calling the existing `julianToDateTime` helper already defined in `DtDbfReader.cs` (same `partial class DbfReader`) rather than duplicating it -- fixing Defect A.
- Fixed the unmapped-column guard (`if (property == null) { continue; }`) to read and discard `field.fieldLen` bytes before continuing, so the record cursor no longer desyncs when a DBF column has no matching CLR property -- fixing Defect B.
- Verified the fix's precision empirically: `dotnet test --filter "TestCategory!=Integration&TestCategory!=KnownDefects"` stayed 27/27 green immediately after the fix (every plan 02-05 test unaffected), and `TestCategory=KnownDefects` went from 6/6 green to exactly 3 RED (Defect A's misalignment pin, both Defect B pins) / 3 green (the DataTable contrast test, Pin 3, Pin 4) -- the precise RED signature the plan predicted.
- Rewrote the Defect A and Defect B tests in `KnownDefectsTests.cs` (same fixture bytes, corrected expectations, renamed with a `_Fixed_` infix) to assert the CORRECT behavior; kept them tagged `[TestCategory("KnownDefects")]` as permanent regression guards, per the plan's option (a). Pins 3 and 4 (DtDbfReader 'N'-inference crash, mapped-unsupported-type zero-byte read) untouched and still passing, per the plan's explicit "do not fix" scope.
- Completed ROADMAP success criterion #1: `FieldTypeTests.cs`'s heterogeneous fixture gained a `TSTAMP` ('T', 8 bytes) column placed mid-record (between `ADATE` and `RATE`, not at the end), so a wrong byte count would visibly corrupt `RATE`/`ACTIVE` too. Added a cross-check asserting `ReadDbf<T>()` and the DataTable path agree on the same TSTAMP bytes.
- Added `ReadDbf_ToleratesUnmappedColumn_DeclaredPropertiesStillReadCorrectly` to `FieldTypeTests.cs` -- a positive statement of the general unmapped-column guarantee (as opposed to `KnownDefectsTests.cs`'s now-fixed pins, which only prove the specific misalignment is gone).
- Full non-Integration suite: 34/34 passing (33 pre-existing + 1 new tolerance test) -- the harness lands GREEN with the parser change in place.
- `git diff --exit-code DbfTools/Structs/` confirms the load-bearing `[StructLayout(Pack = 1)]` struct layouts were never touched.

## Task Commits

Each task was committed atomically:

1. **Task 1: Fix Defect A ('T' case) and Defect B (unmapped-column cursor) in DbfReader.cs** - `0daae9c` (fix)
2. **Task 2: Convert the Defect A and Defect B pins to correct-behavior assertions** - `9e503f8` (test)
3. **Task 3: Complete ROADMAP success criterion #1 -- assert 'T' and unmapped-column tolerance in FieldTypeTests** - `29811cb` (test)

**Plan metadata:** pending (docs: complete plan)

## Files Created/Modified
- `DbfTools/DbfReader.cs` - Added `case 'T':` (8-byte timestamp read, calls `julianToDateTime` from `DtDbfReader.cs`) and fixed the unmapped-column guard to read-and-discard `field.fieldLen` bytes before `continue`
- `DbfToolsTests/KnownDefectsTests.cs` - Rewrote Defect A and Defect B tests to assert CORRECT behavior (same fixtures, `_Fixed_` renamed methods), updated class-level doc comment; Pins 3-4 unchanged
- `DbfToolsTests/FieldTypeTests.cs` - Added `TSTAMP` ('T') to the six-type fixture (mid-record placement), added `Tstamp`/`ExpectedTstamps`/DataTable cross-check assertions, added a new unmapped-column tolerance test and fixture

## Decisions Made
- Kept the fixed Defect A/B tests in `KnownDefectsTests.cs` under the `KnownDefects` category (option a) rather than moving them to `FieldTypeTests.cs`/a new `RegressionTests.cs` -- centralizes all defect history in the file plan 07 established as the standing home for harness-surfaced defects.
- Placed `TSTAMP` between `ADATE` and `RATE` (not at the fixture's end) so that a wrong 8-byte read would visibly corrupt two downstream fields, not zero.
- Stored expected `TSTAMP` values in a `static readonly DateTime[]` indexed by `recordIndex` rather than as `[DataRow]` parameters, since `DateTime` cannot be a compile-time constant attribute argument.
- Sized the unmapped-column tolerance fixture's `FIRST`/`THIRD` 'C' values to exactly match their field widths, avoiding any ambiguity from `ReadDbf<T>()`'s known `.Trim()` behavior on 'C' fields.

## Deviations from Plan

None - plan executed exactly as written. Both fixes matched the plan's exact required shape (read-before-decide for 'T', read-and-discard for the unmapped-column guard); no `default` arm, no `'M'` case, no struct changes, no renames were added; all acceptance criteria (grep checks, `git diff --exit-code DbfTools/Structs/`, both filtered test runs) passed before each commit.

## Consumer-Visible Behavior Change (Phase 7 / DOCS-02) -- Reconfirmed

As documented in plan 07's SUMMARY and now landed: fixing Defect B changes what `ReadDbf<T>()` returns for any real Aloha table containing a column Crossbow's model class does not declare. Crossbow was silently reading MISALIGNED GARBAGE in that case before this fix; it now reads every declared column correctly regardless of undeclared columns interspersed among them. This is a live, strictly-correct behavior change that must be called out in Phase 7's migration notes (DOCS-02).

## Issues Encountered
None. The fix's RED signature against `KnownDefectsTests.cs` (exactly 3 of 6 tests going red -- Defect A's misalignment pin and both Defect B pins) matched the plan's prediction exactly on the first run, confirming the fix changed precisely what it intended to change.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- ROADMAP success criterion #1 is satisfied in full: one byte-by-byte fixture asserts all six field types (N, C, D, F, L, T) by exact value via `ReadDbf<T>()`.
- Defects A and B are fixed and permanently guarded against reintroduction; Pins 3 and 4 remain correctly deferred to Phase 2 (API-03 `DbfFormatException`, API-04 bounds checks / `default` arm).
- D-05's build order was honored end to end across the whole phase: harness (plans 01-06) -> pin buggy behavior (plan 07) -> fix (plan 08 task 1) -> re-assert correct values (plan 08 tasks 2-3).
- Phase 1 (characterization-test-harness) is now complete. Phase 2 (refactor-phase) can proceed with a full by-value regression net under every field type, both reader paths, deleted records, min/max statistics, edge cases, and the two now-fixed defects -- exactly the precondition the milestone's Hard Gate #1 required before touching this parser.
- No blockers.

---
*Phase: 01-characterization-test-harness*
*Completed: 2026-07-13*

## Self-Check: PASSED

All modified files verified present on disk (`DbfTools/DbfReader.cs`, `DbfToolsTests/KnownDefectsTests.cs`, `DbfToolsTests/FieldTypeTests.cs`); all 4 commit hashes (`0daae9c`, `9e503f8`, `29811cb`, `4f222a1`) verified present in git log.
