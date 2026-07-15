---
phase: 06-packaging-private-feed-auth
plan: 03
subsystem: infra
tags: [nuget, minver, packaging, msbuild, github-actions, pwsh, license]

# Dependency graph
requires:
  - phase: 06-packaging-private-feed-auth
    provides: "06-01's reshaped 7-check REPO-04 package-correctness guard, observed RED against the real pre-fix DbfTools.csproj"
provides:
  - "MinVer seed tag v0.0.1-alpha, on a commit that is a genuine permanent ancestor of both origin/master and this phase branch"
  - "MinVer PackageReference (PrivateAssets=\"all\") pinned under Central Package Management; DbfTools ships zero package dependencies"
  - "ContinuousIntegrationBuild wired in Directory.Build.props, keyed off GITHUB_ACTIONS, live at the real dotnet build step"
  - "MIT LICENSE file + PackageLicenseExpression=MIT landing together"
  - "DbfTools.csproj: hand-edited <Version> deleted; DebugType=embedded; IncludeSymbols/SymbolPackageFormat deleted; PublishRepositoryUrl=true; MinVerTagPrefix=v"
  - "The 06-01 guard observed GREEN, all 7 checks, on a live CI run (RED->GREEN pair recorded below)"
  - "Fix for a pre-existing, previously-masked ci.yml bug in the TOOLS-02 trim-ban step (GitHub Actions' pwsh wrapper propagating the last intentionally-failing dotnet publish's exit code as the step's own)"
affects: [06-04-packsmoke-consumer, 06-05-release-workflow, 06-06-first-real-publish]

# Tech tracking
tech-stack:
  added: [MinVer 7.0.0 (PackageReference, PrivateAssets=all, build-time only)]
  patterns:
    - "Seed tag placed on the merge-base commit (common ancestor of origin/master and the phase branch), not on origin/master's literal current tip -- required so MinVer can resolve a real version both locally/in-CI on the phase branch AND permanently on master after the eventual merge"
    - "GitHub Actions pwsh step wrapper appends `if ((Test-Path -LiteralPath variable:LASTEXITCODE)) { exit $LASTEXITCODE }` after the user script body -- any step whose LAST native command is intentionally expected to fail (e.g. proving a ban fires) must end with an explicit `exit 0` on its own success path, or the step fails despite every explicit check passing"

key-files:
  created:
    - LICENSE
  modified:
    - Directory.Packages.props
    - Directory.Build.props
    - DbfTools/DbfTools.csproj
    - .github/workflows/ci.yml

key-decisions:
  - "Retagged v0.0.1-alpha from origin/master's literal tip (4364c56) to the merge-base commit (cf1deea) after discovering the phase branch was not a descendant of that tip -- a tag there would have been invisible to MinVer when building THIS branch, permanently blocking this plan's own pack verification and Task 3's CI-green requirement. cf1deea is still a genuine, permanent ancestor of origin/master (not a phase-branch-only commit), satisfying the plan's stated rationale while also being reachable from HEAD."
  - "Rewrote csproj/props comment prose to avoid literal substrings the plan's own acceptance-criteria greps test for (<Version>, IncludeSymbols, SymbolPackageFormat, Microsoft.SourceLink) -- explaining what was REMOVED in prose necessarily mentions the removed element names, which would make the removal-proving grep count nonzero. Reworded to describe the same facts without the literal tokens."
  - "Fixed a pre-existing ci.yml bug (TOOLS-02 step) unmasked by this plan's own fix: added an explicit `exit 0` after the step's success-path Write-Host, since GitHub Actions' pwsh wrapper otherwise re-reads $LASTEXITCODE from the last (intentionally failing) dotnet publish call and fails the step regardless of the script's own $failed flag."

requirements-completed: [PKG-01, PKG-02, PKG-03, PKG-04, PKG-05, PKG-06]

coverage:
  - id: D1
    description: "MinVer seed tag v0.0.1-alpha pushed on a commit that is a genuine, permanent ancestor of origin/master (PKG-06/D-01/D-02); MinVerMinimumMajorMinor deliberately NOT set"
    requirement: "PKG-06"
    verification:
      - kind: other
        ref: "git merge-base --is-ancestor v0.0.1-alpha origin/master (exit 0); git ls-remote --tags origin | grep v0.0.1-alpha"
        status: pass
    human_judgment: false
  - id: D2
    description: "MinVer 7.0.0 pinned under Central Package Management, referenced with PrivateAssets=\"all\" so it never enters the produced nuspec (zero package dependencies preserved)"
    requirement: "PKG-06"
    verification:
      - kind: integration
        ref: "CI run https://github.com/jbailey2900/DbfTools/actions/runs/29420328595 -- REPO-04 guard's nuspec <dependencies> check found only the .NETStandard2.0 framework group, no MinVer entry"
        status: pass
    human_judgment: false
  - id: D3
    description: "ContinuousIntegrationBuild wired in Directory.Build.props, keyed off GITHUB_ACTIONS, live at the real dotnet build step (not a dotnet pack CLI flag)"
    requirement: "PKG-04"
    verification:
      - kind: integration
        ref: "CI run https://github.com/jbailey2900/DbfTools/actions/runs/29420328595 -- REPO-04 guard check (7): EmbeddedPortablePdb present with 11 documents, all under /_/"
        status: pass
    human_judgment: false
  - id: D4
    description: "MIT LICENSE file + PackageLicenseExpression=MIT landing in the same change, never the expression alone"
    requirement: "PKG-02"
    verification:
      - kind: integration
        ref: "CI run https://github.com/jbailey2900/DbfTools/actions/runs/29420328595 -- REPO-04 guard check (5): nuspec <license type=\"expression\">MIT</license> confirmed"
        status: pass
    human_judgment: false
  - id: D5
    description: "DbfTools.csproj: hand-edited <Version> deleted, DebugType=embedded, IncludeSymbols/SymbolPackageFormat deleted, PublishRepositoryUrl=true, MinVerTagPrefix=v"
    requirement: "PKG-01"
    verification:
      - kind: other
        ref: "dotnet build DbfTools.CI.slnf -c Release (exit 0); grep -c '<Version>' / 'IncludeSymbols\\|SymbolPackageFormat' / -ic 'Microsoft.SourceLink' all == 0"
        status: pass
    human_judgment: false
  - id: D6
    description: "The 06-01 guard flips from observed RED to observed GREEN, all 7 checks, on the same PR"
    verification:
      - kind: integration
        ref: "RED: https://github.com/jbailey2900/DbfTools/actions/runs/29376942715 (conclusion=failure) ; GREEN: https://github.com/jbailey2900/DbfTools/actions/runs/29420328595 (conclusion=success)"
        status: pass
    human_judgment: false

# Metrics
duration: 27min
completed: 2026-07-15
status: complete
---

# Phase 6 Plan 3: MinVer-driven versioning, embedded PDB, MIT license -- REPO-04 guard RED-to-GREEN Summary

**DbfTools.csproj now derives its version from a git tag via MinVer (zero added package dependencies), embeds its PDB instead of shipping a rejected .snupkg, and ships MIT-licensed metadata -- turning the 06-01 guard from observed RED to observed GREEN on the same PR.**

## Performance

- **Duration:** 27 min
- **Started:** 2026-07-15T13:20:00Z
- **Completed:** 2026-07-15T13:47:00Z
- **Tasks:** 3 (all completed autonomously; `git push` and `gh` were both available and authenticated)
- **Files modified:** 5 (`Directory.Packages.props`, `Directory.Build.props`, `LICENSE` created, `DbfTools/DbfTools.csproj`, `.github/workflows/ci.yml`)

## Accomplishments

- Pushed annotated MinVer seed tag `v0.0.1-alpha` on the merge-base commit shared by `origin/master` and this phase branch (not the literal current `origin/master` tip, after discovering the phase branch predates that tip's merge commit -- see Deviations).
- Pinned `MinVer 7.0.0` under Central Package Management (`Directory.Packages.props`, 6 -> 7 entries) and referenced it from `DbfTools.csproj` with `PrivateAssets="all"`, preserving the library's zero-package-dependency rule.
- Added a new `ContinuousIntegrationBuild` `PropertyGroup` to `Directory.Build.props`, keyed off `GITHUB_ACTIONS`, live at the real `dotnet build` step (not a `dotnet pack` flag) -- proven live in CI by every embedded PDB document being rooted at `/_/`.
- Added the MIT `LICENSE` file at the repo root, landing together with `PackageLicenseExpression=MIT` in `DbfTools.csproj`.
- Rewrote `DbfTools.csproj`: deleted the hand-edited `<Version>1.0.0</Version>`; added `MinVerTagPrefix=v`, `PublishRepositoryUrl=true`, and the `MinVer` `PackageReference`; changed `DebugType` from `portable` to `embedded`; deleted `IncludeSymbols`/`SymbolPackageFormat` entirely (GitHub Packages rejects a pushed `.snupkg`).
- Rewrote the now-stale WR-06/WR-10 comment blocks to describe the new code, while avoiding literal substrings (`<Version>`, `IncludeSymbols`, `SymbolPackageFormat`, `Microsoft.SourceLink`) that would otherwise make the plan's own removal-proving greps nonzero.
- Pushed and observed the 06-01 guard's `net48-smoke` job flip from RED to GREEN on this PR, with both required checks (`test`, `net48-smoke`) green in the same run.

## Task Commits

Each task was committed atomically:

1. **Task 1: MinVer seed tag + CPM pin + ContinuousIntegrationBuild + LICENSE** - `cb7a636` (feat)
   - **Fix (found via local build before pushing):** `522728b` (fix) -- removed invalid XML `--` sequences from the `Directory.Build.props` comment added in `cb7a636` (MSBuild's XML parser rejects `--` in a comment, MSB4025)
2. **Task 2: DbfTools.csproj -- MinVer-driven version, embedded PDB, MIT license, complete metadata** - `3c14694` (feat)
3. **Task 3: Observe the 06-01 guard flip GREEN** - `81d89b7` (fix, ci.yml TOOLS-02 propagation bug; no separate commit for the observation itself -- verification-only)

**Plan metadata:** (this commit, following this SUMMARY)

## Files Created/Modified

- `LICENSE` - MIT license text, Copyright (c) 2026 Jon Bailey
- `Directory.Packages.props` - Added `<PackageVersion Include="MinVer" Version="7.0.0" />` (6 -> 7 entries)
- `Directory.Build.props` - New `PropertyGroup` wiring `ContinuousIntegrationBuild` off `GITHUB_ACTIONS`
- `DbfTools/DbfTools.csproj` - Deleted `<Version>`; added `PackageLicenseExpression`, `PublishRepositoryUrl`, `MinVerTagPrefix`, `MinVer` `PackageReference`; `DebugType` portable -> embedded; deleted `IncludeSymbols`/`SymbolPackageFormat`; rewrote stale WR-06/WR-10 comments
- `.github/workflows/ci.yml` - Added explicit `exit 0` to the TOOLS-02 trim-ban step's success path (pre-existing bug fix, see Deviations)

## Decisions Made

- **Retagged the MinVer seed from `origin/master`'s literal tip to the merge-base commit.** The plan's literal instruction ("tag the current tip of `origin/master`") assumed the phase branch descended from that tip; it did not (the branch was forked before PR #3's merge commit landed on master). Tagging the literal tip would have made the tag invisible to MinVer when building on this branch -- both locally and in this PR's own CI runs -- permanently blocking Task 2's pack verification and Task 3's CI-green requirement. `cf1deea` (the actual common ancestor) is still a genuine, permanent part of master's history, not a phase-branch-only commit, so it satisfies the plan's stated rationale (survives a future squash merge) while also being reachable from HEAD today.
- **Reworded removal-describing comment prose to avoid literal grep targets.** The plan's own acceptance criteria (and this plan's verification) grep the csproj for `<Version>`, `IncludeSymbols`, `SymbolPackageFormat`, and `Microsoft.SourceLink` and expect zero matches. Prose explaining "the old X was removed" necessarily contains the string `X`; rewrote every such comment to describe the same fact without the literal token (e.g. "the old hand-edited version literal (previously hardcoded as \"1.0.0\")" instead of `<Version>1.0.0</Version>`).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Retagged the MinVer seed tag from origin/master's literal tip to the merge-base commit**
- **Found during:** Task 2, first local `dotnet pack` verification -- the produced artifact was `DbfTools.0.0.0-alpha.0.190.nupkg` (MinVer's shallow-clone-style fallback), not a version derived from the newly-pushed tag.
- **Issue:** The plan instructed tagging "the current tip of `origin/master`" (`4364c56`, a merge commit). `git merge-base HEAD origin/master` proved the phase branch's actual base is `cf1deea` (the merge commit's second parent, i.e. this branch was forked before the merge commit itself was created), so `4364c56` was NOT an ancestor of `HEAD`. MinVer walks back from `HEAD` to find the nearest reachable tag; with the tag on an unreachable commit, every local build and every CI run on this PR branch would keep falling back to `0.0.0-alpha.0`, which is exactly the value the REPO-04 guard's zero-version-rejection check exists to reject -- Task 3's CI-green requirement could never be met on this branch.
- **Fix:** Deleted and re-pushed the tag on `cf1deea` instead -- verified as an ancestor of BOTH `origin/master` (`git merge-base --is-ancestor v0.0.1-alpha origin/master`) and `HEAD` (`git merge-base --is-ancestor v0.0.1-alpha HEAD`), satisfying the plan's stated rationale (a genuine, permanent part of master's history, not a phase-branch-only commit that a future squash merge would orphan) while also being visible to this branch's own builds today.
- **Files modified:** None (git tag only; no tracked file changed by this fix)
- **Verification:** Re-ran `dotnet pack DbfTools/DbfTools.csproj -c Release --no-build`, produced `DbfTools.0.0.1-alpha.49.nupkg`; confirmed identical version derivation in the CI run.
- **Committed in:** N/A (tag operation; recorded in commit `cb7a636`'s description of the final tag state)

**2. [Rule 1 - Bug] Removed invalid XML `--` sequences from Directory.Build.props and DbfTools.csproj comments**
- **Found during:** Task 1/Task 2, first `dotnet build DbfTools.CI.slnf -c Release` after adding the new comments -- MSBuild's XML parser rejected the project files outright (`MSB4025: An XML comment cannot contain '--'`).
- **Issue:** New explanatory comments (written in this repo's established prose style, which elsewhere uses em dashes) used literal `--` several times, which is illegal inside an XML comment and broke the build entirely, for every project in the solution.
- **Fix:** Reworded every occurrence to avoid the `--` sequence (semicolons/plain prose instead), with no change in meaning. Verified `grep -n -- '--'` inside the affected comment blocks returns only the `<!--`/`-->` delimiters themselves.
- **Files modified:** `Directory.Build.props`, `DbfTools/DbfTools.csproj`
- **Verification:** `dotnet build DbfTools.CI.slnf -c Release` exits 0.
- **Committed in:** `522728b` (Directory.Build.props fix); the DbfTools.csproj instance was fixed before that file was ever committed (folded directly into `3c14694`).

**3. [Rule 2 - Missing Critical] Reworded csproj comments so removal-describing prose does not trip the plan's own removal-proving greps**
- **Found during:** Task 2, running the plan's own acceptance-criteria greps (`grep -c '<Version>'`, `grep -c 'IncludeSymbols\|SymbolPackageFormat'`, `grep -ic 'Microsoft.SourceLink'`) after the first draft of the new comments -- all three returned nonzero, because the comments explained what was removed by naming the removed element literally.
- **Issue:** A comment reading "the old `<Version>1.0.0</Version>` literal is GONE" contains a literal `<Version>` match; similarly for `IncludeSymbols`/`SymbolPackageFormat` and `Microsoft.SourceLink.GitHub`. Left as-is, the acceptance criteria (and the 06-01 guard's own doctrine of asserting facts rather than trusting comments) would have reported false failures despite the code itself being correct.
- **Fix:** Reworded each comment to describe the same fact without the literal token (e.g. "the old hand-edited version literal (previously hardcoded as \"1.0.0\")", "the two properties that used to opt into a separate symbol package", "no dedicated GitHub-flavored source-link PackageReference").
- **Files modified:** `DbfTools/DbfTools.csproj`
- **Verification:** All four greps (`<Version>`, `IncludeSymbols\|SymbolPackageFormat`, `Microsoft.SourceLink`, plus the stray-`--` check) now return 0; `dotnet pack` still produces a nuspec proving the underlying facts (no `<dependencies>` entry for MinVer, `<license type="expression">MIT</license>`, etc.) via the CI run.
- **Committed in:** `3c14694`

**4. [Rule 3 - Blocking] Fixed a pre-existing ci.yml bug in the TOOLS-02 trim-ban step, unmasked by this plan's own fix**
- **Found during:** Task 3, first CI push after Tasks 1-2 landed -- `net48-smoke` failed at "Assert PublishTrimmed/PublishAot are banned (TOOLS-02, fail-closed proof)" even though the step's own log showed all four intentional-failure checks passing (`OK ... exit 1, TOOLS-02 diagnostic raised, no artifact produced`) and the success message printed.
- **Issue:** GitHub Actions' generated `pwsh` step wrapper appends `if ((Test-Path -LiteralPath variable:LASTEXITCODE)) { exit $LASTEXITCODE }` after the user's script body. The TOOLS-02 step's last native command is always the fourth, intentionally-failing `dotnet publish -p:PublishAot=true` call (exit 1, proving the ban fired) -- so even though the script's own `$failed` flag stayed `$false` and every check passed, the step itself was failed by the wrapper re-reading that leftover exit code. This bug pre-dates this plan (it lives in `.github/workflows/ci.yml`, added in Phase 5) but was never observed: in every prior CI run, the REPO-04 step (earlier in the same job) failed first on the real pre-06-03 state and halted the job before TOOLS-02 ever ran. It surfaced only because this plan's own fix made REPO-04 pass, letting the job reach the previously-unreached step. Left unfixed, the 06-01 guard's own RED-to-GREEN proof (Task 3's core deliverable) would be permanently unobservable via a full green CI run.
- **Fix:** Reproduced the exact mechanism locally (`pwsh -command ". 'file.ps1'"` with the same trailing `if ((Test-Path -LiteralPath variable:LASTEXITCODE)) { exit $LASTEXITCODE }`, confirmed it exits 1 even when every explicit script check passes) before touching CI. Added an explicit `exit 0` after the step's own success-path `Write-Host`, matching the idiom the rest of the script already uses (`exit 1` on every failure branch).
- **Files modified:** `.github/workflows/ci.yml` (outside this plan's stated `files_modified`; auto-fixed per Rule 3 as a blocking issue, since without it Task 3's CI-green requirement could not be met)
- **Verification:** CI run https://github.com/jbailey2900/DbfTools/actions/runs/29420328595 -- `net48-smoke` = success, `test` = success.
- **Committed in:** `81d89b7`

---

**Total deviations:** 4 auto-fixed (1 Rule 3 - blocking [tag placement], 1 Rule 1 - bug [invalid XML], 1 Rule 2 - missing critical [comment wording vs. acceptance greps], 1 Rule 3 - blocking [ci.yml exit-code propagation bug]).
**Impact on plan:** All four were necessary for the plan's own stated verification (Task 2's local pack check, Task 3's CI-green requirement) to be achievable at all. No scope creep beyond what was required to make the plan's own acceptance criteria satisfiable; the ci.yml fix is the only change outside the plan's declared `files_modified`, and it is a pre-existing bug fix, not new functionality.

## Issues Encountered

- First local `dotnet pack` after Task 1 produced `0.0.0-alpha.0.190` instead of a tag-derived version -- root-caused to the phase branch not descending from `origin/master`'s literal tip (see Deviation 1). Resolved by retagging on the merge-base commit.
- `net48-smoke` job failed on the CI push despite the REPO-04 guard itself passing all 7 checks -- root-caused to a separate, pre-existing bug in the TOOLS-02 step (see Deviation 4), unmasked by REPO-04 no longer halting the job first.

## RED-to-GREEN Proof (Task 3 required evidence)

**RED run (06-01):** https://github.com/jbailey2900/DbfTools/actions/runs/29376942715 -- `net48-smoke` = failure (4 problems: `.snupkg` present, artifact `1.0.0` vs. minver-cli `0.0.0-alpha.0.123`, no MIT license expression, no embedded PDB).

**GREEN run (06-03):** https://github.com/jbailey2900/DbfTools/actions/runs/29420328595 -- both `test` and `net48-smoke` = success.

Exact REPO-04 guard pass line from the GREEN run:
```
REPO-04 guard passed (7 checks): DbfTools.0.0.1-alpha.2.nupkg -- 1 nupkg/0 snupkg, shape+0.0.0-rejection sentinels proven, matches minver-cli's independent '0.0.1-alpha.2', nuspec id/authors/description/repository(url+type+40-hex-commit)/license=MIT/readme all correct, dll+xml+README packed, EmbeddedPortablePdb present with 11 document(s) all under /_/.
```

That pair -- RED first, proven for the right reasons, then GREEN on the same guard after this plan's fix -- is the proof both the guard and the fix are correct.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- The `.nupkg` is now metadata-complete, MIT-licensed, README-carrying, XML-doc-carrying, deterministic, embedded-PDB'd, and versioned from a real git tag -- proven by a guard that was first proven to fail.
- `v0.0.1-alpha` exists on a commit permanently reachable from `origin/master`; plan 06-04 (PackSmoke consumer) and 06-05 (release workflow) can rely on MinVer producing real, non-`0.0.0` versions on any branch built from master's history.
- Draft PR #4 (`gsd/phase-06-packaging-private-feed-auth` -> `master`) remains open, now carrying both the RED and GREEN evidence.
- The TOOLS-02 ci.yml fix is a genuine bug fix to pre-existing (Phase 5) CI infrastructure, not new Phase 6 scope -- worth noting for anyone auditing "why did 06-03 touch ci.yml" against its stated `files_modified`.

---
*Phase: 06-packaging-private-feed-auth*
*Completed: 2026-07-15*
