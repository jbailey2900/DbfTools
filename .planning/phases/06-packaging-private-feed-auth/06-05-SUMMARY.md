---
phase: 06-packaging-private-feed-auth
plan: 05
subsystem: infra
tags: [github-actions, release, workflow_call, ci-gating, nuget]

# Dependency graph
requires:
  - phase: 06-packaging-private-feed-auth
    provides: "06-04's pack-smoke rig, running in net48-smoke -- release.yml's call-ci job re-runs the exact same job that carries it, so the release proof and the PR-side proof are the identical suite"
provides:
  - "release.yml -- a tag-triggered (v*) workflow that calls ci.yml as a reusable workflow (secrets: inherit) and adds a structurally-gated publish job (needs: [call-ci], NO if:, packages: write scoped to that job only)"
  - "ci.yml's on: block widened with workflow_call: (no job renamed/reordered/added/removed)"
  - "A REAL, OBSERVED CI-05 proof: a genuine v0.0.0-redtest1 tag pushed at a scratch commit with one deliberately-broken test, publish confirmed SKIPPED in the Actions job graph, nothing pushed to the feed, tag deleted, scratch commit reverted"
affects: [06-06-first-real-publish, 06-07-auth-docs]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Reusable-workflow release gating: release.yml's publish job depends on ci.yml via workflow_call rather than duplicating its steps, so a raised TRX floor or a new guard in ci.yml automatically re-gates every future tag -- lockstep by construction, not by discipline"
    - "needs: [x] with deliberately NO if: key is the entire CI-05 mechanism -- a job with needs: inherits if: success() by default, and a called reusable workflow's own status is the AND of all its internal jobs"
    - "Pre-push assertion (exactly one .nupkg, zero .snupkg, no 0.0.0) applied to the one truly irreversible step in the whole pipeline, mirroring this repo's existing guard doctrine (sentinel/positive-control/accumulate-then-report) but scoped down to a single blocking check since publish never gets a second chance"

key-files:
  created:
    - .github/workflows/release.yml
  modified:
    - .github/workflows/ci.yml
    - DbfToolsTests/SmokeFixtureTests.cs (scratch commit + revert; net content unchanged)

key-decisions:
  - "Used a bash array + nullglob idiom for the pre-push nupkg/snupkg count assertion instead of a find+grep pipeline -- cleaner exit-code semantics on an empty glob and matches the plan's own three checks (count==1, count==0, no-0.0.0-in-name) without needing a separate zero-match special case."
  - "Reworded the 'no gh release create' explanatory comment to avoid the literal string 'gh release create' -- the plan's own acceptance criteria grep release.yml for the ABSENCE of that exact string, and a comment discussing D-17's prohibition by name would have tripped it. Same class of self-referential-grep fix as 06-04's Program.cs comment rewording."
  - "Broke SmokeDbf_ReadDataTable_PinsColumnsAndSurvivingRows's row-count assertion (Assert.AreEqual(3, ...) instead of 2) as the Task 3 scratch commit -- a single, obviously-wrong literal, verified to fail with a specific 'expected 3, actual 2' message rather than a build/restore error, then reverted byte-identical to the pre-scratch state (confirmed via git diff HEAD~3)."

requirements-completed: [CI-04, CI-05, CI-06]

coverage:
  - id: D1
    description: "ci.yml's on: block gains workflow_call: as a widening-only sibling key; job ids test and net48-smoke are unchanged, unreordered; workflow-level permissions stays exactly contents: read"
    requirement: "CI-04"
    verification:
      - kind: other
        ref: "python3+yaml parse: 'workflow_call' in on: block, jobs == {test, net48-smoke}, permissions == {contents: read}; git diff on ci.yml for this task touches only the on: block and comments"
        status: pass
    human_judgment: false
  - id: D2
    description: "release.yml exists, triggers on push tags v*, job call-ci uses ./.github/workflows/ci.yml with secrets: inherit, job publish has needs: [call-ci] and NO if: key, packages: write scoped to publish only, packs by explicit project path (DbfTools/DbfTools.csproj, never DbfTools.sln), pre-push assertion for exactly-one-nupkg/zero-snupkg/no-0.0.0, no gh release create"
    requirement: "CI-04, CI-06"
    verification:
      - kind: other
        ref: "python3+yaml parse of release.yml: on.push.tags==['v*'], permissions=={contents:read}, jobs.call-ci.secrets=='inherit', jobs.publish.needs==['call-ci'], 'if' not in jobs.publish, jobs.publish.permissions=={packages:write}; grep confirms 'DbfTools.sln' and 'gh release create' both absent from the file"
        status: pass
    human_judgment: false
  - id: D3
    description: "CI-05 proven RED-FIRST with a real tag: v0.0.0-redtest1 pushed at a scratch commit with one deliberately-broken test; the Release run's job graph shows call-ci's internal test job FAILED (on the deliberately-broken assertion, not a build/restore error) and publish SKIPPED; no DbfTools package exists on the feed at all (404, confirming nothing was ever pushed); tag deleted from origin; scratch commit reverted byte-identical; the branch's own next CI run is green"
    requirement: "CI-05"
    verification:
      - kind: integration
        ref: "RED run https://github.com/jbailey2900/DbfTools/actions/runs/29423760527 -- call-ci/test=failure (log shows 'Assert.AreEqual(3, table.Rows.Count)' failing with expected:3/actual:2 at SmokeFixtureTests.cs:79), call-ci/net48-smoke=failure (bonus D-02 positive control: REPO-04's zero-version rejection fired on the MinVer-derived 0.0.0-redtest1), publish=skipped. gh api user/packages/nuget/DbfTools/versions returns 404 Package not found -- no package of any version exists on the feed. git ls-remote --tags origin | grep -c v0.0.0-redtest1 returns 0 after deletion. git diff HEAD~3 -- DbfToolsTests/SmokeFixtureTests.cs is empty (byte-identical revert)."
        status: pass
      - kind: integration
        ref: "GREEN confirmation: next CI run on the branch after the revert, https://github.com/jbailey2900/DbfTools/actions/runs/29424044080 -- both test and net48-smoke = success"
        status: pass
    human_judgment: false

# Metrics
duration: 21min
completed: 2026-07-15
status: complete
---

# Phase 6 Plan 5: Tag-triggered release pipeline with an OBSERVED, structurally-gated publish (CI-04..06) Summary

**`release.yml` calls `ci.yml` as a reusable workflow and gates `dotnet nuget push` behind a bare `needs: [call-ci]` with no `if:` override -- proven, not reasoned about, by pushing a real `v0.0.0-redtest1` tag at a broken-test commit and observing `publish` SKIPPED in the live Actions job graph.**

## Performance

- **Duration:** 21 min
- **Started:** 2026-07-15T14:29:00Z (approx, from first commit)
- **Completed:** 2026-07-15T14:35:17Z (GREEN confirmation run)
- **Tasks:** 3 (all completed autonomously; `git push` and `gh` were both available and authenticated)
- **Files modified:** 2 (`.github/workflows/ci.yml` widened; `.github/workflows/release.yml` created); `DbfToolsTests/SmokeFixtureTests.cs` touched by a scratch commit + revert pair with zero net content change

## Accomplishments

- Widened `.github/workflows/ci.yml`'s `on:` block with a sibling `workflow_call:` key -- a pure addition. Job ids `test` and `net48-smoke` are byte-for-byte unchanged and unreordered; the workflow-level `permissions: contents: read` block is untouched. A comment documents both the reason (release.yml needs to invoke this file as a reusable workflow so release testing is a build-time fact, not a copy-paste promise) and the harmless Checks-UI duplicate-name side effect on tagged runs.
- Created `.github/workflows/release.yml`: triggers on `push: tags: ['v*']` (matches prerelease tags too); workflow-level `permissions: contents: read` only; job `call-ci` invokes `./.github/workflows/ci.yml` with `secrets: inherit`; job `publish` carries `needs: [call-ci]` with **no `if:` key at all** (the entire CI-05 mechanism), `permissions: packages: write` scoped to that job alone, packs `DbfTools/DbfTools.csproj` by explicit project path (never the solution), asserts exactly one `.nupkg`/zero `.snupkg`/no `0.0.0` in the version before the irreversible push, then pushes to `https://nuget.pkg.github.com/jbailey2900/index.json` using only `secrets.GITHUB_TOKEN`. No `gh release create` (D-17).
- **Proved CI-05 red-first with a real, live tag**, not reasoning about the graph shape: pushed a scratch commit that broke `SmokeDbf_ReadDataTable_PinsColumnsAndSurvivingRows`'s row-count assertion, tagged it `v0.0.0-redtest1`, pushed the tag, and watched the actual `Release` workflow run (`29423760527`). Observed in the live job graph: `call-ci`'s internal `test` job **failed** on exactly the deliberately-broken assertion (`expected: 3, actual: 2`), `call-ci`'s internal `net48-smoke` job **also failed** (the expected D-02 zero-version tripwire firing live on the MinVer-derived `0.0.0-redtest1` -- a bonus positive control, not a defect), and `publish` was reported **`"conclusion": "skipped"`** -- not run, not failed.
- Confirmed via `gh api` that **no `DbfTools` package exists on the feed at all** (404 `Package not found`) -- proof that nothing was ever pushed, from any run, ever, not just from this red tag.
- Deleted the tag (`git push origin :refs/tags/v0.0.0-redtest1`) and confirmed its absence (`git ls-remote --tags origin | grep -c v0.0.0-redtest1` → `0`), then reverted the scratch commit and confirmed the file is byte-identical to its pre-scratch state (`git diff HEAD~3` empty). Pushed the revert and watched the branch's own next CI run go green (`29424044080`, both `test` and `net48-smoke` = success).

## Task Commits

Each task was committed atomically:

1. **Task 1: Widen ci.yml's triggers with workflow_call (D-13)** - `f9e18de` (feat)
2. **Task 2: .github/workflows/release.yml -- call-ci + gated publish (CI-04, CI-06, D-13..D-17)** - `9cae746` (feat)
3. **Task 3: CI-05 RED-FIRST proof** - `2244c71` (test, RED scratch commit + tag) + `608465b` (revert/GREEN)

**Plan metadata:** (this commit, following this SUMMARY)

## Files Created/Modified

- `.github/workflows/ci.yml` - `on:` block gains `workflow_call:`; nothing else changed
- `.github/workflows/release.yml` - new; `call-ci` + `publish` jobs per D-13..D-17
- `DbfToolsTests/SmokeFixtureTests.cs` - touched by the Task 3 scratch commit + its revert; net diff across the pair is empty

## RED-to-GREEN Proof (Task 3 required evidence)

**RED run:** https://github.com/jbailey2900/DbfTools/actions/runs/29423760527 (tag `v0.0.0-redtest1`) --
`call-ci / test` = **failure** (log: `Assert.AreEqual(3, table.Rows.Count)` → `expected: 3, actual: 2`, at
`SmokeFixtureTests.cs:79` -- an assertion failure, not a build/restore error); `call-ci / net48-smoke` =
**failure** (expected bonus: REPO-04's `0.0.0` rejection fired on MinVer's `0.0.0-redtest1`, a live D-02
positive control, not a defect); `publish` = **`"conclusion": "skipped"`**.

**Nothing published:** `gh api user/packages/nuget/DbfTools/versions` → `404 Package not found` -- no
`DbfTools` package of any version exists on the feed.

**Cleanup confirmed:** `git ls-remote --tags origin | grep -c v0.0.0-redtest1` → `0` (tag deleted);
`git diff HEAD~3 -- DbfToolsTests/SmokeFixtureTests.cs` → empty (scratch commit fully reverted).

**GREEN run:** https://github.com/jbailey2900/DbfTools/actions/runs/29424044080 -- `test` and
`net48-smoke` both = **success**, on the branch's next push after the revert.

**RED proof statement, verbatim (per acceptance criteria):** "CI-05 proven at
https://github.com/jbailey2900/DbfTools/actions/runs/29423760527: one test deliberately broken, tag
v0.0.0-redtest1 pushed, call-ci=failure, publish=SKIPPED, nothing published; tag deleted and commit
reverted."

## Decisions Made

- **Bash array + `nullglob` for the pre-push count assertion**, not a `find`/`grep` pipeline -- cleaner
  exit-code semantics when a glob matches zero files, and it maps directly onto the plan's three
  required checks (nupkg count == 1, snupkg count == 0, no `0.0.0` substring in the surviving name)
  without a separate empty-match special case.
- **Reworded the "no GitHub Release page" comment to avoid the literal string `gh release create`** --
  the plan's own acceptance criteria grep `release.yml` for the ABSENCE of that exact string. A comment
  explaining D-17's prohibition by naming the forbidden command would have tripped its own check. Same
  self-referential-grep class of fix as 06-04's `Program.cs` comment rewording (documented in that
  plan's SUMMARY).
- **Broke the row-count assertion, not a value assertion**, for the Task 3 scratch commit --
  `Assert.AreEqual(3, table.Rows.Count)` instead of the real `2`. This produces an unambiguous
  "expected 3, actual 2" failure message tied to a single literal, easy to verify and easy to revert
  cleanly (confirmed via `git diff HEAD~3` returning empty).

## Deviations from Plan

None - plan executed exactly as written. All three tasks, their `<action>` bodies, and their
`<acceptance_criteria>` were satisfied without needing to fix bugs, add missing functionality, or make
an architectural change beyond what the plan specified.

## Issues Encountered

- None. The `call-ci / net48-smoke` job failing on the red tag (via REPO-04's zero-version rejection)
  was **expected and documented in the plan itself** as a "bonus positive control," not an issue --
  recorded here per the plan's own instruction to note it as such.

## User Setup Required

None - no external service configuration required. `gh` was already authenticated with sufficient
scopes (`repo`, `workflow`) to push workflow-file changes and tags, and to read Actions run data and
package listings.

## Next Phase Readiness

- `release.yml` exists, is tag-triggered, calls `ci.yml` as a reusable workflow, and its `publish` job's
  structural gate has been **observed to fire**, not merely reasoned about -- 06-06 can now push a real
  `v0.0.1-packtest` tag with confidence that a red suite would have blocked it.
- No package of any version exists yet on the feed (confirmed via the 404 above) -- 06-06's first real
  publish (`0.0.1-packtest`, D-20) will be the actual first artifact to land there, breaking the
  AUTH-02 chicken-and-egg as planned.
- `DBFTOOLS_READ_PAT` is not consumed by this plan's `publish` job (D-16: `GITHUB_TOKEN` suffices for
  same-repo push) -- `secrets: inherit` on `call-ci` means it becomes available to `ci.yml`'s jobs the
  moment 06-07 adds AUTH-01/AUTH-02 steps there, with no further wiring needed in `release.yml`.
- Draft PR #4 (`gsd/phase-06-packaging-private-feed-auth` -> `master`) remains open, now carrying this
  plan's RED and GREEN evidence alongside 06-01/06-03/06-04's.

---
*Phase: 06-packaging-private-feed-auth*
*Completed: 2026-07-15*

## Self-Check: PASSED

- FOUND: `.github/workflows/release.yml`
- FOUND: `.planning/phases/06-packaging-private-feed-auth/06-05-SUMMARY.md`
- FOUND: commit `f9e18de` (Task 1)
- FOUND: commit `9cae746` (Task 2)
- FOUND: commit `2244c71` (Task 3 RED)
- FOUND: commit `608465b` (Task 3 revert/GREEN)
