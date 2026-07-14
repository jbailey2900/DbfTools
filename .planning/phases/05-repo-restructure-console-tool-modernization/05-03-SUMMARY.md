---
phase: 05-repo-restructure-console-tool-modernization
plan: 03
subsystem: infra
tags: [msbuild, dotnet-tfm, ci, github-actions, console-tools]

# Dependency graph
requires:
  - phase: 05-repo-restructure-console-tool-modernization
    plan: 02
    provides: Directory.Build.props (default-deny IsPackable, hoisted shared props), Directory.Packages.props (CPM active for all 6 packages), GREEN pack guard (1 nupkg named DbfTools.*)
provides:
  - Dbf2ClassGenerator.csproj on net10.0 (was net8.0)
  - DbfToolsTests.csproj modern leg on net10.0;net48 (was net8.0;net48), all three TFM-conditioned literals (coverlet.collector, Dbf2ClassGenerator ProjectReference, GeneratorRoundTripTests.cs Compile Remove) moved in lockstep
  - CI `test` job running on net10.0 (portability canary renamed, TRX filename net10.trx, FLOOR=70 unchanged)
  - CLAUDE.md TFM facts corrected to match the repo (no net8.0 references remain in build-config-facing prose)
affects: [05-04-dbftocsv-publish-cleanup, 05-05-exe-smoke-tests, 06-packaging-release]

# Tech tracking
tech-stack:
  added: []
  patterns: [TFM-conditioned PackageReference/ProjectReference/Compile-Remove literal ripple kept in lockstep across all sites in one commit]

key-files:
  created: []
  modified: [Dbf2ClassGenerator/Dbf2ClassGenerator.csproj, DbfToolsTests/DbfToolsTests.csproj, .github/workflows/ci.yml, .claude/CLAUDE.md]

key-decisions:
  - "Removed the now-unused 8.0.x entry from setup-dotnet's dotnet-version list in BOTH jobs (test and net48-smoke) -- empirically confirmed nothing in the solution targets net8.0 after Task 1 (Dbf2ClassGenerator/DbfToolsTests modern leg both moved to net10.0; DbfToCsv was already net10.0; DbfTools is netstandard2.0). The plan explicitly allowed leaving it in place 'if in doubt' -- there was no doubt, so it was removed rather than left as harmless-but-stale config."
  - "Reworded the coverlet.collector NU1202 explanatory comment from a stale 'net8.0/net9.0/net10.0' TFM enumeration to a TFM-agnostic 'modern .NET TFMs (e.g. net10.0)' phrasing, since the project no longer targets net8.0 and the exact set of TFMs the package ships assets for is not the point being documented -- the point is 'not net462/netstandard2.0'."
  - "Left DbfFormatException.cs's doc-comment mention of 'verified empirically on net8.0 and net10.0' untouched -- it records a past empirical fact (InvalidDataException.IsSealed check), not a current build-config claim, and the file is outside this plan's files_modified scope."

requirements-completed: [TOOLS-01]

coverage:
  - id: D1
    description: "Dbf2ClassGenerator.csproj targets net10.0; DbfToolsTests.csproj TargetFrameworks is net10.0;net48 with exactly 3 net10.0-conditioned literals (coverlet.collector, Dbf2ClassGenerator ProjectReference, GeneratorRoundTripTests.cs Compile Remove); zero net8.0 literals remain in either file"
    requirement: "TOOLS-01"
    verification:
      - kind: other
        ref: "git grep -c 'net8.0' -- Dbf2ClassGenerator/Dbf2ClassGenerator.csproj DbfToolsTests/DbfToolsTests.csproj returned no match (exit 1); dotnet restore DbfTools.sln --force restored all 4 projects with no NU1201; dotnet build DbfTools.sln -c Release succeeded 0 errors"
        status: pass
      - kind: other
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release --no-build -f net10.0 --filter TestCategory!=Integration: 75 passed, 0 failed, 0 skipped (floor 70) -- proves GeneratorRoundTripTests still compiles/runs on the new leg and coverlet.collector 10.0.1 restores/collects on net10.0"
        status: pass
      - kind: other
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release --no-build -f net48 --filter TestCategory!=Integration: 69 passed, 0 failed (floor 65) -- net48 leg untouched"
        status: pass
      - kind: other
        ref: "grep -n ProjectReference DbfToCsv/DbfToCsv.csproj Dbf2ClassGenerator/Dbf2ClassGenerator.csproj confirmed both still reference ..\\DbfTools\\DbfTools.csproj; git grep -c 'PackageReference Include=\"DbfTools\"' -- '*.csproj' returned no match -- REPO-03 not regressed"
        status: pass
    human_judgment: false
  - id: D2
    description: "CI test job's TFM literals (dotnet test -f, TRX filename, step names, error text, printed labels) all moved net8.0 -> net10.0; FLOOR=70 unchanged; job ids and CONS-02/REPO-04 guards untouched"
    verification:
      - kind: other
        ref: "python3 yaml.safe_load assertion script from the plan's Task 2 <verify> block: job list == ['test','net48-smoke']; 'Test (net10.0 portability canary)' present; a CONS-02 step present in test; 'Assert exactly one packable project (REPO-04)' present in net48-smoke -- printed OK"
        status: pass
      - kind: other
        ref: "grep -n net8 .github/workflows/ci.yml returned no match; git grep -c 'net8\\.0|net8\\.trx' -- .github/workflows/ci.yml returned no match"
        status: pass
    human_judgment: false
  - id: D3
    description: "CLAUDE.md's stale net8.0 TFM facts corrected (Runtime, Platform Requirements, and a previously-unenumerated Languages bullet); netstandard2.0/net48-consumable facts survive"
    verification:
      - kind: other
        ref: "grep -n -i 'net8|8\\.0' .claude/CLAUDE.md returned no match after edits; git diff --stat .claude/CLAUDE.md reported 10 changed lines (4 insertions, 6 deletions), under the 15-line threshold"
        status: pass
    human_judgment: false

duration: 6min
completed: 2026-07-14
status: complete
---

# Phase 5 Plan 3: Console Tool TFM Convergence (net8.0 -> net10.0) Summary

**Converged `Dbf2ClassGenerator` and `DbfToolsTests`' modern leg onto net10.0 (TOOLS-01), absorbing the D-08 forced ripple into all three TFM-conditioned csproj literals, the CI `test` job's TFM literals, and CLAUDE.md's stale facts — both test legs pass at their unchanged floors and no `net8.0`/`net8.trx` literal survives in any build-config file.**

## Performance

- **Duration:** ~6 min
- **Started:** 2026-07-14T19:26:45Z
- **Completed:** 2026-07-14T19:31:50Z
- **Tasks:** 3 completed
- **Files modified:** 4

## Accomplishments

- `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj`: `TargetFramework` `net8.0` -> `net10.0`. Nothing else in the file changed (its `DebugType`/`DebugSymbols` divergence from `DbfToCsv.csproj` was deliberately left alone, per the plan's explicit prohibition).
- `DbfToolsTests/DbfToolsTests.csproj`: `TargetFrameworks` `net8.0;net48` -> `net10.0;net48`, and all three `'$(TargetFramework)'` condition literals (`coverlet.collector` PackageReference, `Dbf2ClassGenerator` ProjectReference, `GeneratorRoundTripTests.cs` Compile Remove) moved from `net8.0` to `net10.0` in the same commit. The two stale explanatory XML comments (coverlet NU1202 note, ProjectReference note) were reworded so the file no longer documents a TFM it does not use.
- `.github/workflows/ci.yml`: the `test` job's `-f net8.0` -> `-f net10.0`, `LogFileName=net8.trx` -> `net10.trx`, both step names renamed (`Test (net8.0 portability canary)` -> `net10.0`; `Assert net8.0 tests actually ran...` -> `net10.0`), the TRX path/error text/printed counters label/"went missing" text inside the embedded python heredoc all moved to net10.0. `FLOOR=70` left byte-for-byte unchanged. Job ids `test`/`net48-smoke` untouched; the CONS-02 obfuscation guard and the REPO-04 pack-guard step untouched.
- Removed the now-unused `8.0.x` entry from `setup-dotnet`'s `dotnet-version` list in **both** jobs — empirically nothing in the solution targets net8.0 after Task 1, so it was not left in as "harmless but stale" (see Decisions Made).
- `.claude/CLAUDE.md`: corrected the Runtime bullet (`Dbf2ClassGenerator` net8.0 -> net10.0, `DbfToolsTests` multi-target net8.0 -> net10.0), the Platform Requirements bullet (merged the separate ".NET 10.0 SDK (for DbfToCsv)" / ".NET 8.0 SDK (for DbfTools, Dbf2ClassGenerator)" lines into one accurate ".NET 10.0 SDK (for all three projects)" line), and a Languages bullet the plan didn't explicitly enumerate but which also asserted the stale "console apps target .NET 8.0 / .NET 10.0" fact (found via the mandated post-edit grep sweep).
- Verified empirically (not assumed, per D-09): `coverlet.collector` 10.0.1 restores and collects cleanly on net10.0 — the net10.0 test leg ran 75/75 with the package's `Condition="'$(TargetFramework)'=='net10.0'"` active.

## Task Commits

1. **Task 1: Move Dbf2ClassGenerator and the test project's modern leg to net10.0** - `44576e6` (feat)
2. **Task 2: Update the CI test job's TFM literals and canary step name** - `9f56982` (feat)
3. **Task 3: Correct the stale TFM facts in CLAUDE.md** - `185c2dd` (docs)

**Plan metadata:** (this commit, `docs(05-03): complete console tool TFM convergence plan`)

## Files Created/Modified

- `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` - `TargetFramework` net8.0 -> net10.0.
- `DbfToolsTests/DbfToolsTests.csproj` - `TargetFrameworks` net8.0;net48 -> net10.0;net48; 3 TFM-conditioned literals moved; 2 explanatory comments reworded.
- `.github/workflows/ci.yml` - `test` job's TFM literals (dotnet test `-f`, TRX filename, 2 step names, error text, printed labels) moved net8.0 -> net10.0; `8.0.x` removed from `setup-dotnet` in both jobs.
- `.claude/CLAUDE.md` - Runtime, Platform Requirements, and Languages bullets corrected to state net10.0 instead of net8.0 for `Dbf2ClassGenerator` and the test project's modern leg.

## Decisions Made

- Removed the `8.0.x` `setup-dotnet` entry from both CI jobs rather than leaving it in place. The plan explicitly permitted either choice ("If in doubt, leave it") — there was no doubt: after Task 1, no project in the solution (netstandard2.0 / net10.0 / net10.0 / net10.0;net48) targets net8.0, so the SDK entry serves no build/test/restore/pack step in either job.
- Reworded the coverlet.collector NU1202 comment to say "modern .NET TFMs (e.g. net10.0)" rather than enumerate net8.0/net9.0/net10.0 — the enumeration was the stale part; the load-bearing fact ("not net462, not netstandard2.0") is preserved.
- Left `DbfTools/DbfFormatException.cs`'s doc-comment reference to "verified empirically on net8.0 and net10.0" untouched — it is historical prose about a past `InvalidDataException.IsSealed` check, not a current build-config claim, and the file is outside this plan's `files_modified` list.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Grep sweep found a fourth stale net8.0 reference in CLAUDE.md not explicitly enumerated by the plan**

- **Found during:** Task 3, the mandated post-edit `grep -n -i 'net8\|8\.0'` sweep
- **Issue:** The Languages bullet ("C# — the library targets netstandard2.0; the console apps target .NET 8.0 / .NET 10.0...") also asserted the stale fact, in addition to the two bullets the plan's `<action>` explicitly named (Runtime, Platform Requirements).
- **Fix:** Corrected the Languages bullet to "the console apps target .NET 10.0" in the same scoped `Edit` call pattern as the other two fixes.
- **Files modified:** `.claude/CLAUDE.md`
- **Commit:** `185c2dd`

None else — plan executed exactly as written otherwise.

## Issues Encountered

None. `dotnet restore DbfTools.sln` (no `--force`) initially reported "All projects are up-to-date for restore" despite the csproj TFM edits; `dotnet restore DbfTools.sln --force` was used instead to force NuGet to re-evaluate the new TargetFramework/TargetFrameworks values and confirm no NU1201 — this is a restore-caching quirk, not a defect in the plan's changes, and the subsequent `dotnet build`/`dotnet test` runs against the correctly-restored `net10.0` output confirm the restore was effective.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- TOOLS-01 is satisfied: both console tools (`DbfToCsv`, `Dbf2ClassGenerator`) now target net10.0 via `ProjectReference` to the netstandard2.0 library; the forced `DbfToolsTests` ripple is complete and both legs are green (75/75 net10.0, 69/69 net48).
- CI's `test` job and CLAUDE.md now tell the truth about the repo's TFMs; `rulesets/master.json` needed no edit (job ids unchanged).
- Plan 05-04 (`DbfToCsv`/publish-profile/`FodyWeavers.xml`/`.gitignore` cleanup) and plan 05-05 (EXE-smoke CI steps) can proceed immediately — this plan's diff is fully separable from both, and neither touches the four files this plan modified.
- No blockers.

---
*Phase: 05-repo-restructure-console-tool-modernization*
*Completed: 2026-07-14*

## Self-Check: PASSED
