---
phase: 06-packaging-private-feed-auth
plan: 07
subsystem: infra
tags: [ci, github-actions, auth, github-packages, nuget, curl, real-feed-restore]

# Dependency graph
requires:
  - phase: 06-packaging-private-feed-auth
    provides: "DBFTOOLS_READ_PAT repository secret (06-02); published DbfTools 0.0.1-packtest on the real private feed (06-06); PackSmoke consumer template + Program.cs (06-04)"
provides:
  - "AUTH-01: a `curl -u` step in the `test` job, before any MSBuild, that verifies DBFTOOLS_READ_PAT against query?q=DbfTools (200 + totalHits) with a permanent bogus-credential 401 negative control on every run"
  - "AUTH-02: a pwsh step in `net48-smoke`, after pack-smoke and before the trim-ban step, that restores DbfTools from the REAL private feed on a clean NUGET_PACKAGES cache using only the documented nuget.config + %ENV_VAR% pattern, builds, and runs PackSmoke.exe against it"
  - "Empirical, verified answer to RESEARCH.md Pitfall 5 (read:packages vs read:packages+repo scope): read:packages ALONE is sufficient for a private repo's NuGet Packages feed. 06-08 quotes this into the README."
affects: [06-08-readme-auth-docs]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Network-credential validity checks need the SAME sentinel doctrine as regex guards: a permanent bogus-credential negative control run on EVERY execution (not just proven once at landing) is what keeps a `curl -u` check falsifiable rather than merely having passed once."
    - "AUTH-01 targets GitHub Packages' SearchQueryService (query?q=DbfTools), not the service-index endpoint (index.json) -- the service index returns 200 for literally any Basic Auth header and validates nothing."
    - "A CI-job-local nuget.config, written only to a $env:RUNNER_TEMP work dir and never the repo root, is the pattern the README will document verbatim: <clear/> + ClearTextPassword + %ENV_VAR%, never a literal token."

key-files:
  created: []
  modified:
    - .github/workflows/ci.yml

key-decisions:
  - "Outcome A (self-resolved, no human checkpoint needed): AUTH-02's real-feed restore PASSED on the FIRST attempt using the read:packages-only PAT created in 06-02. No AUTHORIZATION-shaped failure occurred, so the human-action checkpoint (Task 3) required no human intervention -- the empirical finding was recorded directly per the plan's Outcome-A self-resolution instruction."
  - "Empirical finding for 06-08's README (verbatim, quotable): \"A classic PAT with read:packages alone IS sufficient to restore from a private repository's GitHub Packages NuGet feed -- verified 2026-07-15 against jbailey2900/DbfTools.\" This resolves RESEARCH.md's Pitfall 5 in the negative -- the repo scope is NOT required for this repo's private feed restore."
  - "AUTH-02's nuget.config source URL uses index.json (the NuGet v3 service index) -- correct as a SOURCE url, distinct from D-19's AUTH-01 fix which repoints only the VALIDITY-check endpoint to query?q=DbfTools. Restoring via index.json genuinely exercises the credential (NuGet's client walks the full v3 protocol), unlike a bare curl GET against it."

requirements-completed: [AUTH-01, AUTH-02]

coverage:
  - id: D1
    description: "AUTH-01 step added to the test job, positioned before Restore/Build/Test, verifying DBFTOOLS_READ_PAT against query?q=DbfTools with a 200+totalHits assertion"
    requirement: "AUTH-01"
    verification:
      - kind: other
        ref: "python3+yaml parse: step index precedes 'Restore (library + library tests)'; run body contains query?q=DbfTools, totalHits, bogus, no index.json, no set -x"
        status: pass
      - kind: integration
        ref: "CI run https://github.com/jbailey2900/DbfTools/actions/runs/29426847472 -- test job log: 'Real token: HTTP 200, totalHits key present.' then 'Negative control: bogus credentials correctly rejected with HTTP 401.' then 'AUTH-01 passed...'"
        status: pass
    human_judgment: false
  - id: D2
    description: "AUTH-02 step added to net48-smoke, positioned after pack-smoke and before the trim-ban step, restoring DbfTools from the real private feed on a clean NUGET_PACKAGES cache via a CI-job-local nuget.config (ClearTextPassword + %DBFTOOLS_READ_PAT%), then building and running PackSmoke.exe"
    requirement: "AUTH-02"
    verification:
      - kind: other
        ref: "python3+yaml parse: pack-smoke index < AUTH-02 index < trim-ban index; run body contains <clear />, ClearTextPassword, %DBFTOOLS_READ_PAT%, NUGET_PACKAGES, --configfile, 3x LASTEXITCODE checks; no Password key other than ClearTextPassword; git ls-files nuget.config/NuGet.config empty"
        status: pass
      - kind: integration
        ref: "CI run https://github.com/jbailey2900/DbfTools/actions/runs/29426847472 -- net48-smoke job log: 'Cache-isolation control passed: real-feed restore landed DbfTools 0.0.1-packtest into a previously-empty cache.' then PackSmoke's own reflection-mapping success line, then 'AUTH-02 passed: restored DbfTools 0.0.1-packtest from the REAL private feed...'"
        status: pass
    human_judgment: false
  - id: D3
    description: "The read:packages-vs-repo scope question (RESEARCH.md Pitfall 5) is resolved empirically, in the negative -- read:packages alone is sufficient"
    requirement: "AUTH-02"
    verification:
      - kind: other
        ref: "AUTH-02 restored successfully on the first attempt with the read:packages-only PAT from 06-02 -- no repo-scope widening was ever needed or performed"
        status: pass
    human_judgment: false

# Metrics
duration: ~25min
completed: 2026-07-15
status: complete
---

# Phase 6 Plan 7: AUTH-01/AUTH-02 feed-auth CI proofs -- Outcome A (read:packages alone is sufficient) Summary

**The `curl -u` token-validity check (AUTH-01, with a permanent bogus-credential 401 negative control) and the real-feed restore + net48 build/run (AUTH-02) both landed in CI and went green on the first live run -- empirically proving a `read:packages`-only classic PAT is sufficient to restore from this private repo's GitHub Packages feed, closing RESEARCH.md's Pitfall 5.**

## What happened

Task 1 added a bash step to the `test` job (before any MSBuild) that curls
`https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools` with the real `DBFTOOLS_READ_PAT`
secret, asserting HTTP 200 and a `totalHits` key in the body, then repeats the call with
deliberately bogus credentials and asserts HTTP 401 -- a permanent negative control proving the
check is falsifiable on every single run, not just once at landing.

Task 2 added a pwsh step to `net48-smoke` (after the 06-04 pack-smoke step, before the trim-ban
step which must stay last) that materializes the same `PackSmoke` consumer into a fresh work dir,
writes a CI-job-local `nuget.config` (`<clear/>` + `ClearTextPassword` + the literal
`%DBFTOOLS_READ_PAT%`, never a real token, never committed to the repo), redirects
`NUGET_PACKAGES` to a fresh cache dir, restores against the REAL private feed, builds, and runs
`PackSmoke.exe`.

Task 3 (the conditional human-action checkpoint) resolved to **Outcome A** without any human
step: AUTH-02 restored successfully against the real feed on the very first CI run using the
`read:packages`-only PAT created in 06-02. Per the plan's directive, Outcome A is self-resolved
by the executor -- there was nothing for a human to do, so no checkpoint was surfaced.

## CI Evidence (run 29426847472)

Run: https://github.com/jbailey2900/DbfTools/actions/runs/29426847472 -- `test`: success,
`net48-smoke`: success.

**AUTH-01 (test job):**
```
Real token: HTTP 200, totalHits key present.
Negative control: bogus credentials correctly rejected with HTTP 401.
AUTH-01 passed: token is valid (200 + totalHits) and the check is proven falsifiable (401 on bogus creds).
```

**AUTH-02 (net48-smoke job):**
```
Materialize step verified: all 3 files present at D:\a\_temp\realfeed-work.
  Restored D:\a\_temp\realfeed-work\PackSmoke.csproj (in 1.03 sec).
  PackSmoke -> D:\a\_temp\realfeed-work\bin\Release\net48\PackSmoke.exe
Build succeeded.
Cache-isolation control passed: real-feed restore landed DbfTools 0.0.1-packtest into a previously-empty cache.
PackSmoke: ReadDbf<T>() reflection-by-name mapping survived packaging -- restored DbfTools as a real net48 PackageReference and read correct field values from smoke.dbf.
AUTH-02 passed: restored DbfTools 0.0.1-packtest from the REAL private feed on a cache that was empty, using ONLY the documented nuget.config + %ENV_VAR% pattern, then built and RAN as net48 and read correct field values.
```

Resolved package version: **0.0.1-packtest** (the version published by 06-06).

## Outcome A/B Finding (verbatim for 06-08's README)

**Outcome A.** AUTH-02's restore PASSED on the first attempt with a `read:packages`-only PAT.

> "A classic PAT with `read:packages` alone IS sufficient to restore from a private repository's
> GitHub Packages NuGet feed -- verified 2026-07-15 against jbailey2900/DbfTools."

No `repo` scope widening was ever needed or performed. This resolves RESEARCH.md's Pitfall 5 in
the negative and empirically confirms least privilege is sufficient for this use case.

## Task Commits

1. **Task 1: AUTH-01 -- `curl -u` token-validity check with a permanent bogus-credential negative control** -- `2c18b29` (feat)
2. **Task 2: AUTH-02 -- real-feed restore + net48 build + run on a clean cache** -- `45c3cb9` (feat)
3. **Task 3: checkpoint (Outcome A, self-resolved)** -- no code commit; verification-only, evidence recorded above.

**Plan metadata:** (this commit, following this SUMMARY)

## Files Modified

- `.github/workflows/ci.yml` -- AUTH-01 step added to the `test` job (before `Restore (library +
  library tests)`); AUTH-02 step added to `net48-smoke` (after `Pack-smoke: net48 consumer
  restores the packed nupkg (COMPAT-04)`, before `Assert PublishTrimmed/PublishAot are banned`).

## Deviations from Plan

None -- plan executed exactly as written. Outcome A was the first branch the plan's own
checkpoint directive anticipated, and it is the branch that occurred; no `repo`-scope widening,
no token re-storage, no re-run of a failed job was needed.

## Threat Flags

None -- both new steps operate exactly within the phase's existing threat register (T-06-27
through T-06-32); no new network endpoint, auth path, or trust boundary was introduced beyond
what the plan's own threat model already covers.

## Notes for downstream

- **06-08** quotes the Outcome A finding verbatim into `README.md`'s auth section, alongside the
  D-18 disclosure that a classic PAT cannot be repo-scoped and is therefore account-wide even at
  `read:packages` alone.
- Both AUTH-01 and AUTH-02 now run on every PR against `master`, not only at release time --
  their first-ever real execution did not sit next to an irreversible `nuget push`, and both are
  proven falsifiable/non-vacuous by the negative control (AUTH-01) and the cache-isolation
  positive control (AUTH-02).
- `DBFTOOLS_READ_PAT` expires 2026-12-31 (per 06-02); when it does, both `test` and `net48-smoke`
  -- both REQUIRED checks -- will go red for a reason that has nothing to do with the code. This
  is the accepted cost of D-19, documented in the ci.yml comments above both new steps.

## Self-Check: PASSED
