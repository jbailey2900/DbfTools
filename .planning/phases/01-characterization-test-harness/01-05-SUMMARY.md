---
phase: 01-characterization-test-harness
plan: 05
subsystem: testing
tags: [mstest, dbf, binary-parsing, characterization-testing, arraylist, min-max-stats]

# Dependency graph
requires:
  - phase: 01-characterization-test-harness (plan 01)
    provides: DbfFileBuilder (fluent DBF byte emitter) and BuildToTempFile/FlipByte/WriteToTempFile fixture primitives
provides:
  - DbfFieldReaderTests -- pins the untyped ArrayList<FieldDescriptor> return and hand-computed Min/MaxValues by exact value
  - EdgeCaseTests -- pins empty table, boundary numerics, padded/empty strings, invalid dates, and the three readers' shared missing-file contract
affects: [02-refactor-phase (API-01 ArrayList->List<FieldDescriptor> swap, API-02/API-03 exception-handling rework), 01-07 (KnownDefects triage)]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Raw byte-patching a single-field fixture (FlipByte over a fixed, hand-computed offset range) to inject values DbfFileBuilder's typed encoders cannot express directly (e.g. an uncalendrical 'D' date string) without touching production parsing code."

key-files:
  created:
    - DbfToolsTests/DbfFieldReaderTests.cs
    - DbfToolsTests/EdgeCaseTests.cs
  modified: []

key-decisions:
  - "DbfFieldReaderTests fixture uses two integer 'N' fields (QTY1 count==0, spread -120..500 including a negative value; QTY2 count==0, spread 7..999) plus one decimal 'N' field (AMOUNT count==2) to prove the decimal-field exclusion from Min/MaxValues is not incidental to having only one 'N' field."
  - "EdgeCaseTests' boundary-numeric fixture places the OverflowException-triggering record (record 1) between two normal records (0 and 2) specifically to observe and pin the resulting PARTIAL list -- record 0 present, record 1 and record 2 both absent -- rather than just asserting a single-record file returns empty."
  - "EdgeCaseTests' invalid-date fixture is a single-field, single-record file with known, hand-computed byte offsets (headerLen=65, ADATE at bytes 66-73), built via DbfFileBuilder.Build() + FlipByte rather than an extra builder API, since RequireDateTime only accepts a real DateTime and a Feb-30/all-zero date cannot be constructed in C# to pass through the normal encoder."

patterns-established:
  - "Pattern: FlipByte a placeholder-DateTime-encoded 'D' field to raw ASCII '0' bytes post-Build() to construct a fixture bytes cannot otherwise be produced by DbfFileBuilder's typed API without expanding it."

requirements-completed: [TEST-06, TEST-07]

coverage:
  - id: D1
    description: "DbfFieldReader.ReadDbf()'s ArrayList<FieldDescriptor> return is pinned by exact value (fieldName, fieldType, fieldLen, count for all 5 fields), proving Phase 2's API-01 swap to List<FieldDescriptor> is safe."
    requirement: "TEST-06"
    verification:
      - kind: unit
        ref: "DbfToolsTests/DbfFieldReaderTests.cs#ReadDbf_ReturnsFieldDescriptorsByValue"
        status: pass
    human_judgment: false
  - id: D2
    description: "DbfFieldReader's Min/MaxValues are asserted against hand-computed expected values for two integer 'N' fields, and the decimal 'N' field is proven absent from both dictionaries."
    requirement: "TEST-06"
    verification:
      - kind: unit
        ref: "DbfToolsTests/DbfFieldReaderTests.cs#ReadDbf_ComputesHandComputedMinMaxForIntegerNFields"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/DbfFieldReaderTests.cs#ReadDbf_ExcludesDecimalNFieldFromMinMaxStatistics"
        status: pass
    human_judgment: false
  - id: D3
    description: "Empty table (zero records): ReadDbf<T>() returns an empty list without throwing; ReadDbf() -> DataTable has zero rows but preserves Columns.Count and each column's inferred type."
    requirement: "TEST-07"
    verification:
      - kind: unit
        ref: "DbfToolsTests/EdgeCaseTests.cs#EmptyTable_ReadDbfGeneric_ReturnsEmptyListWithoutThrowing"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/EdgeCaseTests.cs#EmptyTable_ReadDbfDataTable_HasZeroRowsButPreservesColumnsAndTypes"
        status: pass
    human_judgment: false
  - id: D4
    description: "Boundary numeric values: the maximum value that fits a declared fieldLen and a negative value both parse correctly; a value that overflows the target int property throws OverflowException, silently swallowed by DbfReader's outer catch, truncating the returned list to only the records completed before the throw (defect flagged for plan 07 KnownDefects triage)."
    requirement: "TEST-07"
    verification:
      - kind: unit
        ref: "DbfToolsTests/EdgeCaseTests.cs#BoundaryNumerics_MaxFitAndNegativeParseCorrectly_OverflowSilentlyTruncatesTheRead"
        status: pass
    human_judgment: false
  - id: D5
    description: "Empty and padded string fields: an all-spaces 'C' field comes back as string.Empty (trimmed) from ReadDbf<T>() but as untrimmed spaces from the DataTable path; a 'C' field shorter than its declared width is trimmed to its content on one path and space-padded on the other."
    requirement: "TEST-07"
    verification:
      - kind: unit
        ref: "DbfToolsTests/EdgeCaseTests.cs#PaddedStringFields_ReadDbfGeneric_TrimsBlankToEmptyAndShortToContent"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/EdgeCaseTests.cs#PaddedStringFields_ReadDbfDataTable_KeepsSpacesUntrimmed"
        status: pass
    human_judgment: false
  - id: D6
    description: "Invalid date values ('00000000'): ReadDbf<T>() leaves the property at DateTime.MinValue (ArgumentOutOfRangeException swallowed); the DataTable path leaves the cell at DBNull.Value (year not > 1900 guard)."
    requirement: "TEST-07"
    verification:
      - kind: unit
        ref: "DbfToolsTests/EdgeCaseTests.cs#InvalidDate_ReadDbfGeneric_LeavesPropertyAtDateTimeMinValue"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/EdgeCaseTests.cs#InvalidDate_ReadDbfDataTable_CellStaysDBNull"
        status: pass
    human_judgment: false
  - id: D7
    description: "A missing file path returns an empty (not-thrown) result from all three readers: ReadDbf<T>() returns an empty list, ReadDbf() returns an empty DataTable (0 columns, 0 rows), DbfFieldReader.ReadDbf() returns an empty ArrayList."
    requirement: "TEST-07"
    verification:
      - kind: unit
        ref: "DbfToolsTests/EdgeCaseTests.cs#MissingFile_AllThreeReaders_ReturnEmptyResultsWithoutThrowing"
        status: pass
    human_judgment: false

duration: 12min
completed: 2026-07-13
status: complete
---

# Phase 1 Plan 5: DbfFieldReader Statistics and Edge Case Characterization Summary

**Hand-computed Min/Max statistics and the ArrayList<FieldDescriptor> return pinned for DbfFieldReader, plus four edge-case classes and a missing-file contract check pinned across all three readers -- including an empirically discovered OverflowException-swallowing defect.**

## Performance

- **Duration:** 12 min
- **Started:** 2026-07-13T14:13:27-04:00 (first commit)
- **Completed:** 2026-07-13T14:14:37-04:00 (last commit)
- **Tasks:** 2
- **Files modified:** 2 (2 created)

## Accomplishments
- Built `DbfFieldReaderTests` with a heterogeneous, non-sentinel, 3-record fixture (two integer `'N'` fields with a wide value spread including a negative number, one decimal `'N'` field, one `'C'` field, one `'D'` field) and proved: (a) `DbfFieldReader.ReadDbf()`'s untyped `ArrayList` return contains exact `FieldDescriptor` values for `fieldName`/`fieldType`/`fieldLen`/`count` across all 5 fields, and (b) `MinValues`/`MaxValues` match hand-computed literals for both integer fields while the decimal field is proven absent from both dictionaries
- Built `EdgeCaseTests` covering all four TEST-07 edge-case classes by value: empty table (schema preserved with 0 rows), boundary numerics (max-fits-fieldLen and negative values parse correctly; an overflow value throws `OverflowException` that is silently swallowed, truncating the returned list), padded/empty `'C'` strings (trimmed vs. untrimmed divergence between the two readers), and invalid `'D'` dates (`DateTime.MinValue` vs. `DBNull.Value` divergence)
- Additionally pinned the shared "missing file returns empty, never throws" contract across all three readers (`ReadDbf<T>()`, `ReadDbf()` -> `DataTable`, `DbfFieldReader.ReadDbf()`) in one test
- Empirically confirmed (by running the tests, not just reading code) that `FieldDescriptor.fieldName` marshals cleanly with no trailing nulls/padding, and that the `OverflowException` from `int.Parse` on an over-wide `'N'` value is swallowed by `DbfReader`'s outer catch, silently truncating the parse to only the records fully processed before the throw -- flagged below for plan 07's `KnownDefects` triage
- All 27 tests in the non-Integration suite pass (16 pre-existing + 3 + 8 new)

## Task Commits

Each task was committed atomically:

1. **Task 1: Pin DbfFieldReader's descriptor list and Min/Max statistics by value** - `aa96cec` (test)
2. **Task 2: Pin the edge cases -- empty table, boundary numerics, padded strings, invalid dates** - `bc4b9d0` (test)

**Plan metadata:** pending (docs: complete plan)

## Files Created/Modified
- `DbfToolsTests/DbfFieldReaderTests.cs` - Pins `DbfFieldReader.ReadDbf()`'s `ArrayList<FieldDescriptor>` return and hand-computed `MinValues`/`MaxValues`, including the decimal-field exclusion, across 3 test methods
- `DbfToolsTests/EdgeCaseTests.cs` - Pins empty table, boundary numerics, padded/empty strings, invalid dates, and the three readers' missing-file contract across 8 test methods and 4 file-local fixture POCOs

## Decisions Made
- `DbfFieldReaderTests`'s fixture deliberately uses TWO integer `'N'` fields (not one) so the decimal-field exclusion assertion cannot be satisfied by coincidence (e.g. a bug that excludes ALL fields would still "pass" a single-integer-field fixture's exclusion check for the decimal field, but a second, correctly-tracked integer field proves the exclusion is specific to `count != 0`).
- `EdgeCaseTests`'s boundary-numeric fixture places the overflow-triggering record between two normal records (record 0 valid, record 1 overflows, record 2 never reached) specifically to observe and pin the resulting PARTIAL list, rather than a trivial single-record file that would only prove "returns empty" without showing the truncation-mid-stream behavior.
- The invalid-date fixture is built via `DbfFileBuilder.Build()` + `FlipByte` over a hand-computed byte range (rather than adding a new builder method) because `DbfFileBuilder.RequireDateTime` only accepts a real `DateTime` value, and C# cannot construct an invalid calendar date (e.g. `new DateTime(2023, 2, 30)`) to pass through the normal encoder in the first place.

## Deviations from Plan

None - plan executed exactly as written. All acceptance criteria (ArrayList/FieldDescriptor cast presence, `MinValues`/`MaxValues` `Assert.AreEqual` usage, decimal-field absence assertions, four edge-case categories, `DBNull.Value` and `DateTime.MinValue` pins, missing-file empty-not-throw assertions across all three readers, absence of `ExpectedException`/`Assert.ThrowsException`) were verified by running each task's filtered test suite before committing.

## Known Defects Discovered (for plan 07 triage)

- **OverflowException silently swallowed, causing partial data loss.** In `DbfReader.ReadDbf<T>()`, an `'N'` field value that is a syntactically valid decimal but overflows the target CLR property type (e.g. a 12-digit value into an `int` property) throws `System.OverflowException` from `int.Parse`. This propagates out of the per-record processing loop to the method's single top-level `catch (Exception ex)` (`DbfReader.cs:196`), which logs to `Console.WriteLine` and returns whatever records were fully processed *before* the throw -- silently dropping the offending record AND every record after it, with no signal to the caller that the read was truncated. Pinned by value in `EdgeCaseTests.BoundaryNumerics_MaxFitAndNegativeParseCorrectly_OverflowSilentlyTruncatesTheRead`. This is exactly the class of defect Phase 2's API-02 (exceptions propagate) and API-03 (`DbfFormatException`) are scoped to fix.

## Issues Encountered
None. All empirical assumptions (field-name marshaling with no trailing nulls, hand-computed Min/Max values, the exact overflow-truncation shape, the DBNull/MinValue divergence) were confirmed correct on the first test run with no fixture rework needed.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- `DbfFieldReaderTests` and `EdgeCaseTests` give Phase 2's API-01 (ArrayList -> List<FieldDescriptor>) and API-02/API-03 (exception-handling rework) a concrete regression oracle: any change to the return shape, the Min/Max computation, or the three readers' error contracts will now show up as a failing assertion rather than a silent behavior change.
- The OverflowException-swallowing defect discovered here is ready for plan 07's `KnownDefectsTests.cs` to formalize under `[TestCategory("KnownDefects")]`.
- No blockers.

---
*Phase: 01-characterization-test-harness*
*Completed: 2026-07-13*

## Self-Check: PASSED

Both created files verified present on disk (`DbfToolsTests/DbfFieldReaderTests.cs`, `DbfToolsTests/EdgeCaseTests.cs`); both task commit hashes (`aa96cec`, `bc4b9d0`) verified present in git log.
