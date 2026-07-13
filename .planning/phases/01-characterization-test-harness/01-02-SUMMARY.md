---
phase: 01-characterization-test-harness
plan: 02
subsystem: testing
tags: [mstest, dbf, test-fixtures, characterization-testing]

# Dependency graph
requires:
  - phase: 01-characterization-test-harness (plan 01)
    provides: DbfFileBuilder, KnownGoodBytes, sample.dbf CopyToOutputDirectory verified working
provides:
  - Sample fixture model with the untestable Memo (`'M'`-type) property removed
  - DbfToolTests.TestReadDbf resolved via AppContext.BaseDirectory, no absolute `d:\` path
  - By-value characterization assertions on sample.dbf (record count, CUST_NO, NAME, CITY, FRST_CNTCT)
affects: [01-03, 01-04, 01-05, 01-06, 01-07, 01-08]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Assembly-relative fixture resolution via AppContext.BaseDirectory + explicit File.Exists guard, so a broken copy-to-output fails loudly instead of masquerading as a zero-record assertion failure."
    - "By-value characterization assertion (exact field values from a real run) replaces smoke-only IsNotNull/Count>0 checks."

key-files:
  created: []
  modified:
    - DbfToolsTests/sample.cs
    - DbfToolsTests/DbfToolTests.cs

key-decisions:
  - "Removed Sample.ASD (typed `object`) entirely rather than pinning it as always-null or adding an 'M' case - per the user's locked resolution in 01-RESEARCH.md Open Question #1, Option 2. Sample is a test fixture, not a production contract, and the Memo pointer is untestable without a .DBT file this project will never have."
  - "Pinned sample.dbf's actual record count as 48, not the header's numRecords=50 - 2 records are delete-flagged and skipped by the parser. Verified empirically by running the test with a deliberate failure to print actual values, not assumed."
  - "Confirmed sample.dbf's data (\"Kauai Dive Shoppe\", Kapaa Kauai) is the well-known public-domain dBASE/FoxPro tutorial demo dataset, not real Aloha POS PII, before hardcoding it as an expected literal (TEST-11 PII check)."

patterns-established:
  - "Pattern: temporarily assert Assert.Fail($\"...\") with interpolated actual values to discover real fixture data before writing permanent by-value assertions, then replace with the real assertions - avoids inventing expected values."

requirements-completed: [TEST-08]

coverage:
  - id: D1
    description: "Sample.ASD (untestable Memo-typed property) removed from the test fixture model, with a class-level comment documenting why (DBF Memo 'M' fields have no switch-case handling in either reader, and no .DBT companion file exists or ever will)."
    requirement: "TEST-08"
    verification:
      - kind: unit
        ref: "dotnet build DbfToolsTests/DbfToolsTests.csproj -v:m (exit 0) + grep -c 'public object' DbfToolsTests/sample.cs == 0"
        status: pass
    human_judgment: false
  - id: D2
    description: "DbfToolTests.TestReadDbf resolves sample.dbf via AppContext.BaseDirectory instead of a hardcoded d:\\sample.dbf path, with an explicit File.Exists guard, and asserts by value (exact count=48, CUST_NO, NAME, CITY, FRST_CNTCT of the first record) instead of IsNotNull/Count>0."
    requirement: "TEST-08"
    verification:
      - kind: unit
        ref: "DbfToolsTests/DbfToolTests.cs#TestReadDbf"
        status: pass
    human_judgment: false

duration: 8min
completed: 2026-07-13
status: complete
---

# Phase 1 Plan 2: Kill the Hardcoded Path and the Untestable Memo Property Summary

**Replaced `d:\sample.dbf` and an untestable `object`-typed Memo property with an assembly-relative, by-value characterization test that pins exact field values (CUST_NO, NAME, CITY, FRST_CNTCT) and the true 48-record count.**

## Performance

- **Duration:** 8 min
- **Started:** 2026-07-13T17:38:20Z (first commit)
- **Completed:** 2026-07-13T17:46:14Z (second commit)
- **Tasks:** 2
- **Files modified:** 2

## Accomplishments
- Deleted `Sample.ASD` (`public object`) - hex research established its DBF field type is `'M'` (Memo block pointer), a type neither `DbfReader.cs` nor `DtDbfReader.cs` has a switch case (or default arm) for, so `property.SetValue` was never reachable for it regardless of declared CLR type. Added a class-level comment recording the finding and why the property is intentionally absent.
- Replaced the hardcoded `@"d:\sample.dbf"` in `DbfToolTests.TestReadDbf` with `Path.Combine(AppContext.BaseDirectory, "sample.dbf")`, plus an explicit `Assert.IsTrue(File.Exists(...))` guard with a descriptive message, so a broken `CopyToOutputDirectory` fails clearly rather than as a confusing zero-record assertion.
- Upgraded the test's assertions from a smoke check (`IsNotNull`/`Count > 0`) to by-value assertions: discovered empirically (by running the test with a deliberate `Assert.Fail` printing actual values) that `sample.dbf` yields exactly **48** records (2 of the header's 50 are delete-flagged and skipped), and pinned the first record's `CUST_NO` (1221), `NAME` ("Kauai Dive Shoppe"), `CITY` ("Kapaa Kauai"), and `FRST_CNTCT` (1990-04-03).
- PII check performed before hardcoding any literal: confirmed the fixture's content ("Kauai Dive Shoppe", a Hawaiian dive shop) is the well-known public-domain dBASE/FoxPro tutorial demo dataset used since the 1990s, not real Aloha POS customer data.

## Task Commits

Each task was committed atomically:

1. **Task 1: Remove the Memo-column property from the Sample fixture model (D-10)** - `5616b02` (fix)
2. **Task 2: Resolve sample.dbf relative to the test assembly and assert it by value** - `1b0386e` (test)

**Plan metadata:** pending (docs: complete plan)

## Files Created/Modified
- `DbfToolsTests/sample.cs` - `Sample` reduced to nine properties (removed `ASD`); class-level comment documents the Memo-field finding
- `DbfToolsTests/DbfToolTests.cs` - `TestReadDbf` resolves `sample.dbf` via `AppContext.BaseDirectory` with a `File.Exists` guard, and asserts by value (count + four first-record fields)

## Decisions Made
- Removed `Sample.ASD` entirely (Option 2 of 01-RESEARCH.md's Open Question #1, the user's locked decision) rather than pinning it as always-null (Option 1) or adding a raw `'M'`-pointer read (Option 3, explicitly rejected as a new parsing feature).
- Pinned the record count as 48 (not the header's `numRecords = 50`) after empirically confirming 2 records are delete-flagged - did not assume the header value was the parser's output.
- Confirmed via content inspection that `sample.dbf`'s data is public-domain tutorial demo data before hardcoding any literal, per the TEST-11/PII gate in the plan's threat model.

## Deviations from Plan

None - plan executed exactly as written. Both tasks' acceptance criteria (grep checks, build, and `dotnet test` runs) were verified before each commit.

## Issues Encountered
None. A `d:\sample.dbf` file happens to exist on this execution machine, but the new test no longer reads from it at all (it resolves via `AppContext.BaseDirectory`), so the fix is structurally correct regardless of this machine's incidental file layout.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- `Sample` and `DbfToolTests.cs` are now clean building blocks: plans 03-08 can reference the nine-property `Sample` model and the `AppContext.BaseDirectory` resolution pattern for any additional fixtures against the real committed `sample.dbf`.
- Full suite (`dotnet test --filter "TestCategory!=Integration"`) passes: 4/4 tests (the 3 from plan 01 plus this plan's updated `TestReadDbf`).
- No blockers.

---
*Phase: 01-characterization-test-harness*
*Completed: 2026-07-13*

## Self-Check: PASSED

Verified `DbfToolsTests/sample.cs` and `DbfToolsTests/DbfToolTests.cs` exist and contain the expected changes; verified commit hashes `5616b02` and `1b0386e` are present in `git log --oneline --all`.
