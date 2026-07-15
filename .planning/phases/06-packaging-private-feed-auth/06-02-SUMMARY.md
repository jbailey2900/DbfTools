---
phase: 06-packaging-private-feed-auth
plan: 02
subsystem: infra
tags: [auth, github-packages, pat, secrets, human-action]

# Dependency graph
requires: []
provides:
  - "Repository secret DBFTOOLS_READ_PAT (classic PAT, read:packages) on jbailey2900/DbfTools — human-created, cannot be minted by CI"
  - "Human-verified token validity (200 with totalHits against the query?q=DbfTools endpoint) AND falsifiability (401 with bogus credentials against the same endpoint)"
affects: [06-07-feed-auth-ci-proofs, 06-04-packsmoke-consumer, 06-06-publish-packtest-prerelease]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "read:packages-only least-privilege classic PAT stored as a REPOSITORY secret (not environment secret); validity proven against query?q=DbfTools (not index.json, which returns 200 for any credential — False-Green #6) with a bogus-credential 401 negative control"

key-files:
  created: []
  modified: []

key-decisions:
  - "Token validity was proven against the query?q=DbfTools endpoint (returns 200 with a real token, 401 with bogus) rather than index.json, which is green for any Basic Auth header and proves nothing (D-19 corrected endpoint; False-Green #6)."
  - "Scope: instructed as read:packages ONLY (least privilege, per D-18 / RESEARCH.md Pitfall 5). The human did not re-confirm the exact checkbox selection at the checkpoint (reported scope as unconfirmed). 06-07 empirically resolves whether the repo scope is additionally required and writes the answer into the README (D-22); if restore fails there for a scope reason, revisit the token scope."
  - "Classic PAT accepted despite being account-wide (a classic PAT cannot be repo-scoped, D-18) — GitHub Packages' NuGet registry accepts nothing else. Disposition is ACCEPT-and-DISCLOSE (T-06-05): the constraint is documented in the README (06-07), not optimized away."

requirements-completed: [AUTH-01, AUTH-02]

coverage:
  - id: D1
    description: "Classic read:packages PAT stored as repository secret DBFTOOLS_READ_PAT on jbailey2900/DbfTools"
    requirement: "AUTH-02"
    verification:
      - kind: other
        ref: "gh secret list --repo jbailey2900/DbfTools shows DBFTOOLS_READ_PAT (updated 2026-07-15T13:18:42Z)"
        status: pass
    human_judgment: true
  - id: D2
    description: "Token proven VALID (200 with totalHits) and FALSIFIABLE (401 with bogus credentials) against the query?q=DbfTools endpoint by the human before storage"
    requirement: "AUTH-01"
    verification:
      - kind: manual
        ref: "Human reported: 200 against query?q=DbfTools with the real token; 401 against the same endpoint with bogus credentials"
        status: pass
    human_judgment: true

# Metrics
duration: human-action
completed: 2026-07-15
status: complete
---

# Phase 6 Plan 2: GitHub read:packages PAT created and stored as DBFTOOLS_READ_PAT Summary

**A classic GitHub PAT with `read:packages` was created by the human, proven valid (HTTP 200 against `query?q=DbfTools`) and proven falsifiable (HTTP 401 with bogus credentials), and stored as the repository secret `DBFTOOLS_READ_PAT` on `jbailey2900/DbfTools`.**

## What happened

This is the one step in Phase 6 that CI structurally cannot perform — a token cannot be minted by a workflow; it must be created by a human at github.com. Scheduled in Wave 1 alongside 06-01 so the guard work proceeded in parallel.

## Human-reported checkpoint signal

- **Token type:** classic (not fine-grained — fine-grained tokens have no NuGet scope, D-18).
- **Scope:** instructed as `read:packages` only; exact checkbox selection not re-confirmed by the human (reported as `?`). See key-decisions — 06-07 resolves any scope gap empirically.
- **Expiry:** 2026-12-31. When it expires, `test` and `net48-smoke` go red for a non-code reason (D-19, accepted).
- **Validity proof:** HTTP **200** against `https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools` with the real token.
- **Falsifiability proof (negative control):** HTTP **401** against the same endpoint with `-u bogus:alsobogus`.

## Verification

- `gh secret list --repo jbailey2900/DbfTools` → `DBFTOOLS_READ_PAT` present (updated 2026-07-15T13:18:42Z).
- The token value appears in no file, no commit, no log, and no plan artifact.

## Notes for downstream plans

- **06-04 / 06-06 / 06-07** consume `DBFTOOLS_READ_PAT` for real-feed restore and the AUTH-01/AUTH-02 CI proofs.
- If 06-07's real-feed restore fails for an authorization reason, the first thing to check is whether the token needs the `repo` scope in addition to `read:packages` (RESEARCH.md Pitfall 5). Document the resolved answer in the README (D-22).

## Self-Check: PASSED
