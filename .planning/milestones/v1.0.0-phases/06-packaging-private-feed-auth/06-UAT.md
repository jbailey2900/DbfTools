---
status: complete
phase: 06-packaging-private-feed-auth
source: [06-01-SUMMARY.md, 06-02-SUMMARY.md, 06-03-SUMMARY.md, 06-04-SUMMARY.md, 06-05-SUMMARY.md, 06-06-SUMMARY.md, 06-07-SUMMARY.md, 06-08-SUMMARY.md]
started: 2026-07-15T16:41:44Z
updated: 2026-07-15T16:43:00Z
---

## Current Test

[testing complete]

## Tests

### 1. read:packages PAT stored as repository secret
expected: A classic GitHub PAT with read:packages scope exists as the repository secret DBFTOOLS_READ_PAT on jbailey2900/DbfTools; token value never committed. (AUTH-02, 06-02 D1)
result: pass

### 2. Token proven valid AND falsifiable before storage
expected: With the real token, an HTTPS GET to nuget.pkg.github.com/jbailey2900/query?q=DbfTools returns HTTP 200 with a totalHits key; with bogus credentials the same endpoint returns HTTP 401. (AUTH-01, 06-02 D2)
result: pass

### 3. CI checkout fetches full history + tags (fetch-depth: 0)
expected: Both test and net48-smoke checkout steps use fetch-depth: 0, defending against MinVer's shallow-clone 0.0.0 fail-open fallback.
result: pass
source: automated
coverage_id: 06-01-D1

### 4. REPO-04 reshaped into 7 package-correctness checks
expected: REPO-04 guard runs 7 independent checks (count/snupkg, filename shape, 0.0.0 rejection, minver-cli cross-check, nuspec metadata, zip contents, embedded-PDB determinism), reading no <Version> element.
result: pass
source: automated
coverage_id: 06-01-D2

### 5. REPO-04 guard observed RED against pre-fix csproj
expected: The guard fired RED against the real unfixed DbfTools.csproj, naming every expected pre-fix defect in one run (required falsifiability proof).
result: pass
source: automated
coverage_id: 06-01-D3

### 6. MinVer seed tag is a permanent ancestor of master
expected: Tag v0.0.1-alpha is a genuine ancestor of origin/master; MinVerMinimumMajorMinor deliberately unset.
result: pass
source: automated
coverage_id: 06-03-D1

### 7. MinVer pinned, PrivateAssets=all (zero package deps preserved)
expected: MinVer 7.0.0 under Central Package Management with PrivateAssets="all" — never enters the produced nuspec; library keeps zero package dependencies.
result: pass
source: automated
coverage_id: 06-03-D2

### 8. Deterministic build (ContinuousIntegrationBuild) wired
expected: ContinuousIntegrationBuild keyed off GITHUB_ACTIONS at the build step; embedded portable PDB with all documents normalized under /_/.
result: pass
source: automated
coverage_id: 06-03-D3

### 9. MIT license file + expression land together
expected: MIT LICENSE file plus PackageLicenseExpression=MIT; nuspec carries <license type="expression">MIT</license>.
result: pass
source: automated
coverage_id: 06-03-D4

### 10. DbfTools.csproj cleaned for MinVer packaging
expected: Hand-edited <Version> deleted, DebugType=embedded, IncludeSymbols/SymbolPackageFormat removed, PublishRepositoryUrl=true, MinVerTagPrefix=v.
result: pass
source: automated
coverage_id: 06-03-D5

### 11. Guard flips RED -> GREEN on the same PR
expected: The 06-01 guard goes from observed RED to observed GREEN across all 7 checks on the same PR.
result: pass
source: automated
coverage_id: 06-03-D6

### 12. PackSmoke net48 consumer source exists and is isolated
expected: PackSmoke net48 console source calls generic ReadDbf<T>() and asserts specific field values; never added to any solution/slnf; never matches REPO-03's tracked *.csproj pathspec.
result: pass
source: automated
coverage_id: 06-04-D1

### 13. Pack-smoke CI step restores packed nupkg on clean cache
expected: net48-smoke pack-smoke step (after net48 gate, before trim-ban) restores from packed nupkg via <clear/> nuget.config + redirected NUGET_PACKAGES, builds, runs PackSmoke.exe with explicit exit-code checks.
result: pass
source: automated
coverage_id: 06-04-D2

### 14. Pack-smoke proven RED-first on wrong expected value
expected: A deliberately-wrong expected NAME makes pack-smoke FAIL on a record-0 assertion (not a build/restore error); real value turns it GREEN.
result: pass
source: automated
coverage_id: 06-04-D3

### 15. ci.yml gains workflow_call (widening only)
expected: on: block gains workflow_call sibling; job ids test/net48-smoke unchanged and unreordered; workflow permissions stay contents: read.
result: pass
source: automated
coverage_id: 06-05-D1

### 16. release.yml wired correctly
expected: release.yml triggers on tags v*, call-ci reuses ci.yml with secrets: inherit, publish has needs:[call-ci] and no if:, packages: write scoped to publish, packs by explicit project path, pre-push nupkg assertion, no gh release create.
result: pass
source: automated
coverage_id: 06-05-D2

### 17. CI-05 proven RED-first with a real tag
expected: Tag v0.0.0-redtest1 with a broken test showed call-ci/test FAILED and publish SKIPPED; feed 404 confirms nothing was pushed; tag deleted, scratch commit reverted byte-identical, branch CI green.
result: pass
source: automated
coverage_id: 06-05-D3

### 18. Prerelease published to the real private feed end-to-end
expected: release workflow published DbfTools 0.0.1-packtest via dotnet nuget push, gated behind green call-ci — proving the publish->restore pipeline before Phase 7's v1.0.0.
result: pass
source: automated
coverage_id: 06-06-D1

### 19. Private feed no longer empty (out-of-band confirmed)
expected: gh api confirms DbfTools 0.0.1-packtest exists on the feed, independent of the workflow's own success report.
result: pass
source: automated
coverage_id: 06-06-D2

### 20. Published version derived from git tag via MinVer
expected: Artifact named DbfTools.0.0.1-packtest.nupkg exactly, cross-checked in-job by minver-cli.
result: pass
source: automated
coverage_id: 06-06-D3

### 21. AUTH-01 CI step verifies the PAT against the feed
expected: test job step (before restore/build/test) asserts DBFTOOLS_READ_PAT returns 200+totalHits against query?q=DbfTools with a bogus-credential 401 negative control.
result: pass
source: automated
coverage_id: 06-07-D1

### 22. AUTH-02 CI step restores from the real private feed
expected: net48-smoke step (after pack-smoke, before trim-ban) restores DbfTools from the real feed on a clean cache via job-local nuget.config, builds, runs PackSmoke.exe with exit-code checks.
result: pass
source: automated
coverage_id: 06-07-D2

### 23. read:packages-vs-repo scope question resolved empirically
expected: AUTH-02 restore succeeded on first attempt with the read:packages-only PAT — no repo-scope widening needed (RESEARCH.md Pitfall 5 resolved in the negative).
result: pass
source: automated
coverage_id: 06-07-D3

### 24. README documents private-feed install
expected: README "Installing from the private feed" section covers classic-PAT creation, curl -u verification against query?q=DbfTools, nuget.config template (ClearTextPassword + %ENV_VAR%), and both AUTH-03 hazards (GITHUB_TOKEN cross-repo, DPAPI-encrypted Password).
result: pass
source: automated
coverage_id: 06-08-D1

### 25. Packed nupkg carries the new README (PKG-03)
expected: Expanding a locally-built .nupkg shows its README.md contains "ClearTextPassword" and "Installing from the private feed"; CI required checks pass including the <readme> nuspec assertion.
result: pass
source: automated
coverage_id: 06-08-D2

## Summary

total: 25
passed: 25
issues: 0
pending: 0
skipped: 0
blocked: 0

## Gaps

[none yet]
