---
phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
plan: 03
subsystem: ci
tags: [github-actions, ci, netstandard2.0, net48, solution-filter, supply-chain, anti-false-green]

# Dependency graph
requires:
  - phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
    provides: "DbfTools retargeted to netstandard2.0 (plan 03-01) and DbfToolsTests multi-targeted net8.0;net48 with 69 net48 tests passing locally (plan 03-02) -- the CI workflow proves the same thing in a clean-runner environment"
provides:
  - "The repository's FIRST CI workflow (CI-01): build+test on push to master AND pull_request to master"
  - "CI-02 satisfied: DbfTools + DbfToolsTests build/test on ubuntu-latest, scoped by a committed DbfTools.CI.slnf solution filter -- the portability canary"
  - "CI-03 satisfied: the net48 smoke test runs on windows-latest and cannot report green without executing >=40 passing tests (anti-false-green gate)"
  - "Both check contexts (test, net48-smoke) have reported success against master -- the D-07 precondition Plan 03-04's ruleset apply requires"
affects: [03-04]

# Tech tracking
tech-stack:
  added: ["GitHub Actions workflow (.github/workflows/ci.yml)", "DbfTools.CI.slnf solution filter"]
  patterns: ["SHA-pinned third-party actions with trailing version-tag comments", "TRX-parsing anti-false-green gate as a mandatory pwsh CI step", "two-job CI topology with different scopes (portability canary + real runtime gate)"]

key-files:
  created:
    - "DbfTools.CI.slnf"
    - ".github/workflows/ci.yml"
  modified: []

key-decisions:
  - "Job ids are the literal strings `test` and `net48-smoke` with no `name:` override, so the status-check context equals the job id -- matches rulesets/master.json's required_status_checks verbatim (T-03-08)."
  - "Anti-false-green floor set to 40 passed tests (D-04) -- comfortably below the local 69-passed net48 baseline from plan 03-02 and far above zero, catching a silently-emptied suite without being brittle to legitimate test count drift."
  - "actions/checkout, actions/setup-dotnet, actions/upload-artifact all pinned to full 40-char commit SHAs resolved via `gh api repos/<org>/<repo>/git/ref/tags/<tag>` at authoring time (checkout@v5, setup-dotnet@v4, upload-artifact@v4), with the tag recorded in a trailing comment (T-03-06)."
  - "No `needs:` between test and net48-smoke -- they run independently/in parallel per D-04; the `needs:` pattern is reserved for Phase 6's release job (D-08)."
  - "DbfToolsNet deliberately excluded from both CI jobs' test scope (D-09) -- the net48-smoke job's full-solution build does compile it (it needs no NuGet restore per D-10), but no test step targets it. A green badge on a parser proven to corrupt data would be actively misleading."

requirements-completed: [CI-01, CI-02, CI-03]

coverage:
  - id: D1
    description: "DbfTools.CI.slnf is a valid, committed solution filter scoped to exactly DbfTools + DbfToolsTests, excluding DbfToolsNet/Dbf2ClassGenerator/DbfToCsv"
    requirement: "CI-02"
    verification:
      - kind: other
        ref: "dotnet build DbfTools.CI.slnf -c Release -- Build succeeded, 0 errors; dotnet test DbfTools.CI.slnf -c Release -f net8.0 --filter \"TestCategory!=Integration\" -- Passed: 75, Failed: 0"
        status: pass
    human_judgment: false
  - id: D2
    description: ".github/workflows/ci.yml defines exactly two jobs (test, net48-smoke), no name: override, SHA-pinned actions, contents:read-only permissions, no cache:true, no setup-msbuild"
    requirement: "CI-01"
    verification:
      - kind: other
        ref: "grep-based acceptance criteria: runs-on counts, SHA-pin regex, floating-tag regex (0 matches), permissions counts, DbfTools.CI.slnf/-f net48/TestCategory!=Integration/net48.trx occurrence counts -- all matched plan's literal expectations; pwsh ConvertFrom-Yaml confirmed jobs.test and jobs['net48-smoke'] have only {runs-on, steps} keys (no name:)"
        status: pass
    human_judgment: false
  - id: D3
    description: "The workflow ran on master and both test and net48-smoke check contexts reported success"
    requirement: "CI-01, CI-03"
    verification:
      - kind: other
        ref: "gh run view 29343713936 --json conclusion,jobs -- conclusion=success, both jobs conclusion=success; gh api repos/jbailey2900/DbfTools/commits/master/check-runs -- lists test and net48-smoke, both conclusion=success"
        status: pass
    human_judgment: false
  - id: D4
    description: "The net48-smoke anti-false-green gate observed the real TRX counters in CI (not merely a green tick) and the net48-trx artifact was uploaded"
    requirement: "CI-03"
    verification:
      - kind: other
        ref: "CI job log: 'net48 leg result counters: total=69 passed=69 failed=0' (>= floor of 40, matching plan 03-02's local baseline exactly); gh run view lists artifact net48-trx"
        status: pass
    human_judgment: false
  - id: D5
    description: "The ruleset was NOT applied by this plan, and DbfToolsNet remains byte-for-byte untouched on origin/master"
    verification:
      - kind: other
        ref: "gh api repos/jbailey2900/DbfTools/rulesets --jq 'length' -- 0; git diff --exit-code origin/master -- DbfToolsNet/ -- exit 0 (clean)"
        status: pass
    human_judgment: false

duration: 8min
completed: 2026-07-14
status: complete
---

# Phase 3 Plan 3: CI Workflow + net48 Runtime Proof in CI Summary

**Created the repository's first CI workflow with two contractually-named jobs -- `test` (ubuntu-latest, portability canary scoped by a new `DbfTools.CI.slnf`) and `net48-smoke` (windows-latest, the real gate) -- pushed it to `master`, and confirmed both checks reported green with the net48 leg's TRX showing 69 passed / 0 failed, matching plan 03-02's local baseline exactly.**

## Performance

- **Duration:** 8 min
- **Started:** 2026-07-14T15:01:44Z
- **Completed:** 2026-07-14T15:06:14Z (CI run completion)
- **Tasks:** 3 completed
- **Files modified:** 2

## Accomplishments
- `DbfTools.CI.slnf` created at the repo root -- a JSON solution filter scoping the ubuntu job to exactly `DbfTools\DbfTools.csproj` and `DbfToolsTests\DbfToolsTests.csproj`, deliberately excluding `DbfToolsNet` (D-09), `Dbf2ClassGenerator`, and `DbfToCsv`. Verified locally: `dotnet build DbfTools.CI.slnf -c Release` succeeds (0 errors), and `dotnet test DbfTools.CI.slnf -f net8.0 --filter "TestCategory!=Integration"` passes 75/0.
- `.github/workflows/ci.yml` created -- the repo's first workflow (`.github/` did not exist before this plan). Two jobs, `test` and `net48-smoke`, with no `name:` override so each job id is literally the status-check context, matching `rulesets/master.json`'s `required_status_checks` verbatim (`net48-smoke`, `test`).
- Supply-chain hardening: `actions/checkout@v5`, `actions/setup-dotnet@v4`, and `actions/upload-artifact@v4` all pinned to full 40-character commit SHAs resolved via `gh api repos/<org>/<repo>/git/ref/tags/<tag>` at authoring time, each with a trailing `# vN` comment. Top-level `permissions: contents: read` only -- no `packages: write` anywhere in the file.
- `test` job (ubuntu-latest): restore/build/test `DbfTools.CI.slnf` at `-f net8.0` with `--filter "TestCategory!=Integration"` -- the 1x-cost portability canary that would catch Windows-only API creep in the netstandard2.0 library.
- `net48-smoke` job (windows-latest): restores/builds the **full** `DbfTools.sln` (which also compiles the legacy `DbfToolsNet` project -- it needs no NuGet restore per D-10 -- with no test step wired to it, per D-09), then runs `dotnet test DbfToolsTests/DbfToolsTests.csproj -f net48 --filter "TestCategory!=Integration" --logger "trx;LogFileName=net48.trx" --results-directory TestResults`.
- **The anti-false-green gate (D-04, T-03-03)** -- a mandatory `pwsh` step immediately after the net48 test step that errors if `TestResults/net48.trx` is missing, parses `ResultSummary/Counters` for `total`/`passed`/`failed`, prints all three, and hard-fails (`exit 1`) unless `passed >= 40` and `failed == 0`. The floor of 40 sits comfortably below plan 03-02's local 69-passed baseline and far above zero.
- `TestResults/net48.trx` uploaded via `actions/upload-artifact` as `net48-trx` with `if: always()`, so the runtime proof is an auditable artifact, not merely inferable from a green tick.
- No `needs:` between the two jobs -- they run independently and in parallel, per D-04. (`needs: [test, net48-smoke]` is reserved for Phase 6's release job, per D-08.)
- Both commits pushed directly to `master` (branching strategy is still `"none"` at this point -- Plan 03-04 changes that per D-08) and the workflow ran to completion: **both `test` and `net48-smoke` reported `conclusion: success`**, and the net48 job's log line reads `net48 leg result counters: total=69 passed=69 failed=0` -- the exact same count plan 03-02 observed locally, now proven reproducible on a clean `windows-latest` runner.
- Confirmed the D-07 ordering-trap precondition is satisfied: `gh api repos/jbailey2900/DbfTools/commits/master/check-runs` lists both `test` and `net48-smoke` with `conclusion: success` -- the two check-context names now exist in GitHub's eyes, unblocking Plan 03-04's ruleset apply.
- Confirmed the ruleset was **not** applied by this plan (`gh api repos/jbailey2900/DbfTools/rulesets --jq 'length'` still returns `0`) and that `DbfToolsNet/` remains byte-for-byte untouched on `origin/master` (`git diff --exit-code origin/master -- DbfToolsNet/` exits clean).

## Task Commits

Each task was committed atomically:

1. **Task 1: Author DbfTools.CI.slnf -- the ubuntu job's declarative scope (CI-02)** - `72ce3c1` (feat)
2. **Task 2: Author .github/workflows/ci.yml -- jobs `test` and `net48-smoke` (CI-01, CI-02, CI-03)** - `0f9d516` (feat)
3. **Task 3: Land it on master and let it report** - no files modified, no commit; this task is pure git/GitHub push + observation, matching the pattern established in plans 03-01/03-02's verification-only tasks

## Files Created/Modified
- `DbfTools.CI.slnf` - new JSON solution filter, scoped to `DbfTools\DbfTools.csproj` + `DbfToolsTests\DbfToolsTests.csproj` only.
- `.github/workflows/ci.yml` - new CI workflow; `.github/workflows/` directory created by this plan.

## Decisions Made
- **SHA pin resolution performed live, not assumed.** Each `gh api repos/<action-repo>/git/ref/tags/<tag>` call was run at authoring time; all three (`checkout` v5, `setup-dotnet` v4, `upload-artifact` v4) resolved directly to commit objects (no annotated-tag dereference needed).
- **40-test floor, not the observed 69, chosen per plan instruction** -- gives headroom for legitimate test-count changes while remaining enormously above zero.
- **`.slnf` path separators use backslashes** to match `DbfTools.sln`'s own project path form, per the plan's explicit guidance; MSBuild normalizes on Linux.

## Deviations from Plan

None - plan executed exactly as written. No package installs, no architectural changes, no auth gates encountered (the `gh` CLI was already authenticated as `jbailey2900` with sufficient scopes for push, workflow-run, and check-runs API access).

## Issues Encountered
- No YAML linter (`pyyaml`, `js-yaml`) was preinstalled in the execution shell. Worked around by using the already-available `pwsh` binary with `ConvertFrom-Yaml` (via `powershell-yaml` module resolution) to confirm the parsed `jobs` mapping had exactly the keys `{test, net48-smoke}` and that neither job object carried a `name` key -- equivalent verification to a Python-based YAML parse, and the workflow's successful GitHub Actions registration/run is itself conclusive proof the YAML was valid.
- `gh run watch`'s streamed output was large (~66KB); the tool's own persisted-output mechanism captured the full log, and the final job-by-job status plus `gh run view --json conclusion,jobs` was used to confirm the terminal state rather than scrolling the full stream.

## User Setup Required

None - no external service configuration required. `gh` was already authenticated with adequate scopes (`gist, read:org, read:user, repo, workflow`).

## Next Phase Readiness
- CI-01, CI-02, CI-03 are all satisfied and verified against a live GitHub Actions run, not merely against local expectations.
- Both required check contexts (`test`, `net48-smoke`) have reported `success` against the `master` commit `0f9d516` -- the D-07 ordering-trap precondition Plan 03-04 needs before it can `POST` `rulesets/master.json`.
- The ruleset itself (`gh api repos/jbailey2900/DbfTools/rulesets --jq 'length'` == `0`) and `.planning/config.json`'s `git.branching_strategy: "none"` remain unchanged -- both are explicitly Plan 03-04's responsibility (D-06, D-07 step 3, D-08), not this plan's.
- `DbfToolsNet/` remains byte-for-byte untouched on `origin/master`, preserving the Phase 3->4 hard gate precondition.
- No blockers for Plan 03-04.

---
*Phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate*
*Completed: 2026-07-14*

## Self-Check: PASSED

- FOUND: DbfTools.CI.slnf
- FOUND: .github/workflows/ci.yml
- FOUND: 72ce3c1
- FOUND: 0f9d516
