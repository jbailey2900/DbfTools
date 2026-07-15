---
phase: 06-packaging-private-feed-auth
plan: 08
subsystem: docs
tags: [readme, github-packages, nuget, auth, documentation, packaging]

# Dependency graph
requires:
  - phase: 06-packaging-private-feed-auth
    provides: "06-07's empirical read:packages-only-is-sufficient finding; 06-07's AUTH-02 CI-job-local nuget.config pattern (<clear/> + ClearTextPassword + %DBFTOOLS_READ_PAT%); 06-02's PAT-creation/scope constraints (D-18); Phase 5's PackageReadmeFile wiring (WR-06)"
provides:
  - "README.md '## Installing from the private feed' section — the single documentation surface a Crossbow (or any) consumer needs to restore DbfTools from the private GitHub Packages feed"
  - "Both AUTH-03 silent-failure hazards documented plainly: GITHUB_TOKEN cannot restore cross-repo; machine-encrypted nuget.config Password key is Windows-DPAPI-only and fails silently elsewhere"
  - "The classic-PAT account-wide blast radius (D-18) disclosed as a stated constraint, not optimized away"
  - "06-07's empirical scope finding (read:packages alone sufficient, verified 2026-07-15) quoted verbatim into a citable, dated location"
  - "Confirmed: this README content is what actually ships inside the .nupkg (PKG-03) — proven by expanding a locally-packed .nupkg, not merely asserted from the PackageReadmeFile property"
affects: []

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Auth documentation lives in exactly one file (README.md, shipped inside the .nupkg) rather than a separate docs/ file — no cross-link maintenance, no hop for a reader who just wants to install the package (D-22)"
    - "Verification instructions point at GitHub Packages' SearchQueryService (query?q=DbfTools) and explicitly warn against the service-index endpoint (index.json), which returns 200 for any Basic-Auth header regardless of validity"

key-files:
  created: []
  modified:
    - README.md

key-decisions:
  - "README nuget.config template lifted verbatim (structure and key names) from 06-07's AUTH-02 CI-job-local nuget.config so the two documents cannot drift — both use <clear/>, ClearTextPassword, and the literal %DBFTOOLS_READ_PAT% env-var reference, never a real token."
  - "Placeholder <your-username> and <your-token> used in the curl/nuget.config examples rather than a literal account name repeated from other planning artifacts, keeping the README generically reusable by any consumer without implying a shared identity."
  - "No docs/PACKAGE-AUTH.md created; no repo-root nuget.config added — both explicit plan prohibitions honored (D-22, D-21)."

requirements-completed: [AUTH-03, PKG-03]

coverage:
  - id: D1
    description: "README.md '## Installing from the private feed' section documents PAT creation (classic-only), the curl -u verification against query?q=DbfTools (not index.json), the nuget.config template (ClearTextPassword + %ENV_VAR%), and both AUTH-03 hazards (GITHUB_TOKEN cross-repo, DPAPI-encrypted Password key)"
    requirement: "AUTH-03"
    verification:
      - kind: other
        ref: "grep -c against README.md: ClearTextPassword=3, query?q=DbfTools=2, GITHUB_TOKEN=2, DPAPI=1, classic=6, fine-grained=2, <clear />=1, %DBFTOOLS_READ_PAT%=1 — all required strings present"
        status: pass
      - kind: other
        ref: "git ls-files docs/PACKAGE-AUTH.md and git ls-files nuget.config NuGet.config both return empty — no separate doc, no repo-root nuget.config"
        status: pass
    human_judgment: false
  - id: D2
    description: "The packed .nupkg carries the new README content (PKG-03) — proven by expanding a locally-built .nupkg and asserting on its README.md entry"
    requirement: "PKG-03"
    verification:
      - kind: other
        ref: "dotnet pack DbfTools/DbfTools.csproj -c Release, then python3 zipfile inspection of the resulting .nupkg's README.md entry: contains both 'ClearTextPassword' and 'Installing from the private feed' — printed 'README shipped in nupkg OK'"
        status: pass
      - kind: integration
        ref: "CI run https://github.com/jbailey2900/DbfTools/actions/runs/29427788505 — both required checks (test, net48-smoke) concluded success, including the REPO-04 guard's <readme> nuspec assertion and the AUTH-01/AUTH-02 steps from 06-07"
        status: pass
    human_judgment: false

# Metrics
duration: ~5min
completed: 2026-07-15
status: complete
---

# Phase 6 Plan 8: Private-feed auth README documentation Summary

**README.md's 10-byte stub replaced with a `## Installing from the private feed` section documenting classic-PAT-only creation, the `query?q=DbfTools` verification (not `index.json`), the verbatim `ClearTextPassword` + `%ENV_VAR%` nuget.config template, and both AUTH-03 silent-failure hazards — all of it shipping inside the `.nupkg`.**

## Performance

- **Duration:** ~5 min
- **Started:** 2026-07-15T15:20:38Z
- **Completed:** 2026-07-15T15:25:49Z
- **Tasks:** 2
- **Files modified:** 1

## Accomplishments

- Wrote the `## Installing from the private feed` README section covering: what's required, classic-PAT-only creation (fine-grained tokens have no NuGet scope), the account-wide PAT blast-radius disclosure, `curl -u` verification against `query?q=DbfTools` with an explicit warning against `index.json` (200 for any credential), the `nuget.config` template, and both AUTH-03 hazards (`GITHUB_TOKEN` cross-repo restore failure; DPAPI-encrypted `Password` key silent failure on non-origin machines).
- Quoted 06-07's empirical, dated finding verbatim: "A classic PAT with `read:packages` alone IS sufficient to restore from a private repository's GitHub Packages NuGet feed — verified 2026-07-15 against jbailey2900/DbfTools."
- Verified locally that the new content actually ships inside the packed `.nupkg` (not just wired via `PackageReadmeFile`) by packing and inspecting the zip contents.
- Pushed and confirmed a full green CI run (both `test` and `net48-smoke`) with the new README committed, including the 06-01 guard's nuspec `<readme>` assertion and 06-07's AUTH-01/AUTH-02 steps.

## Task Commits

Each task was committed atomically:

1. **Task 1: README.md — the private-feed auth section (AUTH-03, D-22)** - `a0284b8` (docs)
2. **Task 2: Confirm the README ships inside the package (PKG-03)** - no code commit (verification-only: local pack/inspect + CI push confirmation against Task 1's commit)

**Plan metadata:** (this commit, following this SUMMARY)

## Files Created/Modified

- `README.md` - Added `## Installing from the private feed` section (94 lines) documenting classic-PAT-only auth, the `query?q=DbfTools` verification pattern, the `nuget.config` template, and both AUTH-03 hazards.

## Decisions Made

- Reused 06-07's AUTH-02 CI-job-local `nuget.config` structure verbatim (key names, `<clear/>` ordering) so the README template and the CI-proven pattern cannot drift apart.
- Used generic `<your-username>`/`<your-token>` placeholders in the curl/nuget.config examples rather than repeating a literal account name, keeping the doc reusable and avoiding anything resembling a real credential.
- Honored both plan prohibitions: no `docs/PACKAGE-AUTH.md` created, no repo-root `nuget.config` added.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

None.

## User Setup Required

None - no external service configuration required. (The README itself documents what a *consumer* must set up, but no action is required from this plan's executor beyond what was already done — `DBFTOOLS_READ_PAT` already exists as a repository secret per 06-02.)

## Next Phase Readiness

- This was the final plan (7 of 7 waves) in Phase 6 (packaging-private-feed-auth). All packaging, CI, and auth-documentation requirements for the phase are now complete.
- Phase 6's roadmap criteria are satisfied: the package publishes on tag, restores from the real private feed under CI-verified auth (06-07), and the auth story is documented plainly enough for a fresh-machine consumer to follow without asking a question (this plan).
- Carry-forward for Phase 7 (per PROJECT.md/STATE.md): DOCS-01/DOCS-02 migration notes — Crossbow's `using DbfToolsNet` → `using DbfTools` namespace change, and Defect B's consumer-visible behavior change — are explicitly NOT covered by this README section (by design; this plan is auth-only).
- No blockers.

---
*Phase: 06-packaging-private-feed-auth*
*Completed: 2026-07-15*
