---
phase: 05-repo-restructure-console-tool-modernization
plan: 01
subsystem: infra
tags: [msbuild, dotnet-pack, ci, github-actions, nuget]

# Dependency graph
requires:
  - phase: 04-consolidation-de-obfuscation
    provides: consolidated single netstandard2.0 DbfTools library, DbfToolsNet deleted, CONS-02/CONS-03 CI guards established
provides:
  - RED-first CI pack-guard step (`Assert exactly one packable project (REPO-04)`) in the net48-smoke job
  - Empirically-confirmed RED baseline (3 .nupkg + 1 .snupkg from `dotnet pack DbfTools.sln`) for plan 05-02 to turn GREEN
affects: [05-02-directory-build-props-cpm, 06-packaging-release]

# Tech tracking
tech-stack:
  added: []
  patterns: [RED-first CI guard doctrine (Phase 4), positive-control name assertion alongside a count assertion]

key-files:
  created: []
  modified: [.github/workflows/ci.yml]

key-decisions:
  - "Used the RESEARCH.md-drafted pwsh block verbatim (Get-ChildItem -Filter *.nupkg) rather than switching to an explicit .Extension -eq '.nupkg' comparison, because Task 1 empirically confirmed -Filter *.nupkg does NOT over-match the .snupkg file in this repo's actual pack output (both idioms independently returned the same 3-file set)."
  - "Placed the pack-guard step immediately after 'Build (full solution)' and before 'Test (net48 runtime proof)', per PATTERNS.md's stated flexible ordering (either position after the build satisfies D-05's lockstep requirement)."

patterns-established:
  - "Positive-control name assertion (regex-anchored on the expected package prefix) alongside a bare count check, mirroring the existing $mustRemain doctrine in the CONS-03 step."

requirements-completed: [REPO-04]

coverage:
  - id: D1
    description: "net48-smoke job contains a pack-guard step asserting exactly one .nupkg named DbfTools.* from a clean dotnet pack DbfTools.sln --no-build run"
    requirement: "REPO-04"
    verification:
      - kind: other
        ref: "Local simulation of the guard's pwsh logic against current HEAD: dotnet build DbfTools.sln -c Release --no-restore && dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard, asserted 3 .nupkg files found, exit code 1 (RED confirmed)"
        status: pass
      - kind: other
        ref: "python3 yaml.safe_load(.github/workflows/ci.yml) step-name/job-id assertion script (see plan Task 2 <verify> block)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Job ids test/net48-smoke, the CONS-02 obfuscation guard, and both TRX anti-false-green gates are unmodified"
    verification:
      - kind: other
        ref: "git grep -c 'net48-smoke:' and git grep -c '^  test:' both return 1; diff review of ci.yml confirms only one new step block inserted, no other lines touched"
        status: pass
    human_judgment: false

duration: 10min
completed: 2026-07-14
status: complete
---

# Phase 5 Plan 1: RED-First Solution-Pack Guard Summary

**Landed a CI pack-guard step in `net48-smoke` that asserts `dotnet pack DbfTools.sln` produces exactly one `.nupkg` named `DbfTools.*`, proven RED against the real, currently-broken three-package state before any fix exists.**

## Performance

- **Duration:** ~10 min
- **Started:** 2026-07-14T19:05:00Z (approx.)
- **Completed:** 2026-07-14T19:15:00Z
- **Tasks:** 2 completed
- **Files modified:** 1 (`.github/workflows/ci.yml`)

## Accomplishments
- Empirically reproduced and recorded the pre-fix baseline: `dotnet pack DbfTools.sln -c Release` produces **3** `.nupkg` files (`DbfTools.1.0.0.nupkg`, `DbfToCsv.1.0.0.nupkg`, `Dbf2ClassGenerator.1.0.0.nupkg`) plus **1** `.snupkg` (`DbfTools.1.0.0.snupkg`).
- Confirmed empirically that `Get-ChildItem -Filter *.nupkg` does NOT over-match the `.snupkg` file for this repo's actual output — both `-Filter *.nupkg` and an explicit `.Extension -eq '.nupkg'` comparison independently returned the identical 3-file set, so the RESEARCH.md-drafted idiom is safe to use as-is.
- Added the `Assert exactly one packable project (REPO-04)` step to the `net48-smoke` job in `.github/workflows/ci.yml`, placed immediately after `Build (full solution)` (uses `--no-build`, same `-c Release`).
- The step packs into a clean `artifacts/packguard` directory (already covered by `.gitignore`'s `artifacts/` entry), asserts `count == 1`, and asserts the single package's name matches `^DbfTools\.\d` — the positive control that catches a flipped `IsPackable` flag landing on the wrong project.
- Verified the RED proof locally by simulating the exact guard logic against current HEAD: `dotnet build DbfTools.sln -c Release --no-restore` then `dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard` produced 3 `.nupkg` files and the simulated guard correctly failed with exit code 1, naming all three offending packages.

## Task Commits

Task 1 (reproduce/record the RED baseline) modified no tracked files — it was a local, scratchpad-only reproduction per its own acceptance criteria ("git status --porcelain shows no new or modified tracked files after this task"), so no commit was made for it. Its findings are recorded above and were the empirical basis for Task 2.

1. **Task 2: Add the pack-guard step to the net48-smoke job (lands RED)** - `9ca1e08` (feat)

**Plan metadata:** (this commit, `docs(05-01): complete RED-first solution-pack guard plan`)

## Files Created/Modified
- `.github/workflows/ci.yml` - Added the `Assert exactly one packable project (REPO-04)` step to the `net48-smoke` job, with a preceding comment block explaining the RED-first doctrine, positive-control rationale, and clean-output-dir rationale.

## Decisions Made
- Used the RESEARCH.md/PATTERNS.md-drafted pwsh block verbatim rather than deriving new assertion code, since it was already vetted and Task 1's empirical check confirmed its `-Filter *.nupkg` enumeration idiom behaves correctly against this repo's real pack output.
- Did not touch `Directory.Build.props`, `IsPackable`, the CONS-02 guard, or either TRX gate — all explicitly prohibited by the plan (that work is 05-02).

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

None. The `dotnet pack` runs (both the Task 1 scratchpad reproduction and the Task 2 local RED simulation) surfaced only pre-existing, unrelated "missing readme" NuGet advisories and pre-existing nullable-reference warnings in `Dbf2ClassGenerator/Options/*.cs` — neither is caused by or in scope for this plan, so both were left untouched per the deviation-rules scope boundary.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- The `net48-smoke` job is now RED on this commit at the `Assert exactly one packable project (REPO-04)` step, reporting a count of 3 and naming `Dbf2ClassGenerator.1.0.0.nupkg`, `DbfToCsv.1.0.0.nupkg`, `DbfTools.1.0.0.nupkg` — exactly the state plan 05-02 must observe and then turn GREEN by landing `Directory.Build.props`'s default-deny `IsPackable` plus the `DbfTools.csproj` opt-in.
- No blockers. Plan 05-02 (Directory.Build.props / Directory.Packages.props / IsPackable) can proceed immediately.

---
*Phase: 05-repo-restructure-console-tool-modernization*
*Completed: 2026-07-14*

## Self-Check: PASSED
