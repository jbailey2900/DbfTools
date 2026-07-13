---
phase: 01-characterization-test-harness
plan: 01
subsystem: testing
tags: [mstest, dbf, binary-parsing, test-fixtures, characterization-testing]

# Dependency graph
requires: []
provides:
  - DbfFileBuilder (test-only fluent DBF byte emitter), proven against an independent oracle
  - KnownGoodBytes (hand-authored golden 66-byte DBF literal, D-03 circularity breaker)
  - DbfToolsTests.csproj on MSTest 4.3.2 / Test.Sdk 18.7.0 / coverlet 10.0.1, classic VSTest mode
  - sample.dbf copy-to-output verified working (enables TEST-08 in plan 02)
affects: [01-02, 01-03, 01-04, 01-05, 01-06, 01-07, 01-08]

# Tech tracking
tech-stack:
  added: [MSTest.TestFramework 4.3.2, MSTest.TestAdapter 4.3.2, Microsoft.NET.Test.Sdk 18.7.0, coverlet.collector 10.0.1]
  patterns:
    - "Bootstrap-circularity-breaking golden fixture: one hand-authored byte[] literal, verified by eye against struct layouts, proves a byte emitter without trusting the parser it's meant to test."
    - "Fluent test-fixture builder with escape hatches for deliberate corruption (OverrideHeaderLen/OverrideRecordLen/OverrideNumRecords), reusable by Phase 2's DbfFormatException fixtures."
    - "GUID-generated temp file paths only — never caller-supplied filenames — for test-fixture file I/O (T-01-02)."

key-files:
  created:
    - DbfToolsTests/Fixtures/KnownGoodBytes.cs
    - DbfToolsTests/Fixtures/DbfFileBuilder.cs
    - DbfToolsTests/DbfFileBuilderTests.cs
  modified:
    - DbfToolsTests/DbfToolsTests.csproj

key-decisions:
  - "MSTest.TestFramework/TestAdapter 4.3.2, Microsoft.NET.Test.Sdk 18.7.0, coverlet.collector 10.0.1 — versions pinned exactly per 01-RESEARCH.md live registry verification."
  - "Kept Microsoft.NET.Sdk project shape; no global.json; no EnableMSTestRunner/TestingPlatformDotnetTestSupport — preserves classic VSTest `dotnet test --filter` syntax for TEST-10/Phase 3 CI."
  - "DbfFileBuilder emits bytes directly with no dependency on DbfTools parsing code, satisfying the D-03 circularity rule."

patterns-established:
  - "Pattern: DbfFileBuilder.WithField/WithRecord/Build fluent chain for future field-type and defect-pinning fixtures in plans 02-08."
  - "Pattern: FlipByte(source, index, newValue) returns a mutated clone for offset-sensitivity/corruption tests (D-04), never mutating the source."

requirements-completed: [TEST-01, TEST-09]

coverage:
  - id: D1
    description: "DbfFileBuilder constructs valid DBF bytes from a caller spec (WithVersion/WithUpdateDate/WithField/WithRecord/Build), proven byte-identical to an independently hand-authored oracle it did not generate."
    requirement: "TEST-01"
    verification:
      - kind: unit
        ref: "DbfToolsTests/DbfFileBuilderTests.cs#DbfFileBuilder_MatchesKnownGoodBytes"
        status: pass
      - kind: unit
        ref: "DbfToolsTests/DbfFileBuilderTests.cs#DbfFileBuilder_EmitsExactSizedHeaderAndDescriptorSlices"
        status: pass
    human_judgment: false
  - id: D2
    description: "The three D-03a escape hatches (OverrideHeaderLen, OverrideRecordLen, OverrideNumRecords) and the FlipByte/WriteToTempFile corruption hatches exist and compile, ready for Phase 1's later plans and Phase 2's DbfFormatException fixtures."
    verification:
      - kind: unit
        ref: "DbfToolsTests/DbfFileBuilderTests.cs#FlipByte_ReturnsMutatedCloneWithoutModifyingSource"
        status: pass
    human_judgment: false
  - id: D3
    description: "DbfToolsTests.csproj upgraded to MSTest 4.3.2 / Test.Sdk 18.7.0 / coverlet 10.0.1 in classic VSTest mode (no global.json, no MTP opt-in properties), and sample.dbf verified to copy to the test output directory."
    requirement: "TEST-09"
    verification:
      - kind: unit
        ref: "dotnet build DbfToolsTests/DbfToolsTests.csproj -v:m (exit 0) + test -f DbfToolsTests/bin/Debug/net8.0/sample.dbf"
        status: pass
    human_judgment: false

duration: 8min
completed: 2026-07-13
status: complete
---

# Phase 1 Plan 1: DbfFileBuilder Bootstrap Summary

**Hand-authored 66-byte golden DBF oracle plus a fluent DbfFileBuilder byte emitter proven byte-identical against it, on a freshly upgraded MSTest 4.3.2 test project.**

## Performance

- **Duration:** 8 min
- **Started:** 2026-07-13T17:29:58Z (first commit)
- **Completed:** 2026-07-13T17:33:45Z (last commit)
- **Tasks:** 3
- **Files modified:** 4 (1 modified, 3 created)

## Accomplishments
- Upgraded `DbfToolsTests.csproj` from MSTest 2.2.10/Test.Sdk 17.5.0/coverlet 3.2.0 to MSTest 4.3.2/Test.Sdk 18.7.0/coverlet 10.0.1, empirically confirming `sample.dbf` lands next to the test DLL via `CopyToOutputDirectory` (glob inclusion alone does not copy) and that classic VSTest mode is preserved (no `global.json`, no MTP opt-in properties)
- Authored `KnownGoodBytes.MinimalDbf` — a 66-byte hand-typed `byte[]` literal (32-byte header + one 32-byte `'N'` field descriptor + `0x0D` terminator + `0x1A` EOF), independent of both the builder and `sample.dbf`, breaking the D-03 bootstrap circularity
- Built `DbfFileBuilder` — a fluent, dependency-free byte emitter supporting `WithVersion`, `WithUpdateDate`, `WithField`, `WithRecord`, the three D-03a escape hatches (`OverrideHeaderLen`/`OverrideRecordLen`/`OverrideNumRecords`), `Build`/`BuildToTempFile`/`WriteToTempFile`, `FlipByte`, and a test-helper-only `ToJulianDayNumber` inverse of `DtDbfReader.julianToDateTime`, encoding all six field types (N, C, D, F, L, T) per the parser's own read logic
- Proved the builder correct with `DbfFileBuilderTests` — byte-for-byte equality against `KnownGoodBytes`, `Marshal.SizeOf` size guards (32 bytes each for `DBFHeader`/`FieldDescriptor`), and a `FlipByte` isolation test — all 3 tests pass, plus the pre-existing `DbfToolTests.TestReadDbf` (4 total, 0 failures)

## Task Commits

Each task was committed atomically:

1. **Task 1: Upgrade the test project to MSTest 4.x and copy sample.dbf to output** - `906d8fc` (chore)
2. **Task 2: Author the golden byte[] oracle and the DbfFileBuilder byte emitter** - `ad5f06f` (feat)
3. **Task 3: Prove the builder against the golden bytes** - `07afe97` (test)

**Plan metadata:** pending (docs: complete plan)

## Files Created/Modified
- `DbfToolsTests/DbfToolsTests.csproj` - Bumped 4 PackageReference versions to MSTest 4.3.2/Test.Sdk 18.7.0/coverlet 10.0.1; added `<None Include="sample.dbf" CopyToOutputDirectory="PreserveNewest">`
- `DbfToolsTests/Fixtures/KnownGoodBytes.cs` - Hand-authored 66-byte golden DBF `byte[]` literal (the D-03 oracle)
- `DbfToolsTests/Fixtures/DbfFileBuilder.cs` - Fluent DBF byte emitter with escape hatches, independent of DbfTools parsing code
- `DbfToolsTests/DbfFileBuilderTests.cs` - 3 tests proving the builder against the oracle, size guards, and FlipByte isolation

## Decisions Made
- Pinned exact package versions from 01-RESEARCH.md's live NuGet verification (MSTest 4.3.2, Test.Sdk 18.7.0, coverlet 10.0.1) rather than re-querying the registry, since planning happened same-day.
- Chose `internal sealed class DbfFileBuilder` with an `object[]` positional-values `WithRecord` signature exactly matching the plan's required surface; per-field encoding switches on `field.Type` and dispatches to numeric/string/date/timestamp/bool encoders.
- `EncodeField`/`FormatNumeric` accept `decimal`/`double`/`float`/integral types and plain strings for numeric fields, formatting via `CultureInfo.InvariantCulture` to avoid locale-dependent decimal separators leaking into fixture bytes.

## Deviations from Plan

None - plan executed exactly as written. All acceptance criteria (exact version strings, `CopyToOutputDirectory` presence, absence of MTP opt-in properties/`global.json`, required method signatures, absence of `using DbfTools;`, `CollectionAssert.AreEqual`/`Marshal.SizeOf` usage, absence of removed MSTest v3 APIs) were verified via grep and build/test runs before each commit.

## Issues Encountered
None.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- `DbfFileBuilder` and `KnownGoodBytes` are proven and ready for plans 02-08 to build every remaining Phase 1 fixture (field-type coverage, offset-sensitivity mutation tests, deleted records, DataTable path, DbfFieldReader stats, edge cases, known defects, integration tests) without re-deriving byte-emission logic.
- `DbfToolsTests.csproj` is on MSTest 4.x; any new test asserting a thrown exception must use `Assert.ThrowsExactly<T>` (not `[ExpectedException]`/`Assert.ThrowsException`, both removed in v4).
- `sample.dbf` copy-to-output is confirmed working — plan 02's TEST-08 fix (removing the hardcoded `d:\sample.dbf` path in `DbfToolTests.cs`) can now resolve it via `AppContext.BaseDirectory` with no further csproj changes needed.
- No blockers.

---
*Phase: 01-characterization-test-harness*
*Completed: 2026-07-13*

## Self-Check: PASSED

All created files verified present on disk; all 3 task commit hashes (906d8fc, ad5f06f, 07afe97) verified present in git log.
