---
phase: 01-characterization-test-harness
plan: 03
subsystem: testing
tags: [mstest, dbf, binary-parsing, characterization-testing, mutation-testing]

# Dependency graph
requires:
  - phase: 01-01
    provides: DbfFileBuilder (fluent byte emitter, proven against KnownGoodBytes oracle)
provides:
  - FieldTypeTests.cs — by-value assertions for every field type ReadDbf<T>() currently handles (N, C, D, F, L)
  - OffsetSensitivityTests.cs — permanent byte-flip mutation tests proving the parser is offset-sensitive
affects: [01-08]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "File-local fixture POCOs per test file (not shared across Phase 1 test files) to avoid cross-plan conflicts within the same execution wave."
    - "Mutation test pattern: FlipByte a known-good byte[], parse both, Assert.AreNotEqual on the affected field only — never pin the corrupted value."
    - "Two distinct offset-sensitivity cases: header.recordLen corruption (record-stride) vs. field-descriptor fieldLen corruption (record-content)."

key-files:
  created:
    - DbfToolsTests/FieldTypeTests.cs
    - DbfToolsTests/OffsetSensitivityTests.cs
  modified: []

key-decisions:
  - "FieldTypeTests fixture uses 7 fields (two 'N' widths, two 'C' widths, one each of D/F/L) across 3 records, all distinct/non-zero/non-repeating values, per D-04/TEST-03."
  - "Amount ('N' into decimal) compared via decimal.Parse of a string DataRow argument rather than a double literal, to avoid binary floating-point rounding noise — MSTest DataRow attributes cannot carry decimal constants directly."
  - "OffsetSensitivityTests uses its own smaller 3-field (N/C/L) fixture, independent of FieldTypeTests' POCO, satisfying the 'reuse shape, not POCO' plan instruction."
  - "Content-offset mutation targets the CODE field's fieldLen descriptor byte (6->5) rather than a byte inside record data, because fixed-width record content only self-corrupts its own field — corrupting the field-length descriptor is what actually shifts an ADJACENT field's read boundary, matching the plan's literal 'adjacent field shifts' requirement."

requirements-completed: [TEST-02, TEST-03]

coverage:
  - id: D1
    description: "Every field of every record in a heterogeneous, non-sentinel, 3-record/7-field fixture is asserted by exact value for 'N' (int and decimal), 'C' (short and wide, both padding directions), 'D', 'F' (double), and 'L' (alternating true/false) via ReadDbf<T>()."
    requirement: "TEST-02"
    verification:
      - kind: unit
        ref: "DbfToolsTests/FieldTypeTests.cs#ReadDbf_AssertsExactFieldValuesPerRecord"
        status: pass
    human_judgment: false
  - id: D2
    description: "Fixture data across both new test files is heterogeneous and non-sentinel — distinct, non-zero, non-repeating values per field/record, with varying field lengths between adjacent same-type fields (TEST-03)."
    requirement: "TEST-03"
    verification:
      - kind: unit
        ref: "DbfToolsTests/FieldTypeTests.cs and DbfToolsTests/OffsetSensitivityTests.cs (manually inspected fixture literals)"
        status: pass
    human_judgment: false
  - id: D3
    description: "A one-byte corruption of the header's record-stride byte (recordLen) provably shifts subsequent records' parsed output — ROADMAP SC-2, record-stride case. Manually verified: record[1].Name went from 'BetaSecond' to 'etaSecondN' and the corrupted parse lost a record (3 -> 2)."
    verification:
      - kind: unit
        ref: "DbfToolsTests/OffsetSensitivityTests.cs#FlippingRecordStrideByte_ShiftsSubsequentRecordsAndChangesParsedOutput"
        status: pass
    human_judgment: false
  - id: D4
    description: "A one-byte corruption inside the record's content region (a field-length descriptor byte) provably shifts an adjacent field's parsed value — ROADMAP SC-2, record-content case. Manually verified: record[0].Name went from 'AlphaFirst' to '4AlphaFirs'."
    verification:
      - kind: unit
        ref: "DbfToolsTests/OffsetSensitivityTests.cs#FlippingFieldLengthDescriptorByte_ShiftsAdjacentFieldAndChangesParsedOutput"
        status: pass
    human_judgment: false

duration: 12min
completed: 2026-07-13
status: complete
---

# Phase 1 Plan 3: Field-Type Value Assertions and Offset-Sensitivity Mutation Tests Summary

**By-value assertions for every field type the parser currently handles (N, C, D, F, L) across a heterogeneous 3-record fixture, plus two permanent byte-flip mutation tests proving the parser is not offset-blind — ROADMAP success criteria #1 and #2, made executable.**

## Performance

- **Duration:** 12 min
- **Started:** 2026-07-13T17:52:xx Z (approx, first commit b85a9e4)
- **Completed:** 2026-07-13T17:55:55Z (last commit b10b11f)
- **Tasks:** 2
- **Files modified:** 2 (both created)

## Accomplishments
- Built a 7-field, 3-record `DbfFileBuilder` fixture (`QTY`/`AMOUNT` as two differently-shaped 'N' fields into `int`/`decimal`, `CODE`/`DESCR` as two differently-shaped 'C' fields exercising both padding directions, `ADATE`, `RATE` into `double` via 'F', `ACTIVE` alternating true/false via 'L') and asserted the exact value of every field of every record via `ReadDbf<T>()` — 3 `[TestMethod]`/`[DataRow]` cases, 21 total field assertions, all `Assert.AreEqual`
- Pinned current-as-is behaviors per D-01: 'C' values return trimmed; 'L' only maps `'Y'` to `true`
- Built a second, independent 3-field (`N`/`C`/`L`) fixture in `OffsetSensitivityTests.cs` and proved two distinct one-byte corruptions both change parsed output without pinning the corrupted value (`Assert.AreNotEqual` only, per D-04):
  - **Record-stride case:** incrementing `header.recordLen`'s low byte by one shifted `record[1].Name` from `"BetaSecond"` to `"etaSecondN"` and dropped the corrupted parse from 3 to 2 records
  - **Record-content case:** decrementing the `CODE` field descriptor's `fieldLen` byte from 6 to 5 shifted the adjacent `NAME` field's `record[0].Name` from `"AlphaFirst"` to `"4AlphaFirs"`
- Both mutation values were manually verified with a temporary `Assert.Fail` debug probe before finalizing the real assertions (see Deviations — this is documented, not a shortcut)

## Task Commits

Each task was committed atomically:

1. **Task 1: Assert N, C, D, F, L by value across heterogeneous multi-record fixtures** - `b85a9e4` (test)
2. **Task 2: Prove offset-sensitivity with a permanent byte-flip mutation test** - `b10b11f` (test)

**Plan metadata:** pending (docs: complete plan)

## Files Created/Modified
- `DbfToolsTests/FieldTypeTests.cs` - `FieldTypeTests` class with file-local `FieldTypeRecord` POCO; by-value assertions for 'N', 'C', 'D', 'F', 'L' across a 3-record heterogeneous fixture
- `DbfToolsTests/OffsetSensitivityTests.cs` - `OffsetSensitivityTests` class with file-local `OffsetFixtureRecord` POCO; two byte-flip mutation tests (record-stride and record-content-offset)

## Decisions Made
- Used `[TestMethod]` + `[DataRow]` instead of `[DataTestMethod]` in `FieldTypeTests.cs` — MSTest 4.3.2 flags `[DataTestMethod]` as obsolete (MSTEST0044); `[TestMethod]` now supports `DataRow` directly.
- Passed the expected `decimal` amount to `DataRow` as a `string` and parsed it with `decimal.Parse(..., CultureInfo.InvariantCulture)` inside the test body, since C# attribute arguments cannot carry `decimal` constants.
- Chose the field-descriptor `fieldLen` byte (not a byte inside the record's actual field bytes) as the "record content offset" mutation target, because in a fixed-width format a byte flip inside one field's own data only corrupts that field — it never shifts an adjacent field's read boundary. Corrupting the length descriptor is what produces the adjacent-field shift the plan's acceptance criteria describe.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - lint/analyzer] Replaced `[DataTestMethod]` with `[TestMethod]`**
- **Found during:** Task 1
- **Issue:** MSTest 4.3.2's analyzer (MSTEST0044) flags `[DataTestMethod]` as obsolete in favor of `[TestMethod]`, which now supports `DataRow` directly.
- **Fix:** Changed the attribute; behavior identical, warning eliminated.
- **Files modified:** `DbfToolsTests/FieldTypeTests.cs`
- **Commit:** `b85a9e4`

### Process note (not a deviation from the plan's required outcome)

Before finalizing `OffsetSensitivityTests.cs`, both mutation assertions were temporarily changed to `Assert.Fail($"DEBUGPROBE ...")` to capture and confirm the actual corrupted values (`"etaSecondN"` and `"4AlphaFirs"`) satisfy the acceptance criterion "the mutation demonstrably changes parsed output." These probes were reverted to the real `Assert.AreNotEqual` assertions before committing; no probe code was committed. The captured values are recorded above and in `coverage` D3/D4.

## Issues Encountered
None.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- `FieldTypeTests.cs` and `OffsetSensitivityTests.cs` establish the file-local-POCO and mutation-test patterns that plan 08 will extend when it adds a 'T' field to `FieldTypeTests.cs` after the Defect A fix lands.
- Full test suite (`dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"`) passes: 9 total tests (3 from plan 01, 1 pre-existing, 3 from this plan's Task 1, 2 from this plan's Task 2).
- No blockers.

---
*Phase: 01-characterization-test-harness*
*Completed: 2026-07-13*

## Self-Check: PASSED

All created files verified present on disk; both task commit hashes (b85a9e4, b10b11f) verified present in git log.
