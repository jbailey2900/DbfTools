---
phase: 04-consolidation-de-obfuscation
plan: 03
subsystem: docs/decision-record
tags: [claude-md, project-decisions, cons-04-evidence, deletion-record]

# Dependency graph
requires:
  - phase: 04-consolidation-de-obfuscation
    plan: 02
    provides: The deletion commit ae6ec18 (full SHA ae6ec1827c423135da2fe6aeccbc325b7a651607) whose body carries the D-03 escape-hatch record, and GREEN CI evidence that this plan cites in PROJECT.md and in the CONS-04 evidence record.
provides:
  - .claude/CLAUDE.md corrected (7 false lines fixed; Constraints block byte-identical) — future agent sessions in this repo are no longer mis-primed with stale VB.NET/net48-project/Reactor/.nrproj/multi-TFM claims
  - .planning/PROJECT.md Key Decisions: 3 rows flipped to Validated - Phase 4, plus a new deletion-record row citing the real full SHA, DO NOT RESTORE THIS, the md5 binary hatch, and the Phase 7/DOCS-02 Crossbow carry-forward
  - CONS-04 discharged by evidence (namespace uniqueness, no PackageId conflict, zero-diff fixture proof, green CI)
affects: []

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Surgical scoped Edit calls (never whole-file rewrite, never blind find-and-replace) to correct auto-loaded agent-instruction files without destroying load-bearing content that shares a token with the stale content"

key-files:
  created: []
  modified:
    - .claude/CLAUDE.md
    - .planning/PROJECT.md

key-decisions:
  - "Used the deletion commit's real full SHA verified live via `git rev-parse ae6ec18` (ae6ec1827c423135da2fe6aeccbc325b7a651607) in PROJECT.md, NOT the SHA string that appears in 04-02-SUMMARY.md's prose (ae6ec1846c46a9b1a8dfa88a3e8fbb52a63aa6db), which does not match any commit in the repo and appears to be a transcription slip in that immutable historical summary. git log/git rev-parse is ground truth per the plan's explicit instruction ('take it from 04-02-SUMMARY.md / git log, never from a planning document's stale example')."
  - "Corrected exactly the 7 enumerated CLAUDE.md lines via scoped Edit calls; verified grep -c 'DbfToolsNet' == 1 post-edit (the sole survivor is the Constraints block's Crossbow migration note) to prove no over-scrub occurred"
  - "Added the PROJECT.md deletion-record row as a NEW table row rather than folding it into an existing row, keeping the three D-04 supersession flips and the new D-03 record independently auditable"

requirements-completed: [CONS-02, CONS-04]

coverage:
  - id: D1
    description: ".claude/CLAUDE.md no longer contains the 7 false claims; Constraints block (net48-consumability requirement + Crossbow DbfToolsNet->DbfTools migration note) survives byte-identical"
    requirement: CONS-02
    verification:
      - kind: automated
        ref: "grep -c 'DbfToolsNet' .claude/CLAUDE.md == 1; grep -c 'VB.NET'/'Reactor'/'Duplicate Code Between' == 0; grep -ci 'nrproj' == 0; grep -c '.NET Framework 4.8' >= 1; Constraints Compatibility line literally present; git diff --name-only shows only .claude/CLAUDE.md changed in that commit"
        status: pass
    human_judgment: false
  - id: D2
    description: "PROJECT.md Key Decisions carries the deletion record (real SHA, DO NOT RESTORE THIS, md5 hatch, Crossbow carry-forward) and the three satisfied rows are flipped to Validated - Phase 4; no other .planning/ file changed"
    requirement: CONS-02
    verification:
      - kind: automated
        ref: "git diff --name-only -- .planning/ == .planning/PROJECT.md only; PROJECT.md contains md5 7bc45e99994430fe0fdb45cd450e6941, 'DO NOT RESTORE THIS', and the real deletion SHA from `git log --diff-filter=D --format=%H -1 -- DbfToolsNet/`; >=3 rows show '+...Validated — Phase 4' in the diff"
        status: pass
    human_judgment: false
  - id: D3
    description: "CONS-04 discharged by evidence: exactly one namespace (DbfTools / DbfTools.Structs) across the library, no DbfToolsNet namespace anywhere, no PackageId set yet (Phase 6's job), and a zero-diff fixture suite (DbfTools/, DbfToolsTests/) across the whole phase branch"
    requirement: CONS-04
    verification:
      - kind: automated
        ref: "git grep -h -E '^\\s*namespace ' -- DbfTools/*.cs DbfTools/**/*.cs => 5x 'namespace DbfTools', 2x 'namespace DbfTools.Structs', no other root namespace; git grep -l 'namespace DbfToolsNet' -- '*.cs' => empty; git grep -c '<PackageId>' -- '*.csproj' => empty; git diff --stat origin/master...HEAD -- DbfToolsTests/ DbfTools/ => empty; git ls-files -- '*.nrproj' and 'DbfToolsNet/**' both empty"
        status: pass
      - kind: integration
        ref: "gh pr checks 3 -> test SUCCESS, net48-smoke SUCCESS on final commit c81eeb6, CI run https://github.com/jbailey2900/DbfTools/actions/runs/29353657611 -- confirms the CLAUDE.md/PROJECT.md doc scrub did not disturb the guard (excluded by its .claude/**, *.md scope)"
        status: pass
    human_judgment: false

duration: 12min
completed: 2026-07-14
status: complete
---

# Phase 4 Plan 3: CLAUDE.md Scrub, PROJECT.md Decision Record, CONS-04 Evidence Summary

**Corrected the 7 stale `DbfToolsNet`/Reactor/VB.NET claims in `.claude/CLAUDE.md` with surgical scoped edits (Constraints block untouched), recorded the deletion in `PROJECT.md` Key Decisions with the real full commit SHA and the DO-NOT-RESTORE warning, and discharged CONS-04 by evidence — one namespace, no PackageId conflict, zero fixture diff, green CI.**

## Performance

- **Duration:** 12 min
- **Started:** 2026-07-14T17:20:00Z
- **Completed:** 2026-07-14T17:32:00Z
- **Tasks:** 3
- **Files modified:** 2 (`.claude/CLAUDE.md`, `.planning/PROJECT.md`)

## Accomplishments

- Verified live (before editing) that `.claude/CLAUDE.md` contained exactly the 5 `DbfToolsNet` mentions the plan predicted (Constraints L30, plus L57/L64/L250/L327) and the 4 VB.NET/Reactor/nrproj lines (L57, L58, L93, L97) — confirming the plan's line-content map before making any edit.
- Made 6 scoped `Edit` calls to `.claude/CLAUDE.md` covering all 7 target lines (two adjacent VB.NET bullets removed in one call): removed both VB.NET language bullets, replaced the net48/`DbfToolsNet` runtime bullet with a netstandard2.0 fact, removed the Reactor configuration bullet, replaced the `.nrproj`-citing VS2022 platform bullet, replaced the multi-TFM pattern-overview bullet, and removed the `### Duplicate Code Between DbfTools and DbfToolsNet` anti-pattern heading — leaving the four sibling anti-pattern headings untouched.
- Verified post-edit: `grep -c 'DbfToolsNet'` == 1 (only the Constraints Crossbow-migration note survives), `VB.NET`/`Reactor`/`Duplicate Code Between`/`nrproj` all == 0, and the Constraints Compatibility line (`consumable from **.NET Framework 4.8**`) is still literally present — proving neither an under-scrub nor an over-scrub occurred.
- Discovered the real full deletion-commit SHA (`ae6ec1827c423135da2fe6aeccbc325b7a651607`, via `git rev-parse ae6ec18` and independently via `git log --diff-filter=D --format=%H -1 -- DbfToolsNet/`) differs from the SHA string recorded in `04-02-SUMMARY.md`'s prose (`ae6ec1846c46a9b1a8dfa88a3e8fbb52a63aa6db`) — used the git-verified value in `PROJECT.md`, per the plan's explicit instruction to source the SHA from git, not from a planning document.
- Added a new `PROJECT.md` Key Decisions row carrying the full D-03 escape-hatch record (real SHA, Defect A/B corrupt-data warning, "DO NOT RESTORE THIS," the md5 `7bc45e99994430fe0fdb45cd450e6941` binary hatch across all three other-repo paths, and the Phase 7/DOCS-02 Crossbow namespace carry-forward note) and flipped the three now-satisfied rows (`Consolidate to ONE library...`, `Drop .NET Reactor obfuscation`, `"Compiling is not proof"...`) to `✓ Validated — Phase 4.` with concrete evidence clauses each.
- Assembled CONS-04 evidence: every `namespace` declaration under `DbfTools/**/*.cs` is `DbfTools` or `DbfTools.Structs` (5 + 2 occurrences, no other root namespace); no tracked `.cs` file anywhere declares `namespace DbfToolsNet`; no `<PackageId>` is set in any `.csproj` (confirms CONS-04's "one package id" half is vacuously satisfied today and is Phase 6's to make concrete); `git diff --stat origin/master...HEAD -- DbfToolsTests/ DbfTools/` is empty across the whole phase branch.
- Pushed the two commits to `gsd/phase-04-consolidation-de-obfuscation` (PR #3) and watched both required checks (`test`, `net48-smoke`) turn/stay `SUCCESS` on the final commit `c81eeb6` — confirming the doc-only scrub did not disturb the guard (its scope excludes `.claude/**` and `*.md`).

## Task Commits

Each task was committed atomically:

1. **Task 1: Correct the 7 false lines in `.claude/CLAUDE.md` — surgically** - `761a04b` (docs)
2. **Task 2: Record the deletion in PROJECT.md Key Decisions and flip the three satisfied rows** - `c81eeb6` (docs)
3. **Task 3: Discharge CONS-04 by evidence — one namespace, fixtures passing BY VALUE** - no additional commit (evidence-gathering, push, and CI observation only; this SUMMARY.md is the record)

**Plan metadata:** _pending (final docs commit, see below)_

## Files Created/Modified

- `.claude/CLAUDE.md` - 7 stale lines corrected/removed (VB.NET bullets, net48/DbfToolsNet runtime bullet, Reactor configuration bullet, .nrproj-citing VS2022 bullet, multi-TFM pattern-overview bullet, the Duplicate-Code-Between anti-pattern heading); Constraints block (net48-consumability requirement, Crossbow namespace migration note) left byte-identical.
- `.planning/PROJECT.md` - 3 Key Decisions rows flipped `— Pending` → `✓ Validated — Phase 4.` with evidence; 1 new Key Decisions row added carrying the deletion-commit record (real SHA, corrupt-data warning, DO NOT RESTORE THIS, md5 binary hatch, Crossbow carry-forward).

## Decisions Made

- Sourced the deletion commit's full SHA from `git rev-parse` / `git log --diff-filter=D`, not from `04-02-SUMMARY.md`'s prose, after discovering the two values disagree past the shared `ae6ec18` short prefix. The git-verified value (`ae6ec1827c423135da2fe6aeccbc325b7a651607`) is what landed in `PROJECT.md`. `04-02-SUMMARY.md` is an immutable historical artifact per D-09 and was not corrected — this discrepancy is called out here for the record.
- Kept the CLAUDE.md edits to exactly 6 `Edit` calls (7 line-targets, 2 combined into one adjacent-line removal) rather than any whole-file rewrite, to keep the Constraints block provably untouched.
- Added the deletion record as a wholly new PROJECT.md table row (not folded into any of the 3 flipped rows) so the D-03 record and the D-04 supersession flips remain independently auditable.

## Deviations from Plan

### Auto-fixed Issues

None — plan executed exactly as written; every action matched the plan's `<action>` blocks.

### Observations (not deviations, no action needed)

1. **SHA discrepancy between `04-02-SUMMARY.md` prose and git ground truth.** `04-02-SUMMARY.md`'s "GREEN evidence" section states the deletion commit's full SHA is `ae6ec1846c46a9b1a8dfa88a3e8fbb52a63aa6db`. `git rev-parse ae6ec18` and `git log --diff-filter=D --format=%H -1 -- DbfToolsNet/` both independently resolve to `ae6ec1827c423135da2fe6aeccbc325b7a651607` — a different SHA sharing only the `ae6ec18` short prefix. No commit matching the SUMMARY's string exists in the repo. This is a transcription artifact in an immutable phase summary (D-09 — not corrected), not a defect in this plan's work. `PROJECT.md` carries the git-verified value.

## Issues Encountered

None.

## CONS-04 evidence

**1. Namespace uniqueness.**
```
$ git grep -h -E '^\s*namespace ' -- 'DbfTools/*.cs' 'DbfTools/**/*.cs'
namespace DbfTools
namespace DbfTools
namespace DbfTools
namespace DbfTools
namespace DbfTools
namespace DbfTools.Structs
namespace DbfTools.Structs
```
Every declaration is `DbfTools` or the `DbfTools.Structs` sub-namespace. `git grep -l 'namespace DbfToolsNet' -- '*.cs'` returns nothing — no tracked source anywhere declares a `DbfToolsNet` namespace.

**2. No package-id conflict.** `git grep -c '<PackageId>' -- '*.csproj'` finds none. No `PackageId` is set anywhere in the repo today. CONS-04's "one package id" half is therefore vacuously satisfiable and is explicitly Phase 6's job to make concrete — not claimed as done here.

**3. Fixtures pass BY VALUE.** `git diff --stat origin/master...HEAD -- DbfToolsTests/ DbfTools/` is empty across the entire phase branch (verified independently in this plan, corroborating the same assertion in `04-02-SUMMARY.md`). Fixture counts (69 net48, 75 net8.0) are cited from the GREEN CI run in Plan 02, not a local run:
`https://github.com/jbailey2900/DbfTools/actions/runs/29352759717` (job `net48-smoke`: `total=69 executed=69 passed=69 failed=0`).

**4. `git ls-files -- '*.nrproj'` and `git ls-files -- 'DbfToolsNet/**'` both remain empty** at this plan's final commit — the Plan 02 deletion held through this plan's doc-only edits.

## Red-then-green (D-06)

**RED run (Plan 01)** — both required checks failing against the still-present `.nrproj`/`DbfToolsNet` files:
`https://github.com/jbailey2900/DbfTools/actions/runs/29352096247` (PR #3, head `2c998599839fd2cd51a3fb9fafc3d69cfefaa84b`)

**GREEN run (Plan 02)** — both required checks passing after the deletion:
`https://github.com/jbailey2900/DbfTools/actions/runs/29352759717` (PR #3, head `ae6ec18`)

**This plan's confirming GREEN run** — both required checks still passing after the doc-only CLAUDE.md/PROJECT.md scrub (proving the guard's `.claude/**`/`*.md` exclusion holds):
`https://github.com/jbailey2900/DbfTools/actions/runs/29353657611` (PR #3, head `c81eeb6`)

| Check | Conclusion | Run |
|---|---|---|
| `test` | SUCCESS | https://github.com/jbailey2900/DbfTools/actions/runs/29353657611/job/87155816948 |
| `net48-smoke` | SUCCESS | https://github.com/jbailey2900/DbfTools/actions/runs/29353657611/job/87155816905 |

## Human-check record (for end-of-phase reviewer)

- `.claude/CLAUDE.md`: the 7 false lines fixed (2 VB.NET bullets removed, net48/`DbfToolsNet` runtime bullet replaced, Reactor bullet removed, `.nrproj`-citing VS2022 bullet replaced, multi-TFM bullet replaced, duplicate-code anti-pattern heading removed); the Constraints block (`~L25` compatibility requirement, `~L30` Crossbow migration note) is unchanged — confirm via `git show 761a04b -- .claude/CLAUDE.md`.
- The deletion commit body (`git log --diff-filter=D -1 -- DbfToolsNet/`, commit `ae6ec18`) carries the real parent SHA, Defect A/B names, `DO NOT RESTORE THIS`, and the md5 `7bc45e99994430fe0fdb45cd450e6941` hatch — already verified in Plan 02, re-confirmed present in this plan's PROJECT.md record.
- RED run URL (above) confirmed the `test` job failed on the guard's FILENAME check specifically (the `.nrproj` paths echoed under `::error::`), not merely on content-grep — see `04-01-SUMMARY.md` for the detailed log excerpt.

## User Setup Required

None — no external service configuration required.

## Next Phase Readiness

Phase 4 is now feature-complete: `DbfToolsNet` and all `.nrproj` obfuscation are deleted (Plan 02), a red-then-green-proven recurrence guard blocks reintroduction (Plan 01/02), `.claude/CLAUDE.md` no longer mis-primes future agent sessions (this plan), and `PROJECT.md`'s Key Decisions carry a durable, two-path-discoverable deletion record. CONS-04 is discharged by evidence rather than assertion. Both required CI checks are GREEN on PR #3's final head (`c81eeb6`). No blockers. Ready for end-of-phase human verification and Phase 5 planning.

---
*Phase: 04-consolidation-de-obfuscation*
*Completed: 2026-07-14*

## Self-Check: PASSED

- FOUND: `.claude/CLAUDE.md`
- FOUND: `.planning/PROJECT.md`
- FOUND: `.planning/phases/04-consolidation-de-obfuscation/04-03-SUMMARY.md`
- FOUND: commit `761a04b`
- FOUND: commit `c81eeb6`
