---
phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
plan: 04
subsystem: ci
tags: [github-rulesets, branch-protection, config, roadmap, deferred-checkpoint]

# Dependency graph
requires:
  - phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
    provides: "The CI workflow (.github/workflows/ci.yml) landed on master and both `test` and `net48-smoke` check contexts reported success at least once (plan 03-03) -- the D-07 precondition this plan's Task 2 verifies live"
provides:
  - "rulesets/master.json and rulesets/README.md tracked in git -- the committed, diffable definition of the branch protection GitHub will eventually enforce"
  - ".planning/config.json git.branching_strategy switched none -> phase, activating the already-present phase_branch_template -- load-bearing for phases 4-7 once the ruleset lands"
  - "ROADMAP.md Phase 3 success criterion #5 amended to the D-09 'untouched' assertion, and that assertion PROVEN true for the current commit range"
  - "All three D-07 preconditions verified live against GitHub (check contexts green, no existing ruleset/protection, gh token has repo scope)"
affects: []

# Tech tracking
tech-stack:
  added: []
  patterns: ["rulesets/ as a committed, diffable source of truth for server-side GitHub branch protection (validate before apply, never author from scratch when a definition already exists)"]

key-files:
  created: []
  modified:
    - ".planning/config.json"
    - ".planning/ROADMAP.md"
  # rulesets/master.json and rulesets/README.md existed untracked in the working tree before this
  # plan; this plan's contribution is `git add` + commit, not authorship.

key-decisions:
  - "rulesets/master.json validated as-is (valid JSON, target=branch, enforcement=active, bypass_actors=[], required_status_checks contexts {net48-smoke,test} match .github/workflows/ci.yml job ids exactly, sorted-set equality confirmed programmatically) -- no defects found, committed unedited per the plan's read-first instruction."
  - "git.branching_strategy: \"none\" -> \"phase\" (D-08) -- activates the already-present phase_branch_template (gsd/phase-{phase}-{slug}); confirmed against gsd-core's config schema that \"phase\" (not e.g. \"per-phase\") is the valid enum value that turns the template on."
  - "ROADMAP criterion #5 replaced verbatim with the D-09 wording (git diff shows zero changes under DbfToolsNet/, not merely \"still building\")."
  - "Task 3 (apply the ruleset to GitHub, prove a direct push is rejected) is DEFERRED to the orchestrator/user by explicit instruction in this executor's scope override -- NOT executed, NOT attempted. See 'Task 3: Deferred' below."

requirements-completed: []
# Deliberately empty. COMPAT-03 and CI-03 are this plan's frontmatter requirements, but COMPAT-03
# is not an enforced fact until Task 3 applies the ruleset (still executes 0 rulesets on the repo).
# CI-03 was already marked complete by plan 03-03's summary; this plan does not re-touch it.
# requirements.mark-complete was NOT run for COMPAT-03 in this plan -- see "Requirements Status" below.

coverage:
  - id: D1
    description: "rulesets/master.json and rulesets/README.md are tracked (were untracked); master.json's required_status_checks context set, sorted, is set-equal to the sorted job-id set in .github/workflows/ci.yml"
    requirement: "COMPAT-03"
    verification:
      - kind: other
        ref: "git ls-files rulesets/ lists both files, git status --short rulesets/ empty; node JSON parse of master.json -> contexts sorted = [net48-smoke, test]; job ids parsed from ci.yml sorted = [net48-smoke, test] -- identical"
        status: pass
    human_judgment: false
  - id: D2
    description: ".planning/config.json git.branching_strategy is \"phase\" (not \"none\"); phase_branch_template unchanged; file still parses as JSON"
    requirement: "D-08 (no dedicated requirement ID -- load-bearing config for phases 4-7)"
    verification:
      - kind: other
        ref: "grep -c '\"branching_strategy\": \"none\"' .planning/config.json -> 0; node JSON.parse confirms git.phase_branch_template still 'gsd/phase-{phase}-{slug}'"
        status: pass
    human_judgment: false
  - id: D3
    description: "ROADMAP.md criterion #5 no longer says 'still building'; says 'zero changes under DbfToolsNet/' instead"
    requirement: "D-09"
    verification:
      - kind: other
        ref: "grep -c 'still building' .planning/ROADMAP.md -> 0; criterion #5 text now reads '...git diff against the phase's base commit shows zero changes under DbfToolsNet/...'"
        status: pass
    human_judgment: false
  - id: D4
    description: "DbfToolsNet/ is byte-for-byte unchanged across the phase's commit range; DbfToolsNet still builds (courtesy artifact, not wired into CI)"
    requirement: "D-09, D-10"
    verification:
      - kind: other
        ref: "git diff --exit-code 8a3c526 HEAD -- DbfToolsNet/ -> exit 0; dotnet build DbfToolsNet/DbfToolsNet.csproj -c Release --no-incremental -> Build succeeded, 0 errors, 1 warning (CS0219 at DbfReader.cs:81) -- matches D-10's recorded expectation exactly"
        status: pass
    human_judgment: false
  - id: D5
    description: "All three D-07 preconditions for applying the ruleset are verified live against the GitHub API, against the CURRENT tip of master (not a stale commit)"
    requirement: "COMPAT-03 (precondition only -- Task 2 does not apply anything)"
    verification:
      - kind: other
        ref: "check-runs on tip commit 4c24ec4 (after this plan's own Task 1 push re-triggered CI): both net48-smoke and test report conclusion=success (gh run 29344918332, watched to completion); rulesets --jq 'length' -> 0; branches/master/protection -> 404 'Branch not protected'; gh auth status scopes include 'repo'"
        status: pass
    human_judgment: false
  - id: D6
    description: "Task 3 (apply the ruleset, prove a direct push is refused) was NOT executed by this plan -- deferred by explicit scope override"
    requirement: "COMPAT-03 (NOT satisfied by this plan)"
    verification:
      - kind: other
        ref: "gh api repos/jbailey2900/DbfTools/rulesets --jq 'length' -> 0 (confirmed again after Task 2, still zero); no POST attempted"
        status: pass
    human_judgment: false

duration: 8min
completed: 2026-07-14
status: complete
---

# Phase 3 Plan 4: Ruleset Commit + Config Flip + D-07 Precondition Verification (Tasks 1-2 only) Summary

**Committed the already-authored `rulesets/master.json`/`README.md` (validated, unedited), flipped `.planning/config.json`'s branching strategy to `"phase"` for D-08, amended ROADMAP criterion #5 to the stronger D-09 "untouched" wording and proved it true, then verified all three D-07 preconditions live against GitHub -- but did NOT apply the ruleset. Task 3 (the actual gate-closing action) is explicitly deferred to the orchestrator/user, to run after every remaining commit this phase owes `master` (this summary included) has been pushed.**

## Performance

- **Duration:** 8 min
- **Started:** 2026-07-14T15:18:18Z
- **Completed:** 2026-07-14T15:26:00Z (approx.)
- **Tasks:** 2 of 3 completed (Task 3 deferred by design, not executed)
- **Files modified:** 4 (2 newly tracked, 2 modified)

## Accomplishments

### Task 1 -- Ruleset commit + config flip + ROADMAP amendment (D-06, D-08, D-09)

- **Validated `rulesets/master.json` against reality rather than rewriting it.** It already existed
  untracked in the working tree. Confirmed programmatically: valid JSON; `target: "branch"`;
  `enforcement: "active"`; `conditions.ref_name.include == ["~DEFAULT_BRANCH"]`; `bypass_actors: []`;
  carries both a `pull_request` rule and a `required_status_checks` rule; the latter's contexts,
  sorted, are `["net48-smoke", "test"]` -- **set-equal** to the sorted job-id list parsed out of
  `.github/workflows/ci.yml` (`["net48-smoke", "test"]`). No defect found; `git add`ed unedited,
  along with `rulesets/README.md` (also pre-existing, untracked, unedited).
- **`.planning/config.json`: `git.branching_strategy` changed from `"none"` to `"phase"`** (D-08).
  Cross-checked against `gsd-core`'s own config schema/defaults (`config-defaults.manifest.json`,
  `planning-config.md`) to confirm `"phase"` -- not a guessed alternative like `"per-phase"` -- is the
  literal enum value that activates the already-present `phase_branch_template:
  "gsd/phase-{phase}-{slug}"`. The template string itself was left untouched, per the plan's
  instruction.
- **ROADMAP.md Phase 3 success criterion #5 replaced verbatim** with the D-09 wording: *"`DbfToolsNet`
  is present and unmodified -- `git diff` against the phase's base commit shows zero changes under
  `DbfToolsNet/`. The fallback survives this phase intact."* Applied via a scoped `Edit`, not a
  whole-file `Write`.
- **D-09 evidence recorded, not assumed:** `git diff --exit-code 8a3c526 HEAD -- DbfToolsNet/` exits
  `0` -- `DbfToolsNet/` is byte-for-byte unchanged since the phase's base commit
  (`8a3c526`, "docs(03): record planning completion and fix decision bullet format").
- **D-10 courtesy artifact, run for real (not copy-pasted from context):**
  `dotnet build DbfToolsNet/DbfToolsNet.csproj -c Release --no-incremental` -- **Build succeeded, 0
  errors, 1 warning** (`CS0219: The variable 'value' is assigned but its value is never used` at
  `DbfToolsNet/DbfReader.cs(81,32)`). Matches D-10's recorded expectation exactly. Not wired into CI,
  per instruction.
- Committed all four changes as `4c24ec4` and pushed to `master`. The push failed on the first
  attempt (`Failed to connect to github.com port 443` -- transient network blip) and succeeded on
  immediate retry; `origin/master` now points at `4c24ec4`.
- **Unplanned but expected side effect:** pushing `4c24ec4` re-triggered `.github/workflows/ci.yml`
  (its `push: branches: [master]` trigger has no path filter), producing a fresh CI run
  (`29344918332`) against the new tip commit. This run was watched to completion during Task 2
  (see below) rather than left unobserved, since Task 2's precondition check needed to query the
  *current* tip of `master`, not the stale `0f9d516` that plan 03-03 had verified.

### Task 2 -- D-07 precondition verification, live, against the current tip (verification-only, no files)

Three preconditions proven, not assumed, against **commit `4c24ec4`** (the current tip of
`origin/master` after Task 1's push):

1. **Check contexts exist and are green.**
   `gh api repos/jbailey2900/DbfTools/commits/master/check-runs --jq '[.check_runs[]|{name,conclusion}]'`
   initially returned `conclusion: null` for both `net48-smoke` and `test` -- the CI run triggered by
   Task 1's own push was still in progress. Rather than treat that as a pass on stale data, the run
   (`29344918332`) was watched to completion via `gh run watch --exit-status`, then re-queried:
   `[{"name":"net48-smoke","conclusion":"success"},{"name":"test","conclusion":"success"}]`. Both
   green against the actual current tip.
2. **Nothing is being clobbered.** `gh api repos/jbailey2900/DbfTools/rulesets --jq 'length'` returns
   `0` (checked twice: once before Task 1's push, once after Task 2's CI wait -- unchanged).
   `gh api repos/jbailey2900/DbfTools/branches/master/protection` returns HTTP `404` ("Branch not
   protected"). No existing ruleset or legacy protection to overwrite.
3. **The token can do it.** `gh auth status`: logged in as `jbailey2900`, active account, HTTPS
   protocol, **token scopes: `gist`, `read:org`, `read:user`, `repo`, `workflow`**. The `repo` scope
   is present, which is the classic-PAT-equivalent OAuth scope; combined with `jbailey2900` being the
   repo owner, this is admin-capable for repository-administration endpoints including `/rulesets`.
   No explicit "admin" scope name is surfaced by `gh auth status` for OAuth-app tokens (only classic
   PAT scope names), so this is stated as "present and expected to suffice, not independently
   admin-scope-verified" -- Task 3's `gh api ... POST` (when it eventually runs) is the actual proof;
   its documented fallback (web-UI transcription) remains available if it 403s.

All three preconditions hold. The apply in Task 3 (when it eventually runs) is safe to attempt.

## Task 3: DEFERRED -- pending orchestrator/user action

**Task 3 ("Apply the ruleset -- close the gate") was NOT executed by this plan.** This is by explicit
instruction, not a failure, blocker, or oversight:

> Task 3's own text says "Do NOT perform this task until every commit this phase owes `master` has
> been pushed -- after this, direct pushes are refused." But this phase still owes `master` three more
> things that land AFTER this plan finishes: this summary, the verifier's `03-VERIFICATION.md`, and
> the phase-completion updates to `ROADMAP.md`/`STATE.md`/`REQUIREMENTS.md`. Applying the ruleset now
> would strand all of them behind a PR. So the gate is applied LAST, by the orchestrator, once
> everything else is pushed.

**Concretely, as of this summary:**
- `gh api repos/jbailey2900/DbfTools/rulesets --jq 'length'` still returns `0`. No ruleset exists.
- No `POST` to `/rulesets` was attempted, requested, or drafted beyond what already sits in
  `rulesets/master.json` (which Task 1 committed but did not apply).
- **`COMPAT-03` is NOT an enforced fact as of this summary.** The net48 smoke test is green in CI
  (proven, see Task 2), but nothing yet stops a red run -- or a bypass -- from reaching `master`. The
  "required, blocking gate" half of COMPAT-03 remains open until Task 3 runs.
- `CI-03` was already marked complete in `REQUIREMENTS.md` by plan 03-03's summary (the workflow
  itself running the net48 smoke test on `windows-latest`); this plan does not re-touch that line.
- **`requirements.mark-complete` was deliberately NOT invoked for `COMPAT-03`** in this plan, even
  though it appears in this plan's frontmatter `requirements:` list. Marking it complete now would
  assert something not yet true.
- Phase 4 (which deletes the `DbfToolsNet` fallback on the strength of a green, *enforced* net48
  gate) remains **NOT authorized** until Task 3 lands and the direct-push-rejection probe succeeds.

**What the orchestrator/user needs to do to close this out**, in order, once every other push this
phase owes `master` (this summary, `03-VERIFICATION.md`, phase-completion doc updates) has landed:

1. Confirm `git status` clean and `git log origin/master -1` matches local `HEAD`.
2. `gh api repos/jbailey2900/DbfTools/rulesets --method POST --input rulesets/master.json`
   (fallback: the web-UI transcription in `rulesets/README.md` / the plan's Task 3 `<how-to-verify>`
   if the token 403s).
3. Verify: exactly one ruleset, `enforcement: active`, rules include `deletion`, `non_fast_forward`,
   `pull_request`, and `required_status_checks` naming both `net48-smoke` and `test`.
4. Prove it blocks: an empty-commit direct `git push origin master` MUST be rejected, then
   `git reset --hard origin/master` to discard the probe.
5. Only then is COMPAT-03/CI-03 an enforced fact and Phase 4 authorized.

## Task Commits

Only Task 1 produced a commit (Task 2 is verification-only, per its own `<files>(none)</files>`):

1. **Task 1: Commit the ruleset definition and amend the repo's own config for the PR flow (D-06, D-08, D-09)** - `4c24ec4` (feat) - pushed to `origin/master`
2. **Task 2: Confirm the D-07 preconditions are actually met** - no commit (verification-only)
3. **Task 3: Apply the ruleset** - NOT EXECUTED (deferred)

## Files Created/Modified

- `rulesets/master.json` - now tracked (was untracked); validated, not edited.
- `rulesets/README.md` - now tracked (was untracked); validated, not edited.
- `.planning/config.json` - `git.branching_strategy`: `"none"` -> `"phase"`.
- `.planning/ROADMAP.md` - Phase 3 success criterion #5 amended to the D-09 wording.

## Decisions Made

- **`rulesets/master.json` needed zero edits.** Both the plan's `<read_first>` warning ("do not
  author it from scratch") and independent verification agreed: the file already matches
  `.github/workflows/ci.yml`'s job ids exactly, sorted-set-equal.
- **`"phase"` confirmed as the correct enum value** for `git.branching_strategy` (not assumed) by
  cross-referencing `gsd-core`'s own config schema and defaults manifest before editing.
- **Task 2's precondition check was re-run against the live tip of `master`, not the stale
  `0f9d516` commit plan 03-03 had verified**, after discovering Task 1's own push re-triggered CI
  (no path filter on the `push` trigger). Watched the new run (`29344918332`) to completion via
  `gh run watch --exit-status` rather than accept a `conclusion: null` reading -- both jobs confirmed
  `success` against the actual current state before recording the precondition as met.
- **`roadmap.update-plan-progress 3` was run BEFORE this SUMMARY.md existed on disk**, deliberately,
  so its output (`summary_count: 3`, `status: "In Progress"`, `complete: false`) reflects the true
  state at that moment rather than a premature "4/4 Complete" once this file exists. This plan does
  NOT re-run that command after writing this summary -- the phase-level "Complete" status is left for
  a later pass (post-Task-3) to avoid the ROADMAP overclaiming that Phase 3's hard gate is enforced
  when it is not yet.
- **`requirements.mark-complete` intentionally NOT called for `COMPAT-03`** (see "Task 3: Deferred"
  above) -- the single most important discipline point of this summary.

## Deviations from Plan

### Auto-fixed / adapted issues

**1. [Rule 3 - Blocking issue] `git push origin master` failed on first attempt with a transient network error**
- **Found during:** Task 1, immediately after commit `4c24ec4`.
- **Issue:** `fatal: unable to access 'https://github.com/jbailey2900/DbfTools.git/': Failed to
  connect to github.com port 443 after 21157 ms: Could not connect to server`.
- **Fix:** Retried the identical `git push origin master` command with no other changes; succeeded
  on the second attempt (`abddc44..4c24ec4 master -> master`).
- **Files modified:** none (network-only).
- **Commit:** n/a (push retry, not a code change).

**2. [Rule 3 - Blocking issue] Task 2's precondition check initially observed `conclusion: null`, not a stale-but-passing state**
- **Found during:** Task 2, first `check-runs` query.
- **Issue:** Task 1's push to `master` re-triggered `.github/workflows/ci.yml` (the workflow's
  `push:` trigger has no path filter, so even a docs/config-only commit fires it). Querying
  `commits/master/check-runs` immediately after the push returned both jobs `in_progress`
  (`conclusion: null`), not the `success` the plan's acceptance criteria require.
- **Fix:** Located the newly-triggered run (`gh run list --branch master`), watched it to completion
  (`gh run watch 29344918332 --exit-status`), confirmed `conclusion: "success"` for both `test` and
  `net48-smoke` via `gh run view --json conclusion,jobs`, then re-ran the precondition check --
  both check contexts now report `success` against the live tip.
- **Files modified:** none.
- **Commit:** n/a (verification-only; no repo state changed by this fix).

No architectural changes, no auth gates, no auto-fixes beyond the two above. No package installs
occurred in this plan.

## Known Stubs

None. No UI, no data-rendering surface touched by this plan.

## Threat Flags

None. This plan's surface (a committed JSON ruleset definition, a config flag, a markdown criterion
edit, and read-only `gh api` calls) introduces no new network endpoint, auth path, file access
pattern, or schema change. The threat register items T-03-10, T-03-11, T-03-08, T-03-13 in the
plan's own `<threat_model>` are all scoped to Task 3 (the apply) or to Task 1's config/ruleset
changes, which are covered by the acceptance-criteria verification recorded above (D1-D4 in
`coverage`).

## Issues Encountered

- Transient network failure on first `git push` (see Deviations #1) -- resolved by retry, not a
  code or environment defect.
- `gsd-tools query state.add-decision` requires the `--summary` flag, not a bare positional argument
  (initial calls with positional args returned `{"error": "summary required"}`); corrected by
  inspecting `state-command-router.cjs`'s `parseNamedArgs` call and resubmitting with `--summary`.

## User Setup Required

None yet. Task 3, when the orchestrator/user runs it, needs no new setup beyond what
`rulesets/README.md` already documents (the `gh api ... POST --input rulesets/master.json` command,
already authenticated with sufficient scope per Task 2's finding #3).

## Requirements Status

- **CI-03**: already `[x]` Complete (set by plan 03-03; this plan does not modify that line).
- **COMPAT-03**: remains `[ ]` Pending. **Deliberately not marked complete by this plan.** Becomes
  true only once Task 3 applies the ruleset AND the direct-push-rejection probe succeeds.

## Next Phase Readiness

- **NOT ready for Phase 4.** Phase 4 deletes `DbfToolsNet` on the strength of an *enforced* net48
  gate (COMPAT-03), which is not yet true. `gh api repos/jbailey2900/DbfTools/rulesets --jq 'length'`
  still returns `0`.
- Everything Task 3 needs is staged and proven: the committed ruleset definition matches the live
  workflow exactly, the branching-strategy config that Task 3's consequences require is already
  flipped, the D-07 preconditions are all live-verified true against the current tip of `master`, and
  `DbfToolsNet/` is proven untouched.
- The orchestrator/user should run Task 3 (per its `<how-to-verify>` in `03-04-PLAN.md`) after this
  summary, `03-VERIFICATION.md`, and any phase-completion doc updates have all been pushed to
  `master` -- and only then, per the plan's own load-bearing ordering constraint.

---
*Phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate*
*Completed: 2026-07-14*

## Self-Check: PASSED

- FOUND: rulesets/master.json
- FOUND: rulesets/README.md
- FOUND: .planning/config.json
- FOUND: .planning/ROADMAP.md
- FOUND: commit 4c24ec4
- `grep -c '"branching_strategy": "phase"' .planning/config.json` -> 1
- `grep -c 'still building' .planning/ROADMAP.md` -> 0
- `grep -c 'zero changes under \`DbfToolsNet/\`' .planning/ROADMAP.md` -> 1
- `git ls-files rulesets/ | grep -c 'master.json'` -> 1

---

## Addendum — Task 3 COMPLETED (ruleset applied)

Task 3 was deferred out of this plan's executor run by design (see the scope note above) and was
performed by the orchestrator as the phase's final action, once every commit the phase owed `master`
had been pushed.

**Applied:** ruleset id **`18937828`** — `name: "master: require net48 runtime proof"`,
`enforcement: active`, `bypass_actors: []`, rules
`["deletion","non_fast_forward","pull_request","required_status_checks"]`, required checks
`net48-smoke` and `test`, both pinned to `integration_id: 15368`. Live read-back matches the
committed `rulesets/master.json` field-for-field.

**Proven blocking** (not assumed) — empty-commit direct push to `master` was rejected:

```
remote: error: GH013: Repository rule violations found for refs/heads/master.
remote: - Changes must be made through a pull request.
remote: - 2 of 2 required status checks are expected.
```

Probe discarded with `git reset --hard origin/master`.

**Deviation from plan (approved):** the committed `master.json` originally matched its required checks
by context name only. GitHub resolves required checks by name across *any* source, so a commit status
named `test` or `net48-smoke` posted via the Statuses API would have satisfied the gate with no CI
behind it. Both contexts were pinned to the `github-actions` app in commit `1dabe3b` before the apply.

**Supersedes** this summary's earlier "Next Phase Readiness: NOT ready for Phase 4" line, which was
written while Task 3 was still outstanding. COMPAT-03 and CI-03 are now enforced facts, and
**Phase 4 is authorized to delete the `DbfToolsNet` fallback.**
