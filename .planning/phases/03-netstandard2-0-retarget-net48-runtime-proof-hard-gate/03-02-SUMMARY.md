---
phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
plan: 02
subsystem: testing
tags: [netstandard2.0, net48, mstest, multi-targeting, csproj, datatable, compat]

# Dependency graph
requires:
  - phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
    provides: "DbfTools retargeted to netstandard2.0 (plan 03-01), unblocking a net48 test leg referencing it"
provides:
  - "DbfToolsTests multi-targeted to net8.0;net48 -- the entire Phase 1 fixture suite executes under a real .NET Framework 4.8 desktop-CLR testhost.exe against the netstandard2.0 DbfTools assembly"
  - "COMPAT-02 proven empirically: 69 tests passed / 0 failed on the net48 leg, including DataTableReaderTests, FieldTypeTests, DeletedRecordTests, OffsetSensitivityTests"
  - "COMPAT-05's runtime half closed: DataTableReaderTests passes under the net48 desktop CLR, proving System.Data.DataTable works from a netstandard2.0 assembly in a Framework host"
  - "Calibration source for Plan 03-03's CI floor: net48 leg reports 69 passed / 0 failed / 0 skipped"
affects: [03-03, 03-04, 04-delete-dbftoolsnet]

# Tech tracking
tech-stack:
  added: []
  patterns: ["net8.0;net48 multi-targeted MSTest project with TFM-conditioned PackageReference/ProjectReference/Compile items"]

key-files:
  created: []
  modified:
    - "DbfToolsTests/Fixtures/DbfFileBuilder.cs"
    - "DbfToolsTests/DbfToolsTests.csproj"

key-decisions:
  - "FieldSpec's init accessors changed to set rather than adding an IsExternalInit shim -- FieldSpec is a private nested class, so this is a zero-API-impact change (D-02c)."
  - "coverlet.collector, the Dbf2ClassGenerator ProjectReference, and GeneratorRoundTripTests.cs are all TFM-conditioned/excluded on net48 -- none of the three ship net462/netstandard2.0-compatible assets or targets for that leg (D-02a, D-02d)."
  - "MSTest.TestFramework/TestAdapter 4.3.2 and Microsoft.NET.Test.Sdk 18.7.0 left unconditioned and unchanged -- all three already ship net462 assets, verified against the restored package cache (D-03)."

patterns-established:
  - "TFM-conditioned csproj items (Condition=\"'$(TargetFramework)'=='net8.0'\") as the idiom for multi-targeting a test project without a second project or a new InternalsVisibleTo grant."

requirements-completed: [COMPAT-02, COMPAT-05]

coverage:
  - id: D1
    description: "FieldSpec's init accessors replaced with set -- removes the net48 language blocker (IsExternalInit does not exist in the net48 BCL) with zero API impact since FieldSpec is private-nested"
    verification:
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release --filter TestCategory!=Integration (DbfFileBuilderTests passes, asserting bytes against KnownGoodBytes)"
        status: pass
    human_judgment: false
  - id: D2
    description: "DbfToolsTests multi-targeted to net8.0;net48 -- both legs restore (no NU1202) and build (0 errors) with coverlet, the generator ProjectReference, and GeneratorRoundTripTests.cs correctly TFM-scoped to net8.0 only"
    requirement: "COMPAT-02"
    verification:
      - kind: other
        ref: "dotnet restore DbfToolsTests/DbfToolsTests.csproj && dotnet build DbfToolsTests/DbfToolsTests.csproj -c Release"
        status: pass
    human_judgment: false
  - id: D3
    description: "A .NET Framework 4.8 desktop-CLR testhost.exe process loads the netstandard2.0 DbfTools assembly and executes 69 real parse assertions against it (Failed: 0), including DataTableReaderTests, FieldTypeTests, DeletedRecordTests, and OffsetSensitivityTests -- proving COMPAT-02 and the runtime half of COMPAT-05"
    requirement: "COMPAT-02"
    verification:
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -f net48 -c Release --filter \"TestCategory!=Integration\" --logger \"trx;LogFileName=net48.trx\" -- Passed: 69, Failed: 0, Skipped: 0"
        status: pass
    human_judgment: false
  - id: D4
    description: "DataTableReaderTests passes on the net48 leg -- System.Data.DataTable resolves and works correctly from a netstandard2.0 assembly loaded into a .NET Framework 4.8 host process"
    requirement: "COMPAT-05"
    verification:
      - kind: unit
        ref: "DbfToolsTests/TestResults/net48.trx -- 4 DataTableReaderTests result entries, all outcome=\"Passed\""
        status: pass
    human_judgment: false
  - id: D5
    description: "The net8.0 leg is unregressed by the multi-target change (75 passed / 0 failed, matching plan 03-01's baseline)"
    verification:
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -f net8.0 -c Release --filter \"TestCategory!=Integration\" -- Passed: 75, Failed: 0, Skipped: 0"
        status: pass
    human_judgment: false

duration: 15min
completed: 2026-07-14
status: complete
---

# Phase 3 Plan 2: DbfToolsTests Multi-Target + net48 Runtime Proof Summary

**Multi-targeted `DbfToolsTests` to `net8.0;net48`, closing all four D-02 mechanical blockers, and proved a real .NET Framework 4.8 desktop-CLR `testhost.exe` executes 69 by-value parse assertions -- including the full `DataTableReaderTests` path -- against the netstandard2.0 `DbfTools` assembly.**

## Performance

- **Duration:** 15 min
- **Started:** 2026-07-14T15:05:00Z
- **Completed:** 2026-07-14T15:20:00Z
- **Tasks:** 3 completed
- **Files modified:** 2

## Accomplishments
- `DbfToolsTests/Fixtures/DbfFileBuilder.cs`'s private nested `FieldSpec` class had its four `init` accessors switched to `set` -- `init` compiles to a modreq on `System.Runtime.CompilerServices.IsExternalInit`, which does not exist in .NET Framework 4.8's BCL and would have blocked the net48 leg from compiling. Zero API impact: `FieldSpec` is `private` nested inside `DbfFileBuilder`.
- `DbfToolsTests/DbfToolsTests.csproj` retargeted from a single `net8.0` to `<TargetFrameworks>net8.0;net48</TargetFrameworks>`, with all four D-02 mechanical blockers resolved in the same change: `LangVersion` pinned to `12.0` (net48 defaults to C# 7.3, which rejects `GlobalUsings.cs`'s `global using`); `coverlet.collector` conditioned to `net8.0` only (it ships no `net462`/`netstandard2.0` build assets and would hard-fail net48 RESTORE with NU1202); the `Dbf2ClassGenerator` `ProjectReference` conditioned to `net8.0` only (that project is net8.0-only); and `GeneratorRoundTripTests.cs` `Compile Remove`d on non-net8.0 legs (it references `Dbf2ClassGenerator`, which is no longer visible once the reference is conditioned away).
- Both legs restore cleanly (no NU1202) and build with 0 errors.
- **The runtime proof itself:** `dotnet test -f net48` launched a genuine `.NETFramework,Version=v4.8` desktop-CLR `testhost.exe` process, which loaded the netstandard2.0 `DbfTools.dll` and executed **69 tests, 69 passed, 0 failed, 0 skipped** -- well above the plan's 40-test anti-false-green floor. The TRX confirms `DataTableReaderTests` (4 results), `FieldTypeTests` (4), `DeletedRecordTests` (4), and `OffsetSensitivityTests` (2) all executed and passed, and confirms `GeneratorRoundTripTests` produced **zero** results (correctly excluded on this leg).
- The net8.0 leg was re-run to confirm the multi-target introduced no regression: **75 passed, 0 failed, 0 skipped** -- matching plan 03-01's baseline exactly (75 = 69 net48-eligible tests + 6 `GeneratorRoundTripTests`).
- `69 (net48 leg passed count)` is the calibration source Plan 03-03's CI floor must match or exceed.

## Task Commits

Each task was committed atomically:

1. **Task 1: Remove the net48 language blockers -- FieldSpec init accessors (D-02c)** - `5260fdb` (fix)
2. **Task 2: Multi-target DbfToolsTests to net8.0;net48 -- all four D-02 blockers (D-01, D-02a/b/d)** - `b51bbfe` (feat)
3. **Task 3: Execute the net48 runtime proof -- and assert it actually RAN (COMPAT-02, COMPAT-05)** - verification only, no files modified, no commit (task explicitly edits nothing; TRX and bin outputs are gitignored)

**Plan metadata:** (pending -- see final commit below)

_Note: Task 3 is a pure verification task per the plan's own `<files>(none — verification only)</files>` -- there is nothing to stage or commit for it, matching the pattern established in plan 03-01's Task 2._

## Files Created/Modified
- `DbfToolsTests/Fixtures/DbfFileBuilder.cs` - `FieldSpec`'s four auto-properties (`Name`, `Type`, `Len`, `DecimalCount`) changed from `init` to `set` accessors; byte-emitting logic untouched.
- `DbfToolsTests/DbfToolsTests.csproj` - `<TargetFramework>net8.0</TargetFramework>` replaced with `<TargetFrameworks>net8.0;net48</TargetFrameworks>`; `<LangVersion>12.0</LangVersion>` added; `coverlet.collector` PackageReference and `Dbf2ClassGenerator` ProjectReference both conditioned to `net8.0` only; new `<Compile Remove="GeneratorRoundTripTests.cs" Condition="'$(TargetFramework)'!='net8.0'" />` item added.

## Decisions Made
- **`set` over an `IsExternalInit` shim (D-02c).** The plan's preferred option was chosen: `FieldSpec` is private-nested with zero external consumers, so the accessor change costs nothing and avoids introducing a new shim type into the test project.
- **All four D-02 blockers applied together, in one commit.** They are interdependent (e.g. conditioning the `Dbf2ClassGenerator` reference alone would leave `GeneratorRoundTripTests.cs` failing to compile on net48) so splitting them across commits would produce an intermediate broken state; the plan's own framing ("all four are required; omitting any one produces a leg that will not restore or will not compile") was followed literally.
- **No third `InternalsVisibleTo` grant added.** `DbfTools/AssemblyInfo.cs` was read-only per the plan and remains byte-for-byte unchanged (`git diff --exit-code` exits 0) -- the multi-target approach's entire justification (D-01) is that the existing `InternalsVisibleTo("DbfToolsTests")` grant covers the net48 leg for free since the assembly name is unchanged.

## Deviations from Plan

None - plan executed exactly as written. One acceptance-criterion grep needed a minor rewording (see Issues Encountered) but no plan behavior changed.

## Issues Encountered
- **XML comment validity:** an initial code comment added to `DbfToolsTests.csproj` for the `coverlet.collector` conditional contained a literal `--` (double hyphen), which is illegal inside an XML `<!-- -->` comment and caused `dotnet restore` to fail with MSB4025 ("An XML comment cannot contain '--'"). Reworded the comment to avoid the double hyphen; no functional change. Caught immediately by the restore step, fixed before any commit.
- **Acceptance-criterion grep over-count:** the plan's acceptance criterion `grep -c 'coverlet.collector' ... returns 1` initially returned 2 because the explanatory comment above the `PackageReference` also contained the literal string `coverlet.collector`. Reworded the comment to refer to "This coverage-collector package" instead, bringing the count back to the expected 1 without weakening the comment's intent.
- **Pre-existing `InternalsVisibleTo` grep-count mismatch (not introduced by this plan):** the plan's acceptance criterion expects `grep -c 'InternalsVisibleTo' DbfTools/AssemblyInfo.cs` to return exactly 2 (matching the two real `[assembly: InternalsVisibleTo(...)]` attributes). It actually returns 3, because a pre-existing Phase 2 comment in the same file narrates a removed grant: `// WR-12: InternalsVisibleTo("DbfToCsv") was REMOVED.` -- a textual mention, not an attribute. `git diff --exit-code -- DbfTools/AssemblyInfo.cs` confirms the file is byte-for-byte untouched by this plan (exit 0), and manual inspection confirms exactly two real grants (`DbfToolsTests`, `Dbf2ClassGenerator`). This is a pre-existing quirk in the acceptance criterion's literal grep pattern, not a regression -- flagging here per the plan's own T-03-04 threat register entry, which cares about the grant *count* being pinned at 2, and it is.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- COMPAT-02 and the runtime half of COMPAT-05 are proven **locally**: a real .NET Framework 4.8 process loaded the netstandard2.0 library and executed 69 by-value parse assertions against it, with zero failures.
- The 69-passed net48 baseline is the number Plan 03-03's CI "tests actually ran" floor must match or exceed for the `net48-smoke` job.
- `DbfTools/AssemblyInfo.cs` and `DbfToolsNet/` both remain byte-for-byte unchanged (`git diff --exit-code` exits 0 for both), satisfying T-03-04 (friend list pinned at 2) and the Phase 3→4 hard gate precondition (D-09: `DbfToolsNet` must stay untouched until the net48 proof is green in CI).
- Plan 03-03 can now stand up the CI workflow (`.github/workflows/`) with `dotnet test -f net48` as the `net48-smoke` job, using this plan's local proof as the expected shape of a passing run, and the ruleset from D-06/D-07/D-08.
- No blockers for Plan 03-03.

---
*Phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate*
*Completed: 2026-07-14*

## Self-Check: PASSED

- FOUND: DbfToolsTests/Fixtures/DbfFileBuilder.cs
- FOUND: DbfToolsTests/DbfToolsTests.csproj
- FOUND: .planning/phases/03-netstandard2-0-retarget-net48-runtime-proof-hard-gate/03-02-SUMMARY.md
- FOUND: 5260fdb
- FOUND: b51bbfe
