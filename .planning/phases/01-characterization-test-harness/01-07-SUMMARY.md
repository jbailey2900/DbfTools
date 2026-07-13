---
phase: 01-characterization-test-harness
plan: 07
subsystem: testing
tags: [mstest, dbf, binary-parsing, characterization-testing, feathers-tests]

# Dependency graph
requires:
  - phase: 01-characterization-test-harness (plan 01)
    provides: DbfFileBuilder (fluent DBF byte emitter) and BuildToTempFile/FlipByte/WriteToTempFile fixture primitives
provides:
  - KnownDefectsTests.cs -- the [TestCategory("KnownDefects")] category (first use in this codebase),
    the standing home for future defect pins (D-02)
  - Four passing pins of the parser's CURRENT wrong behavior: Defect A ('T' zero-byte read), Defect B
    (unmapped-column cursor desync, two length variants), Pin 3 (DtDbfReader 'N'-inference crash,
    empirically confirmed ArgumentException), Pin 4 (mapped-property/unsupported-type-byte zero-byte read)
affects: [01-08 (fixes Defect A and Defect B against these pins), 02-refactor-phase (API-03/API-04 -- Pin 3/Pin 4 deferred here)]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "First use of [TestCategory(\"KnownDefects\")] in this codebase -- a standing category (not a one-off) for pinning current-wrong-behavior defects, distinct from [TestCategory(\"Integration\")]."
    - "Post-Build() descriptor-byte patch to force an unsupported field TYPE BYTE (e.g. 'M' Memo) while keeping the record's raw bytes deterministic -- build the field as a normal supported type via DbfFileBuilder, then FlipByte only the FieldDescriptor's type-byte offset (header + preceding descriptors*32 + 11)."

key-files:
  created:
    - DbfToolsTests/KnownDefectsTests.cs
  modified: []

key-decisions:
  - "Defect A's precise pin targets the field DIRECTLY after 'T' (CODE), asserting the exact misaligned string \"??%\\0\" by Assert.AreEqual rather than settling for AreNotEqual, per the plan's explicit instruction; the further-downstream QTY field is included in the fixture (for cascading realism) but its misaligned value is not pinned."
  - "Defect B uses two fixtures with an equal-length (6 vs 6) and a different-length (3 vs 6) unmapped ORPHAN column to prove the desync magnitude tracks the skipped column's fieldLen exactly, not something incidental."
  - "Pin 3's fixture bypasses DbfFileBuilder's numeric formatter by passing a raw string value (\"1.23\") directly into WithRecord for a count==0 'N' field -- the only way to inject a '.' into a field the type-inference sampler expects to be dot-free."
  - "Pin 4's Memo ('M') field is built via the normal 'C' encoder (fully supported, deterministic ASCII bytes) then its FieldDescriptor's type byte is patched from 'C' (0x43) to 'M' (0x4D) post-Build(), since DbfFileBuilder's EncodeField has no 'M' case by design (D-03 circularity: it only encodes what production code understands)."
  - "Empirically confirmed (not assumed) that dt.Columns.Add() re-adding an already-table-owned DataColumn instance throws System.ArgumentException, resolving RESEARCH.md's UNVERIFIED prediction between DuplicateNameException and ArgumentException."

patterns-established:
  - "Pattern: KnownDefectsTests.cs as the permanent home for any further defect the harness surfaces -- new pins get appended here under [TestCategory(\"KnownDefects\")], never a new file, so triage stays centralized."

requirements-completed: [TEST-02, TEST-03]

coverage:
  - id: D1
    description: "Defect A ('T' field consumes zero bytes in DbfReader.cs, misaligning every subsequent field) is pinned by an exact-value passing test, contrasted against the DataTable path's correct 'T' handling on the same fixture bytes."
    requirement: "TEST-02"
    verification:
      - kind: unit
        ref: "DbfToolsTests/KnownDefectsTests.cs#DefectA_TimestampFieldConsumesZeroBytes_MisalignsSubsequentCodeField"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/KnownDefectsTests.cs#DefectA_DataTablePath_ProducesCorrectTimestampAndSubsequentField"
        status: pass
    human_judgment: false
  - id: D2
    description: "Defect B (an unmapped column's `continue` skips reading its bytes, desyncing the record cursor) is pinned by exact value in two fixtures -- equal-length and different-length unmapped columns -- proving the desync magnitude tracks the skipped column's fieldLen."
    requirement: "TEST-03"
    verification:
      - kind: unit
        ref: "DbfToolsTests/KnownDefectsTests.cs#DefectB_UnmappedColumn_DesyncsCursor_EqualLengthOrphanAndOmega"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/KnownDefectsTests.cs#DefectB_UnmappedColumn_DesyncsCursor_DifferentLength_MagnitudeTracksFieldLen"
        status: pass
    human_judgment: false
  - id: D3
    description: "DtDbfReader's non-exhaustive 'N' type-inference fall-through (count==0 field whose first record contains a '.') is pinned as a crash, with the exact exception type (ArgumentException) determined empirically rather than assumed."
    verification:
      - kind: unit
        ref: "DbfToolsTests/KnownDefectsTests.cs#Pin3_DtDbfReader_NonExhaustiveNInference_ThrowsWhenFirstRecordContainsUnexpectedDot"
        status: pass
    human_judgment: false
  - id: D4
    description: "A MAPPED property whose column carries an unsupported type byte ('M' Memo) still consumes zero bytes and misaligns the following field -- pinned explicitly as the residue Defect B's plan-08 fix will NOT cover."
    verification:
      - kind: unit
        ref: "DbfToolsTests/KnownDefectsTests.cs#Pin4_MappedPropertyWithUnsupportedTypeByte_ConsumesZeroBytes_MisalignsSubsequentField"
        status: pass
    human_judgment: false
  - id: D5
    description: "The KnownDefects test category exists and the whole non-Integration harness (33 tests: 27 pre-existing + 6 new) is GREEN -- D-01, D-05 step 2 complete."
    verification:
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj --filter \"TestCategory!=Integration\" (33 passed, 0 failed)"
        status: pass
    human_judgment: false

duration: 6min
completed: 2026-07-13
status: complete
---

# Phase 1 Plan 7: Known Defects Characterization Summary

**Four defects in DbfTools/DbfReader.cs and DtDbfReader.cs pinned by passing tests that assert the parser's CURRENT wrong behavior -- Defect A ('T' zero-byte read), Defect B (unmapped-column cursor desync), and two harness-discovered pins (DtDbfReader 'N'-inference crash, mapped-unsupported-type zero-byte read) -- under a new standing `KnownDefects` test category, so plan 08 can fix the parser with a verifiable net underneath it.**

## Performance

- **Duration:** 6 min
- **Started:** 2026-07-13T14:31:50-04:00 (first commit)
- **Completed:** 2026-07-13T14:33:55-04:00 (last commit)
- **Tasks:** 3
- **Files modified:** 1 (created)

## Accomplishments
- Created `DbfToolsTests/KnownDefectsTests.cs` with the `[TestCategory("KnownDefects")]` marker -- the first use of this category in the codebase and the standing home for any further defect the harness surfaces (D-02)
- Pinned Defect A: a 'T' (timestamp) field is never assigned (`DateTime.MinValue`) because `DbfReader.cs`'s switch has no 'T' case, and the field immediately after it (`CODE`) reads the timestamp's own raw bytes (`"??%\0"`, an empirically-derived exact string) instead of its written value -- contrasted against the DataTable path, which decodes the SAME bytes correctly via `DtDbfReader.cs`'s existing 'T' handling
- Pinned Defect B across two fixtures: an equal-length unmapped column (`ORPHAN` 6 bytes) causes the next field (`OMEGA`) to read `ORPHAN`'s value entirely; a different-length unmapped column (`ORPHAN` 3 bytes) causes `OMEGA` to read a byte-for-byte mix (`"OOOWWW"`), proving the desync magnitude tracks the skipped column's `fieldLen` exactly
- Pinned two additional defects discovered while building this harness (plan 05's flagged findings plus new ones surfaced during this plan): `DtDbfReader`'s non-exhaustive 'N' type inference throws `ArgumentException` when a count==0 field's first record unexpectedly contains a `.` (empirically confirmed -- RESEARCH.md had flagged the exact type as unverified between `DuplicateNameException` and `ArgumentException`); and a mapped property whose column carries an unsupported type byte ('M' Memo) still consumes zero bytes, which is NOT covered by plan 08's forthcoming Defect B fix
- All 6 new tests pass on the first run against every hand-derived expected value (ASCII byte decoding for Defect A's misaligned string, and the ArgumentException prediction for Pin 3) -- confirmed empirically via `dotnet test`, not assumed
- Full non-Integration suite: 33/33 passing (27 pre-existing + 6 new) -- the harness lands GREEN (D-01)
- No production source file under `DbfTools/` was modified -- this plan is characterization-only, per D-05's build order (harness -> pin buggy behavior -> plan 08 fixes -> re-assert correct values)

## Task Commits

Each task was committed atomically:

1. **Task 1: Pin Defect A -- a 'T' field consumes zero bytes and misaligns everything after it** - `0355b01` (test)
2. **Task 2: Pin Defect B -- an unmapped column desyncs the record cursor** - `de69105` (test)
3. **Task 3: Pin the two defects the harness surfaced during construction** - `b8caa98` (test)

**Plan metadata:** pending (docs: complete plan)

## Files Created/Modified
- `DbfToolsTests/KnownDefectsTests.cs` - `KnownDefectsTests` class with `[TestCategory("KnownDefects")]`, 4 file-local fixture POCOs, 6 test methods pinning Defect A, Defect B (2 variants), and Pins 3-4

## Decisions Made
- Defect A's fixture includes a third field (`QTY`, 'N') beyond the 'T'->'C' misalignment pair purely to demonstrate the cascade continues, per the plan's "at least one more field" instruction, but its exact misaligned numeric value is not pinned (only `CODE`'s is, which is what the plan requires precisely).
- Defect B's two fixtures deliberately vary ONLY the unmapped column's length (6 vs 3) while holding `ALPHA`/`OMEGA` fixed at 6 bytes each, isolating `fieldLen` as the sole variable driving the desync magnitude.
- Pin 3's fixture injects a raw string `"1.23"` directly as a `WithRecord` value (bypassing `DbfFileBuilder`'s numeric formatter, which would never emit a `.` for a `count==0` field) -- the only way to construct the fall-through condition without adding a new builder method.
- Pin 4's Memo field is built via the builder's normal 'C' encoder for fully deterministic ASCII bytes, then only the `FieldDescriptor`'s type byte is patched to `'M'` post-`Build()` (offset 75 = header 32 + one preceding 32-byte descriptor + 11-byte name-field offset within the descriptor) -- the same post-`Build()` byte-patch technique `EdgeCaseTests.cs` already established for its invalid-date fixture.
- Determined the Pin 3 exception type empirically rather than trusting RESEARCH.md's flagged-as-unverified prediction: `dotnet test` confirms `System.ArgumentException` ("Column '...' already belongs to this DataTable."), not `DuplicateNameException`.

## Deviations from Plan

None - plan executed exactly as written. All acceptance criteria (four defects pinned, `[TestCategory("KnownDefects")]` on every method, `Assert.AreEqual` exact pins rather than `AreNotEqual` for the required assertions, `Assert.ThrowsExactly<T>` usage with no `ExpectedException`/`Assert.ThrowsException`, the empirically-determined exception type, the fieldLen-magnitude second Defect B case, and both non-Integration and KnownDefects-filtered test runs exiting 0) were verified before each commit.

## Consumer-Visible Behavior Change (Phase 7 / DOCS-02)

Fixing Defect B in plan 08 changes what `ReadDbf<T>()` returns for any real Aloha table containing a column that Crossbow's model class does not declare. **Crossbow is silently reading MISALIGNED GARBAGE in that case today** (every field after the first unmapped column is shifted by that column's `fieldLen`). Plan 08's fix is strictly correct, but it is a live behavior change for any Crossbow model class that omits a column present in the real DBF schema -- this must be called out in Phase 7's migration notes.

## Issues Encountered
None. All hand-derived expected values (the Julian-day byte encoding for Defect A's misaligned ASCII string, and the ArgumentException prediction for Pin 3) matched the actual `dotnet test` output on the first run, requiring no fixture rework.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- `KnownDefectsTests.cs` gives plan 08 a concrete, exact-value regression oracle for both defects it is about to fix: Defect A's and Defect B's pinned tests are EXPECTED to go red once the fixes land (that red is the success signal), while Pin 3 and Pin 4 are expected to stay green (deferred to Phase 2, not touched by plan 08).
- The consumer-visible behavior change from fixing Defect B is now documented and ready to carry forward into Phase 7's DOCS-02 migration notes.
- No blockers.

---
*Phase: 01-characterization-test-harness*
*Completed: 2026-07-13*

## Self-Check: PASSED

Created file verified present on disk (`DbfToolsTests/KnownDefectsTests.cs`); all 3 task commit hashes (`0355b01`, `de69105`, `b8caa98`) verified present in git log.
