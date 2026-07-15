---
phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
plan: 01
subsystem: build
tags: [netstandard2.0, dotnet, csproj, targetframework, datatable, compat]

# Dependency graph
requires:
  - phase: 02-api-hardening
    provides: "LangVersion 12.0 pin in DbfTools.csproj (D-18), minimal public surface / friend list (D-12)"
provides:
  - "DbfTools library retargeted from net8.0 to netstandard2.0 (COMPAT-01)"
  - "Empirical answer to COMPAT-05: System.Data.DataTable resolves unaided from the netstandard2.0 reference pack — no explicit package reference required"
  - "Confirmation the retarget is behavior-neutral: full net8.0 test suite (75 tests) still green against the retargeted library"
affects: [03-02, 03-03, 03-04, 04-delete-dbftoolsnet]

# Tech tracking
tech-stack:
  added: []
  patterns: ["netstandard2.0 single-target library (no multi-targeting)"]

key-files:
  created: []
  modified: ["DbfTools/DbfTools.csproj"]

key-decisions:
  - "COMPAT-05 resolved empirically: DataTable resolves from the netstandard2.0 reference pack unaided; the conditional System.Data.Common PackageReference was NOT added since the unaided build succeeded with 0 errors/0 warnings."

patterns-established: []

requirements-completed: [COMPAT-01, COMPAT-05]

coverage:
  - id: D1
    description: "DbfTools.csproj retargeted to netstandard2.0, single-target, builds clean in Release (0 errors, 0 warnings)"
    requirement: "COMPAT-01"
    verification:
      - kind: other
        ref: "dotnet build DbfTools/DbfTools.csproj -c Release"
        status: pass
    human_judgment: false
  - id: D2
    description: "COMPAT-05 answered by evidence: DataTable resolves unaided from the netstandard2.0 reference pack (no System.Data.Common reference added)"
    requirement: "COMPAT-05"
    verification:
      - kind: other
        ref: "dotnet build DbfTools/DbfTools.csproj -c Release (0 Warning(s), 0 Error(s))"
        status: pass
    human_judgment: false
  - id: D3
    description: "Retarget is behavior-neutral: existing net8.0 CI-shape test suite (TestCategory!=Integration) passes by value against the retargeted library, 75 tests passed / 0 failed"
    verification:
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release --filter \"TestCategory!=Integration\""
        status: pass
    human_judgment: false

duration: 5min
completed: 2026-07-14
status: complete
---

# Phase 3 Plan 1: netstandard2.0 Retarget + COMPAT-05 Resolution Summary

**Retargeted DbfTools from net8.0 to netstandard2.0 with a single-line csproj edit; empirically confirmed DataTable resolves unaided (no System.Data.Common needed), and the full 75-test net8.0 suite stays green against the retargeted library.**

## Performance

- **Duration:** 5 min
- **Started:** 2026-07-14T14:44:00Z
- **Completed:** 2026-07-14T14:49:00Z
- **Tasks:** 2 completed
- **Files modified:** 1

## Accomplishments
- `DbfTools/DbfTools.csproj`'s `<TargetFramework>` changed from `net8.0` to `netstandard2.0` — the single property change the plan specified, nothing else touched.
- COMPAT-05 answered by a real build, not assumption: `dotnet build DbfTools/DbfTools.csproj -c Release` succeeded with `0 Warning(s)` and `0 Error(s)`, proving `System.Data.DataTable` (used by `DtDbfReader`) resolves from the netstandard2.0 reference pack with no explicit `System.Data.Common` package reference. The conditional fix was NOT applied — the unaided branch is the true one.
- Confirmed the retarget changed no behavior: `dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release --filter "TestCategory!=Integration"` — the same CI-style filter established in Phase 1 (TEST-11) — reports `Passed: 75, Failed: 0, Skipped: 0` against the now-netstandard2.0 library. This 75-count is the observed value Plan 03-03's CI floor will be calibrated against.
- `DbfToolsNet/` verified byte-for-byte unchanged via `git diff --exit-code -- DbfToolsNet/` (exit 0) after both tasks.

## Task Commits

Each task was committed atomically:

1. **Task 1: Retarget DbfTools to netstandard2.0 and prove DataTable resolves (COMPAT-01, COMPAT-05)** - `49ee54b` (feat)
2. **Task 2: Prove the retarget changed no behavior — net8.0 suite still green by value** - verification only, no files modified, no commit (task explicitly edits nothing)

**Plan metadata:** (pending — see final commit below)

_Note: Task 2 is a pure verification task per the plan's own `<files>(none — verification only)</files>` — there is nothing to stage or commit for it._

## Files Created/Modified
- `DbfTools/DbfTools.csproj` - `<TargetFramework>` changed from `net8.0` to `netstandard2.0`; every other property (`LangVersion`, `Nullable`, `ImplicitUsings`, `AssemblyVersion`, `FileVersion`, `GenerateDocumentationFile`, `DebugType`, `IncludeSymbols`, `SymbolPackageFormat`) left byte-for-byte identical.

## Decisions Made
- **COMPAT-05 resolved: DataTable resolves unaided.** The build proved the netstandard2.0 reference pack alone satisfies `System.Data.DataTable` for `DtDbfReader.cs`. Per the plan's explicit instruction ("do NOT add the reference speculatively"), no `System.Data.Common` PackageReference was added — adding it would have destroyed the evidence this plan exists to produce.

## Deviations from Plan

None - plan executed exactly as written. Both tasks' acceptance criteria were met on the first attempt with no auto-fixes required.

## Issues Encountered

None. The retarget was the small, clean diff the CONTEXT.md predicted — the library was already netstandard2.0-clean (no `Span<T>`, no modern-only BCL surface per Phase 2's D-18 preparation).

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- `DbfTools` now targets `netstandard2.0`, unblocking Plan 03-02's net48 test leg (a net48 project cannot reference a net8.0-only assembly — that blocker is now removed).
- COMPAT-05's build half is closed: no `System.Data.Common` reference exists in the dependency closure, preserving Phase 2's zero-third-party-package outcome (per the threat model's T-03-01 disposition).
- The 75-passed-test baseline is the number Plan 03-03's CI "tests actually ran" floor must match or exceed.
- `DbfToolsNet/` remains untouched, satisfying the Phase 3→4 hard gate precondition (D-09): it must stay byte-for-byte identical until the net48 runtime proof is green in CI.
- No blockers for Plan 03-02.

---
*Phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate*
*Completed: 2026-07-14*

## Self-Check: PASSED

- FOUND: DbfTools/DbfTools.csproj
- FOUND: .planning/phases/03-netstandard2-0-retarget-net48-runtime-proof-hard-gate/03-01-SUMMARY.md
- FOUND: 49ee54b
