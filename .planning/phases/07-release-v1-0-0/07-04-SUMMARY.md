---
phase: 07-release-v1-0-0
plan: 04
subsystem: release
tags: [release, v1.0.0, github-packages, rel-01, rel-02, irreversible]
dependency-graph:
  requires: [CI-07, DOCS-01, DOCS-02]
  provides: [REL-01, REL-02]
  affects: [".planning/phases/07-release-v1-0-0/GO-NO-GO.md"]
tech-stack:
  added: []
  patterns: []
key-files:
  created: []
  modified:
    - .planning/phases/07-release-v1-0-0/GO-NO-GO.md
decisions:
  - "v1.0.0 was cut on master HEAD d3480d9 — the exact commit v1.0.0-rc1 validated — after explicit human sign-off ('go — cut v1.0.0') via the /gsd-execute-phase 7 checkpoint. Tagging the rc-validated commit (rather than a newer .planning-only commit) means the published artifact is byte-identical to the dry-run-proven tree apart from the version string."
  - "D-09 cleanup end-state (feed lists only stable 1.0.0) was already satisfied at publish time: 0.0.1-packtest and the 1.0.0-rc1 package version were absent (version_count:1, stable). release.yml does no version deletion; the throwaways were removed outside this session (UI). No delete calls were issued here. The v1.0.0-rc1 git tag is retained as dry-run provenance (D-09 targets feed versions, not git tags)."
  - "REL-02 for the exact 1.0.0 stable rests on the rc1 CI proof (byte-identical build) plus pack-smoke; the manual fresh-machine half was waived in 07-03 (human-accepted CI-only override). No separate 1.0.0-pinned clean-machine restore was performed."
metrics:
  duration: pipeline ~run-time + verification
  completed: 2026-07-15
status: complete
---

# Phase 7 Plan 4: Irreversible v1.0.0 Tag Summary

Cut the one irreversible step of the milestone — the bare `v1.0.0` tag — after explicit human
sign-off that every GO-NO-GO item was TRUE. The release pipeline published `DbfTools 1.0.0` to the
private GitHub Packages feed; `1.0.0` is listed and is the only version on the feed.

## What Was Built

### Checkpoint (human-verify): Go/no-go sign-off

Presented the full GO-NO-GO state (items 1, 2, 4, 5 TRUE; item 3 = CI proven + manual half as a
recorded accepted override) and the irreversibility warning. The human release owner authorized the
tag with "go — cut v1.0.0" and directed that the tag push be run on their behalf. Pre-flight
confirmed: `master` HEAD = `origin/master` = `v1.0.0-rc1` commit (`d3480d9`), no `v1.0.0` tag on the
remote, `gh` authenticated as the repo owner, workflows unmodified.

### Task 1: Cut v1.0.0, observe publish, verify on feed

- Created annotated tag `v1.0.0` on `d3480d9` and pushed to `origin`, triggering the **Release**
  workflow on ref `v1.0.0`.
- Release run https://github.com/jbailey2900/DbfTools/actions/runs/29444676754 completed green:
  `call-ci / test` ✓, `call-ci / net48-smoke` ✓, `publish` ✓.
- Pack produced `DbfTools.1.0.0.nupkg`; the REPO-04 guard passed 7 checks and confirmed the filename
  matches minver-cli's independent `1.0.0` (MinVer verbatim), with nuspec metadata, MIT license,
  README, and embedded PDB all correct.
- Feed listing (REL-01): `gh api user/packages/nuget/DbfTools/versions` → `1.0.0` (stable; the
  default, non-prerelease query returns it). `git merge-base --is-ancestor v1.0.0 master` exits 0.

### Task 2: Clean up throwaway prereleases (D-09)

End-state verified TRUE and stable: the feed lists **only** the stable `1.0.0`
(`version_count: 1`, confirmed across repeated queries); the throwaway `0.0.1-packtest` and the
`1.0.0-rc1` **package version** are no longer present. `release.yml` contains no version-deletion
logic, so these were removed outside this workflow run (via the package UI); **no delete API calls
were issued in this session**. The `v1.0.0-rc1` **git tag** (local + remote) is intentionally
retained as a provenance marker of the dry run — D-09's cleanup scope is feed package versions, not
git tags, and the stable `1.0.0` was never at risk of deletion.

## Deviations from Plan

- **Task 2 deletions not performed by this session.** The D-09 acceptance criterion (feed lists
  `1.0.0`, not `0.0.1-packtest` or `1.0.0-rc*`) was already satisfied by the time the tag was cut,
  so no `gh api DELETE` calls were needed. Reported honestly rather than issuing redundant deletes.
- **REL-02 exact-`1.0.0` proof.** No separate clean-machine restore pinned to `Version="1.0.0"` was
  run. REL-02 rests on the `1.0.0-rc1` CI AUTH-02 net48 restore+execute (byte-identical build) plus
  pack-smoke; the manual fresh-machine half was waived as an accepted override in 07-03. This is the
  residual the human release owner accepted for v1.0.0.

## Verification

- `git tag -l | grep -qx 'v1.0.0'` — PASS
- `git merge-base --is-ancestor v1.0.0 master` → exit 0 — PASS
- Release run on `v1.0.0`: call-ci (both jobs) + publish green — PASS
- Produced nupkg = `DbfTools.1.0.0.nupkg` (MinVer verbatim, REPO-04 guard 7/7) — PASS
- `gh api user/packages/nuget/DbfTools/versions` lists `1.0.0`; `version_count: 1`; no
  `0.0.1-packtest` / `1.0.0-rc*` package versions — PASS
- `git diff --quiet HEAD -- .github/workflows/` (pipeline unmodified) — PASS
- No `ghp_`-style token literal committed — PASS

## Commits

- `<pending>` — docs(07-04): SUMMARY + final v1.0.0 release evidence in GO-NO-GO

## Self-Check: PASSED

- FOUND: tag v1.0.0 (ancestor of master, on d3480d9)
- FOUND: release run 29444676754 (call-ci + publish green)
- FOUND: DbfTools.1.0.0.nupkg on the feed (version_count:1)
- FOUND: GO-NO-GO.md post-release evidence section
- NOTE: D-09 throwaway package versions already absent (not deleted this session); rc1 git tag retained
- NOTE: REL-02 exact-1.0.0 manual half waived (accepted override from 07-03)
