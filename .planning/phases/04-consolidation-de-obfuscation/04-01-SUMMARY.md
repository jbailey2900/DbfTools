---
phase: 04-consolidation-de-obfuscation
plan: 01
subsystem: infra
tags: [github-actions, ci-cd, git-plumbing, dotnet-sln, obfuscation-guard]

# Dependency graph
requires:
  - phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
    provides: GitHub ruleset 18937828 (active, bypass_actors=[]) pinning required checks `test`/`net48-smoke` by literal job id and integration_id 15368 — the mechanism this plan's guard steps rely on to block merge.
provides:
  - A `test`-job CI step that detects tracked `*.nrproj` files (filename check, encoding-agnostic) and a scoped content grep for DbfToolsNet/_Secure/.NET Reactor references outside .planning/.claude/*.md
  - A `net48-smoke`-job CI step asserting `dotnet sln list` neither mentions DbfToolsNet nor is missing any of the four projects that must remain
  - Recorded RED evidence (CI run 29352096247 on PR #3) proving both new steps actually detect the still-present deletion targets, not merely assert to
affects: [04-02 (the deletion plan that must turn these RED checks GREEN), 04-03 (CLAUDE.md/PROJECT.md scrub)]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Filename-glob check (git ls-files) as an encoding-agnostic complement to content grep, for binary/non-ASCII forbidden files"
    - "Absence+presence assertion pattern (dotnet sln list) guarding against a pattern-typo vacuous pass"
    - "Red-then-green CI proof: land a detection step before the thing it detects is removed, observe it fail for real, only then remove"

key-files:
  created: []
  modified:
    - .github/workflows/ci.yml

key-decisions:
  - "Implemented both new steps exactly per RESEARCH.md's pre-verified YAML (lifted verbatim, not re-derived) — both the filename+content guard in `test` and the pwsh absence+presence assertion in `net48-smoke`"
  - "Guard step content grep excludes .planning/**, .claude/**, *.md (legitimate historical prose, D-08/D-09) and .github/workflows/ci.yml itself (self-match avoidance, RESEARCH Pitfall 2) — filename check excludes nothing"
  - "sln absence+presence step placed between Setup .NET and Restore (full solution) in net48-smoke — needs no restore, cheapest fail-fast placement"
  - "Two atomic per-task commits (guard step, then sln assertion) rather than one combined commit — both satisfy Task 3's 'no deletions at HEAD' acceptance criterion equally"

patterns-established:
  - "Any future encoding-opaque forbidden-file detection in this repo should use git ls-files by filename, never rely on git grep content search alone"

requirements-completed: [CONS-02, CONS-03]

coverage:
  - id: D1
    description: "test job gains a guard step (filename check + scoped content grep) that fails while DbfTools.nrproj / DbfToolsNet/DbfToolsNet.nrproj are still tracked"
    requirement: CONS-02
    verification:
      - kind: integration
        ref: "CI run 29352096247, job `test` — failed on the FILENAME check, echoing both .nrproj paths under ::error::"
        status: pass
    human_judgment: false
  - id: D2
    description: "net48-smoke job gains an absence+presence assertion that fails while `dotnet sln list` still lists DbfToolsNet\\DbfToolsNet.csproj"
    requirement: CONS-03
    verification:
      - kind: integration
        ref: "CI run 29352096247, job `net48-smoke` — Write-Error fired: 'dotnet sln list still mentions DbfToolsNet -- consolidation incomplete.'"
        status: pass
    human_judgment: false
  - id: D3
    description: "A recorded failing CI run URL exists on the phase PR, captured while deletion targets are still present, usable as the D-06 evidence artifact for VERIFICATION.md"
    verification:
      - kind: other
        ref: "https://github.com/jbailey2900/DbfTools/actions/runs/29352096247 (PR https://github.com/jbailey2900/DbfTools/pull/3, head 2c998599839fd2cd51a3fb9fafc3d69cfefaa84b)"
        status: pass
    human_judgment: false

duration: 5min
completed: 2026-07-14
status: complete
---

# Phase 4 Plan 1: Recurrence Guard (Red Evidence) Summary

**Two new CI assertions (a filename+content guard in `test`, an absence+presence assertion in `net48-smoke`) landed and observed failing for real against the still-present `.nrproj`/`DbfToolsNet` files, capturing the D-06 red-evidence artifact before Plan 02's deletion.**

## Performance

- **Duration:** 5 min
- **Started:** 2026-07-14T16:59:31Z
- **Completed:** 2026-07-14T17:04:03Z
- **Tasks:** 3
- **Files modified:** 1 (`.github/workflows/ci.yml`)

## Accomplishments
- Added a guard step to the `test` job that independently detects tracked `*.nrproj` files by filename (encoding-agnostic — the files are UTF-16 and structurally invisible to `git grep`) and a scoped content grep for `DbfToolsNet`/`_Secure`/`.NET Reactor` references, excluding `.planning/`, `.claude/`, `*.md`, and the workflow file itself.
- Added an absence+presence assertion to the `net48-smoke` job that fails if `dotnet sln list` mentions `DbfToolsNet`, or if any of the four projects that must remain (`DbfTools`, `DbfToolsTests`, `Dbf2ClassGenerator`, `DbfToCsv`) goes missing.
- Pushed branch `gsd/phase-04-consolidation-de-obfuscation`, opened PR #3, and observed both required checks fail — verified specifically that the `test` job failed at the FILENAME check (not merely the content grep), echoing `DbfTools.nrproj` and `DbfToolsNet/DbfToolsNet.nrproj` under `::error::`, and that `net48-smoke` failed at the absence assertion via `Write-Error`.

## Task Commits

Each task was committed atomically:

1. **Task 1: Add the recurrence guard step to the `test` job** - `f4bd297` (ci)
2. **Task 2: Add the `dotnet sln list` absence+presence assertion to the `net48-smoke` job** - `2c99859` (ci)
3. **Task 3: Commit, push, open the PR, and capture the RED run as the D-06 evidence artifact** - no additional commit (push + PR + evidence capture only; the ci.yml change was already committed atomically across Tasks 1 and 2, both containing zero deletions)

**Plan metadata:** _pending (final docs commit, see below)_

## Files Created/Modified
- `.github/workflows/ci.yml` - Added `Guard against .NET Reactor / DbfToolsNet fallback recurrence (CONS-02)` step to job `test`; added `Assert DbfToolsNet is absent from the solution (CONS-03)` step to job `net48-smoke`.

## Decisions Made
- Lifted RESEARCH.md's pre-verified YAML for both steps verbatim rather than re-deriving it — RESEARCH.md's content was executed live against this repo during research and is correct.
- Split the plan's suggested single "guard-only commit" into two atomic per-task commits (one per CI step) per the executor's standard task-commit protocol. This still satisfies Task 3's acceptance criterion that the commit at `HEAD` contains no deletions (`git show --diff-filter=D --name-only HEAD` is empty at the final commit), and both commits together constitute the "guard-only" state required by D-06.

## Deviations from Plan

None - plan executed exactly as written. Both new steps match RESEARCH.md's verified code and PATTERNS.md's placement/style guidance; no files outside `.github/workflows/ci.yml` were touched; no deletions occurred.

## Issues Encountered

`python3 -c "import yaml..."` initially failed locally with `ModuleNotFoundError: No module named 'yaml'` — the acceptance-criteria verification command from the plan required PyYAML. Installed via `python3 -m pip install pyyaml` (a verification-tooling dependency, not a project dependency; nothing in the repo or its build was changed). Not logged as a Rule 1/2/3 deviation since it did not touch any task file or plan artifact — it was a one-time local environment fix required only to run the plan's own `<verify>` command.

## RED evidence (D-06)

**Failing CI run:** https://github.com/jbailey2900/DbfTools/actions/runs/29352096247
**PR:** https://github.com/jbailey2900/DbfTools/pull/3 (head commit `2c998599839fd2cd51a3fb9fafc3d69cfefaa84b`)

| Check | Job URL | Conclusion | Failing step |
|---|---|---|---|
| `test` | https://github.com/jbailey2900/DbfTools/actions/runs/29352096247/job/87150584785 | failure | `Guard against .NET Reactor / DbfToolsNet fallback recurrence (CONS-02)` — failed at the **FILENAME check** (`git ls-files -- '*.nrproj'`), echoing `DbfTools.nrproj` and `DbfToolsNet/DbfToolsNet.nrproj` under `##[error]Tracked .NET Reactor project file(s) found:`, before the content-grep branch was reached. Confirms the UTF-16-invisibility fix (RESEARCH Pitfall 1) is real: the filename check, not the content grep, is what fired. |
| `net48-smoke` | https://github.com/jbailey2900/DbfTools/actions/runs/29352096247/job/87150584773 | failure | `Assert DbfToolsNet is absent from the solution (CONS-03)` — `dotnet sln list` output (captured in the log) still lists `DbfToolsNet\DbfToolsNet.csproj`; `Write-Error: dotnet sln list still mentions DbfToolsNet -- consolidation incomplete.` fired, exit 1. |

Both required checks (`test`, `net48-smoke`) reported `FAILURE` via `gh pr checks 3 --json name,state`, confirmed at plan-completion time. `git ls-files -- '*.nrproj'` at the guard commit still returns exactly 2 files (deletion has not happened — that is Plan 02). This run is the citable evidence artifact for VERIFICATION.md.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

Plan 02 can now proceed to delete `DbfToolsNet/` (8 files), `DbfTools.nrproj`, and the `DbfTools.sln` entries via `dotnet sln remove`. Once that lands on the same PR (#3), both `test` and `net48-smoke` are expected to turn GREEN — that transition is itself further proof the guard/assertion steps added in this plan are wired correctly (they must both go from FAILURE to SUCCESS on the deletion commit, not stay red for an unrelated reason and not go green prematurely). No blockers.

---
*Phase: 04-consolidation-de-obfuscation*
*Completed: 2026-07-14*

## Self-Check: PASSED

- FOUND: `.planning/phases/04-consolidation-de-obfuscation/04-01-SUMMARY.md`
- FOUND: `.github/workflows/ci.yml`
- FOUND: commit `f4bd297`
- FOUND: commit `2c99859`
