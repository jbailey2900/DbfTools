---
phase: 06-packaging-private-feed-auth
plan: 06
subsystem: infra
tags: [ci, github-actions, release, nuget, github-packages, publish, minver]

# Dependency graph
requires:
  - phase: 06-packaging-private-feed-auth
    provides: "release.yml (call-ci + gated publish, 06-05); reshaped REPO-04 guard + minver-cli cross-check (06-01/06-03); pack-smoke rig (06-04); DBFTOOLS_READ_PAT secret (06-02)"
provides:
  - "git tag v0.0.1-packtest (KEPT — MinVer derives later versions from it; do not delete)"
  - "Published, immutable package DbfTools 0.0.1-packtest on https://nuget.pkg.github.com/jbailey2900/ — published by the release workflow's publish job (CI-04), not by hand"
  - "First fully-green Release workflow run (call-ci: success + publish: success) — the publish->restore pipeline proven end-to-end on the REAL feed before Phase 7's irreversible v1.0.0 (D-20)"
  - "release.yml publish job now carries contents:read alongside packages:write (bugfix — job-level permissions block replaces, not augments, the default token grant)"
affects: [06-07-feed-auth-ci-proofs]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "A job-level GitHub Actions `permissions:` block REPLACES the workflow default token permissions rather than adding to them — a publish job needing to both checkout (contents:read) and push packages (packages:write) must list BOTH explicitly, or actions/checkout fails to clone the private repo"
    - "A throwaway prerelease tag can be safely force-retargeted to a fixed commit ONLY while nothing has landed on the immutable feed under the original tag position (verified via gh api versions == 404 before retargeting)"

key-files:
  created: []
  modified:
    - .github/workflows/release.yml

key-decisions:
  - "Task 2 confirmation (b) — the local `curl -u jbailey2900:$DBFTOOLS_READ_PAT query?q=DbfTools` positive control — was deliberately DEFERRED by explicit user decision to 06-07's in-CI AUTH-01/AUTH-02 steps, which read the secret directly. The PAT is intentionally not present in the local shell (it lives only as a GitHub repository secret), so running it locally was neither possible nor attempted; no result was fabricated."
  - "Task 2 confirmation (a) — `gh api user/packages/nuget/DbfTools/versions` — required granting the `read:packages` OAuth scope to the local gh CLI login (device-flow refresh, a human-only step). Once granted, the endpoint independently listed `0.0.1-packtest`, confirming the package out-of-band (not merely via the workflow's own success report)."
  - "First publish attempt (tag at fa55fd7, run 29424944398) failed at the publish job's Checkout step ('repository not found') because the job's `permissions: packages: write` block dropped the default `contents: read`. Confirmed via gh api 404 that NO immutable version was consumed, so the fix + tag-retarget path was safe. Rule 1 bugfix (0283979), not a plan deviation."

requirements-completed: [CI-04, AUTH-02]

coverage:
  - id: D1
    description: "The release workflow published DbfTools 0.0.1-packtest to the REAL private feed via its publish job (dotnet nuget push), gated behind a green call-ci run — the publish->restore pipeline proven end-to-end before Phase 7's irreversible v1.0.0 (D-20)"
    requirement: "CI-04"
    verification:
      - kind: integration
        ref: "Release run https://github.com/jbailey2900/DbfTools/actions/runs/29425422268 — call-ci/test success, call-ci/net48-smoke success, publish success; push log 'Your package was pushed.'; pre-push assertion passed (1 nupkg, 0 snupkg, no 0.0.0)"
        status: pass
    human_judgment: false
  - id: D2
    description: "The private feed is no longer empty — DbfTools 0.0.1-packtest exists on it, confirmed out-of-band, unblocking 06-07's AUTH-02 real-feed restore proof (False-Green #9)"
    requirement: "AUTH-02"
    verification:
      - kind: other
        ref: "gh api user/packages/nuget/DbfTools/versions --jq '.[].name' -> 0.0.1-packtest (independent of the workflow's own success report; run after granting read:packages scope to the gh CLI)"
        status: pass
    human_judgment: false
  - id: D3
    description: "The published artifact's version came from the git tag via MinVer, cross-checked in-job by minver-cli, and named DbfTools.0.0.1-packtest.nupkg exactly"
    requirement: "CI-04"
    verification:
      - kind: integration
        ref: "call-ci/net48-smoke REPO-04 guard log: artifact name matches minver-cli's independent '0.0.1-packtest'; run 29425422268"
        status: pass
    human_judgment: false

# Metrics
duration: ~15min + CI round-trips
completed: 2026-07-15
status: complete
---

# Phase 6 Plan 6: Publish throwaway v0.0.1-packtest to the real private feed Summary

**The release workflow published an immutable `DbfTools 0.0.1-packtest` package to the real private GitHub Packages feed, proving the publish→restore pipeline end-to-end before Phase 7's irreversible `v1.0.0` — breaking the AUTH-02 chicken-and-egg so 06-07's real-feed restore proof is never landed permanently red.**

## Accomplishments

- **Task 1 (done):** Tagged `v0.0.1-packtest` and let `release.yml` publish it — no hand-push. First attempt failed at the publish job's checkout (`repository not found`) due to a job-level `permissions:` block dropping `contents: read`; verified via `gh api` (404) that nothing had landed, fixed `release.yml` to grant both `contents: read` + `packages: write` (`0283979`), retargeted the tag to the fixed commit, and re-ran. Second run (29425422268): `call-ci` green, `publish` green, `DbfTools.0.0.1-packtest.nupkg` pushed; pre-push assertion passed (1 nupkg, 0 snupkg, no `0.0.0`); REPO-04 minver-cli cross-check confirmed the version.
- **Task 2 (done):** Independently confirmed the package on the feed via `gh api user/packages/nuget/DbfTools/versions` → `0.0.1-packtest` (out-of-band, not the workflow's own report). This required granting the `read:packages` OAuth scope to the local `gh` CLI (human device-flow step). Confirmation (b), the authenticated `query?q=DbfTools` curl, was deliberately deferred by user decision to 06-07's in-CI AUTH steps (the PAT is not present locally).

## Task Commits

1. **Task 1: Tag v0.0.1-packtest and let the release workflow publish it (D-20)** — `0283979` (Rule 1 bugfix to `release.yml`) + tag `v0.0.1-packtest` (retargeted to `0283979` after the safe, no-version-consumed first-attempt failure).
2. **Task 2: Confirm the package is actually on the feed** — verification-only (no code commit); evidence recorded above.

## Notable deviation

The first publish attempt exposed a real bug (job-level `permissions:` replaces rather than augments the default token grant), fixed live before any immutable version was consumed. Documented in key-decisions. No plan-scope deviation.

## Notes for downstream

- `v0.0.1-packtest` and `v0.0.1-alpha` tags are both KEPT. After this branch squash-merges, the packtest tag won't be a master ancestor, so MinVer on master falls back to `v0.0.1-alpha` → `0.0.1-alpha.<height>` (expected, not `0.0.0`, guard stays green).
- 06-07's AUTH-02 real-feed restore step is now unblocked — the feed has a real package to restore.

## Self-Check: PASSED
