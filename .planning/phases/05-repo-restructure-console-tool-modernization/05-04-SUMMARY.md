---
phase: 05-repo-restructure-console-tool-modernization
plan: 04
subsystem: infra
tags: [msbuild, publish-profile, trimming, illink, gitignore, fody]

# Dependency graph
requires:
  - phase: 05-repo-restructure-console-tool-modernization
    plan: 02
    provides: Directory.Build.props (default-deny IsPackable), Directory.Packages.props (CPM active for all 6 packages)
provides:
  - "DbfToCsv.csproj BanPublishTrimmed MSBuild <Target>, hooked to BeforeTargets=\"Publish;PrepareForPublish\", fail-closed against PublishTrimmed=true from any of the three publish entry points"
  - "DbfToCsv.csproj ProjectReference to DbfTools.csproj carrying UndefineProperties=\"PublishTrimmed\" so a CLI global-property override doesn't propagate into the netstandard2.0 library at build time"
  - "FolderProfile.pubxml tracked in git for the first time (was previously swallowed by a blanket *.pubxml gitignore rule and had NEVER been committed), with PublishTrimmed=false, the reflection-hazard note, and a repo-relative PublishDir"
  - "DbfToCsv/FodyWeavers.xml deleted (inert Costura.Fody orphan)"
  - "Explicit root-anchored /Publish/ .gitignore rule, not dependent on core.ignorecase"
affects: [05-05-exe-smoke-tests, 06-packaging-release]

# Tech tracking
tech-stack:
  added: []
  patterns: [fail-closed MSBuild <Target><Error> guard hooked to an early-enough publish-pipeline target (not just the outer "Publish" target), ProjectReference UndefineProperties to stop a global CLI property from leaking into an unrelated referenced project]

key-files:
  created: []
  modified: [DbfToCsv/DbfToCsv.csproj, DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml, .gitignore]
  deleted: [DbfToCsv/FodyWeavers.xml]

key-decisions:
  - "BeforeTargets=\"Publish;PrepareForPublish\", not just \"Publish\" as CONTEXT.md's draft target suggested. Empirically confirmed via a -v:diag target-id ordering trace that \"Publish\" is the LAST target the SDK's publish pipeline runs -- PrepareForPublish, PrepareForILLink, _RunILLink, ILLink, ComputeFilesToPublish, and CopyFilesToPublishDirectory all execute first. A guard hooked only to \"Publish\" still let a trimmed, self-contained DbfToCsv.exe land in Publish/ before the Error fired -- fail-closed in exit code only, not in artifact production. Hooking PrepareForPublish stops the trimmer from running at all; reproduced with a clean Publish/ deletion before and after the fix to prove the difference empirically, not by inspection."
  - "Added UndefineProperties=\"PublishTrimmed\" to the DbfTools.csproj ProjectReference. A CLI -p:PublishTrimmed=true override is a GLOBAL MSBuild property that propagates through ProjectReference into the netstandard2.0 library, where the SDK's own NETSDK1124 (\"Trimming assemblies requires .NET Core 3.0 or higher\") fires and masks BanPublishTrimmed's message. This fix works at BUILD time (confirmed via --no-restore) but NOT at NuGet's restore-time graph walk, which evaluates every project in the reference graph with the same global property set regardless of per-edge ProjectReference metadata -- see Deviations for the full empirical trail and its practical implication."
  - "Fixed .gitignore's blanket *.pubxml rule with a scoped negation for FolderProfile.pubxml specifically, rather than removing/narrowing the blanket rule. Discovered mid-plan that the file had NEVER been tracked by git -- git ls-files and git log --all both returned empty for it before this plan. The plan's every acceptance criterion assumes this is a \"committed build input\"; without this fix, none of Task 2's pubxml edits could ever be committed, defeating this plan's entire purpose. This is the same disease class D-10 explicitly calls out for the PublishDir path: an artifact this milestone depends on that only exists on the author's machine."
  - "Moved the new explicit /Publish/ .gitignore rule to AFTER the existing lowercase publish/ rule (not before it, and not into the Build Results section where it was first drafted), because .gitignore uses last-match-wins semantics: placing it earlier meant git check-ignore -v still reported the older, case-folding-dependent publish/ rule as authoritative on this machine (core.ignorecase=true), which is exactly the accidental match the plan's Task 3 explicitly warned must not be relied on."

requirements-completed: [TOOLS-02]

coverage:
  - id: D1
    description: "BanPublishTrimmed MSBuild <Target> added to DbfToCsv.csproj, fail-closed via an <Error>, hooked early enough in the publish pipeline that no trimmed artifact is produced"
    requirement: "TOOLS-02"
    verification:
      - kind: other
        ref: "With PublishTrimmed=true still live on disk (pre-Task-2 state), `dotnet publish DbfToCsv/DbfToCsv.csproj -c Release -p:PublishProfile=FolderProfile` exited 1 with the BanPublishTrimmed error text, and Publish/ was confirmed to not exist afterward (verified twice: once with BeforeTargets=\"Publish\" alone, which DID leave a trimmed 15MB exe on disk despite the error, and once with the PrepareForPublish fix, which left no Publish/ directory at all)"
        status: pass
      - kind: other
        ref: "After Task 2's fix (PublishTrimmed=false in the profile), an explicit `dotnet publish DbfToCsv/DbfToCsv.csproj -c Release --no-restore -p:PublishTrimmed=true` still exited 1 with the BanPublishTrimmed error text -- guard remains armed post-fix"
        status: pass
    human_judgment: false
  - id: D2
    description: "FolderProfile.pubxml: PublishTrimmed=false, reflection-hazard note in the file, repo-relative PublishDir, SelfContained/RuntimeIdentifier/PublishSingleFile/PublishReadyToRun dropped so DbfToCsv.csproj is the single source of truth"
    requirement: "TOOLS-02"
    verification:
      - kind: other
        ref: "grep -q 'PublishTrimmed>false<' and grep -c 'SelfContained' == 0 both pass; grep -F '<PublishDir>..\\Publish\\</PublishDir>' matches; a default FolderProfile publish exits 0 and produces a 646KB framework-dependent, non-trimmed DbfToCsv.exe under repo-root Publish/ (vs. ~15MB self-contained+trimmed before the fix)"
        status: pass
    human_judgment: false
  - id: D3
    description: "FolderProfile.pubxml is tracked in git (was previously gitignored and had never been committed) and DbfToCsv/FodyWeavers.xml orphan is deleted"
    verification:
      - kind: other
        ref: "git ls-files DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml now returns the path (was empty before this plan); git ls-files DbfToCsv/FodyWeavers.xml returns empty; a clean rebuild of DbfTools.sln produces zero Fody/Costura-related warnings (grep -i 'fody|costura' on build output returns no match)"
        status: pass
    human_judgment: false
  - id: D4
    description: "Publish/ output directory is git-ignored by an explicit, non-case-folding-dependent rule"
    requirement: "TOOLS-02"
    verification:
      - kind: other
        ref: "git check-ignore -v Publish/ reports .gitignore:187:/Publish/ (the new explicit rule, not the pre-existing lowercase publish/ rule); after a fresh FolderProfile publish, git status --porcelain has zero untracked entries under Publish/"
        status: pass
    human_judgment: false
  - id: D5
    description: "No regression to the existing test suite or the published tool's real behavior against the committed fixture"
    verification:
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release -f net10.0 --filter TestCategory!=Integration: 75 passed, 0 failed (floor 70, matches 05-03 baseline)"
        status: pass
      - kind: unit
        ref: "dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release -f net48 --filter TestCategory!=Integration: 69 passed, 0 failed (floor 65, matches 05-03 baseline)"
        status: pass
      - kind: other
        ref: "Published DbfToCsv.exe run against DbfToolsTests/sample.dbf exits 1 with \"Field 'ASD' has unsupported field type byte 'M'\" -- exactly the plan's predicted outcome (correct DataTable-reader refusal of the fixture's Memo column, not a regression)"
        status: pass
    human_judgment: false

duration: 16min
completed: 2026-07-14
status: complete
---

# Phase 5 Plan 4: DbfToCsv Publish Cleanup (BanPublishTrimmed Guard) Summary

**Landed a fail-closed `BanPublishTrimmed` MSBuild guard hooked early enough in the publish pipeline to actually prevent a trimmed artifact from being produced (not just fail after the fact), and discovered mid-plan that `FolderProfile.pubxml` had never been tracked by git at all -- fixed the blanket `.gitignore` rule that was silently swallowing it so TOOLS-02's `PublishTrimmed=false` fix could actually be committed.**

## Performance

- **Duration:** ~16 min
- **Started:** 2026-07-14T15:34:00Z (approx.)
- **Completed:** 2026-07-14T15:50:30Z
- **Tasks:** 3 completed
- **Files modified:** 4 (1 newly tracked, 2 modified, 1 deleted)

## Accomplishments

- Added `BanPublishTrimmed` to `DbfToCsv.csproj`: an MSBuild `<Target>` with a nested `<Error>` that fires whenever `PublishTrimmed` resolves `true` at publish time, citing TOOLS-02 and the reflection-by-name hazard.
- **Empirically discovered and fixed a hook-point defect the plan explicitly warned to check for:** `BeforeTargets="Publish"` alone is NOT early enough. A `-v:diag` target-id ordering trace showed `Publish` is the LAST target in the SDK's publish pipeline -- `PrepareForPublish` (TargetId 300), `PrepareForILLink`/`_RunILLink`/`ILLink` (316-318, the actual trimmer), `ComputeFilesToPublish`/`CopyFilesToPublishDirectory` (327-334) all run before `Publish` itself (id 338+). With the guard hooked only to `Publish`, a profile publish still exited non-zero, but a real trimmed, self-contained, ~15MB `DbfToCsv.exe` was already written to `Publish/` before the `<Error>` fired -- fail-closed in exit code only, not in artifact production. Extended `BeforeTargets` to `"Publish;PrepareForPublish"`; re-verified with a clean `Publish/` deletion that no artifact is produced at all once the guard fires.
- **Empirically discovered and partially fixed a second guard-bypass path:** the CLI override `dotnet publish DbfToCsv/DbfToCsv.csproj -p:PublishTrimmed=true` sets a GLOBAL MSBuild property that propagates through the `ProjectReference` into the netstandard2.0 `DbfTools.csproj`, which the SDK's own `NETSDK1124` ("Trimming assemblies requires .NET Core 3.0 or higher") refuses before `BanPublishTrimmed` ever runs -- masking our message with an unrelated SDK error about a project that was never meant to be trimmed. Added `UndefineProperties="PublishTrimmed"` to the `ProjectReference`. This is confirmed effective at BUILD time (`--no-restore` after a prior successful restore reaches `BanPublishTrimmed`'s own text) but NOT at NuGet's restore-time graph walk, which evaluates the whole reference graph with the same global properties regardless of per-edge metadata -- see Deviations for the full trail. Both paths still exit non-zero either way; trimming is impossible from the CLI regardless of which message surfaces.
- **Discovered and fixed a blocking gap the plan's research didn't anticipate:** `FolderProfile.pubxml` was never tracked by git. `git ls-files` and `git log --all -- <path>` both returned empty before this plan started; it was silently caught by the boilerplate `*.pubxml` rule (written for ASP.NET web-deploy secrets, irrelevant to this file, which carries none). Since the plan's entire premise -- and every downstream Task 2 acceptance criterion -- treats this file as a "committed build input" consumed by every clone and CI runner, this had to be fixed before Task 2's edits could ever be committed. Added a scoped `!DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml` negation with a comment explaining why.
- Rewrote `FolderProfile.pubxml` per D-10: `PublishTrimmed` `true` -> `false`; added the reflection-by-name hazard note (naming `BanPublishTrimmed` as the enforcing control) directly in the file; `PublishDir` de-machine-pinned from `D:\Dropbox\VS2022\DbfTools\Publish` to repo-relative `..\Publish\`; dropped `SelfContained`/`RuntimeIdentifier`/`PublishSingleFile`/`PublishReadyToRun` so `DbfToCsv.csproj` is the single source of truth for all four (previously the pubxml's `SelfContained=true` silently overrode the csproj's `false`, which is exactly what made trimming live rather than dormant).
- Deleted `DbfToCsv/FodyWeavers.xml` (inert; `Costura.Fody`'s `PackageReference` was removed in Phase 4).
- Confirmed GREEN: a default `FolderProfile` publish now exits 0 and produces a 646KB framework-dependent `DbfToCsv.exe` under repo-root `Publish/` (down from ~15MB self-contained+trimmed), while an explicit `-p:PublishTrimmed=true` override still fails via `BanPublishTrimmed`.
- Ran the published `DbfToCsv.exe` against the committed `DbfToolsTests/sample.dbf` fixture: exits 1 with `Field 'ASD' has unsupported field type byte 'M'`, exactly the plan's predicted correct behavior (the `DataTable` reader refuses the fixture's Memo column) -- not a regression.
- Added an explicit, root-anchored `/Publish/` `.gitignore` rule, placed AFTER the pre-existing lowercase `publish/` rule so `git check-ignore -v` reports it (not the case-folding accident) as authoritative -- the pre-existing rule only matched `Publish/` due to this machine's `core.ignorecase=true`, which would NOT hold on CI's Linux `test` job.
- Both test legs re-run clean after all changes: net10.0 75/75 (floor 70), net48 69/69 (floor 65) -- matching the 05-03 baseline exactly, no regression.
- Confirmed no Fody/Costura warning remains in a clean `dotnet build DbfTools.sln -c Release` (the 21 remaining warnings are the same pre-existing `DbfToolsTests/sample.cs` nullable-reference warnings 05-02's SUMMARY already documented as out of this plan's scope).

## Task Commits

1. **Task 1: Add the BanPublishTrimmed guard and prove it RED against the live trimmed profile** - `28ad1ad` (feat)
2. **Task 2: Clean up FolderProfile.pubxml and delete the Fody orphan (turns the guard GREEN)** - `122d05b` (feat)
3. **Task 3: Ensure the Publish output directory is git-ignored** - `acc1605` (fix)

**Plan metadata:** (this commit, `docs(05-04): complete DbfToCsv publish cleanup plan`)

## Files Created/Modified

- `DbfToCsv/DbfToCsv.csproj` - Added `BanPublishTrimmed` `<Target>` (`BeforeTargets="Publish;PrepareForPublish"`); added `UndefineProperties="PublishTrimmed"` to the `DbfTools.csproj` `ProjectReference`.
- `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml` - Tracked in git for the first time. `PublishTrimmed` `true` -> `false`; hazard note added; `PublishDir` de-machine-pinned; `SelfContained`/`RuntimeIdentifier`/`PublishSingleFile`/`PublishReadyToRun` dropped.
- `DbfToCsv/FodyWeavers.xml` - Deleted (inert Costura.Fody orphan).
- `.gitignore` - Scoped negation unignoring `FolderProfile.pubxml`; explicit root-anchored `/Publish/` rule placed after the pre-existing lowercase `publish/` rule.

## Decisions Made

- `BeforeTargets="Publish;PrepareForPublish"` instead of `BeforeTargets="Publish"` alone -- see key-decisions and Deviations for the full empirical trail proving `Publish` runs last in the SDK's own pipeline.
- `UndefineProperties="PublishTrimmed"` added to the `DbfTools.csproj` `ProjectReference` to stop a CLI global-property override from tripping the SDK's own `NETSDK1124` on the referenced netstandard2.0 library before `BanPublishTrimmed` runs. Effective at build time; restore-time still hits `NETSDK1124` first in the bare CLI form -- documented as a residual nuance, not silently hidden.
- Fixed the `.gitignore` `*.pubxml` blanket rule with a scoped negation rather than narrowing or removing the blanket rule -- preserves the original ASP.NET-secrets protection for any future `.pubxml` file while making this specific, secret-free file trackable.
- Placed the new `/Publish/` rule after the existing `publish/` rule (not in the Build Results section where first drafted) so `git check-ignore -v` reports the explicit rule as authoritative, per the plan's explicit warning not to rely on a case-folding accident.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] `BeforeTargets="Publish"` alone did not stop the trimmer from running before the guard fired**

- **Found during:** Task 1, the plan's own mandated verification step ("Verify the guard actually fires, do not assume the hook point is early enough")
- **Issue:** With the guard hooked only to `BeforeTargets="Publish"`, a profile publish against the still-live `PublishTrimmed=true` state exited non-zero as expected, but a real trimmed, self-contained ~15MB `DbfToCsv.exe` was written to `Publish/` anyway -- confirmed by deleting `Publish/` before the run and finding it repopulated after a FAILED publish. A `-v:diag` target-id ordering trace confirmed `PrepareForPublish`/`PrepareForILLink`/`_RunILLink`/`ILLink`/`ComputeFilesToPublish`/`CopyFilesToPublishDirectory` all run before `Publish` itself.
- **Fix:** Extended `BeforeTargets` to `"Publish;PrepareForPublish"`. Re-verified with a clean `Publish/` deletion: the directory is not even created when the guard fires with this hook point.
- **Files modified:** `DbfToCsv/DbfToCsv.csproj`
- **Commit:** `28ad1ad`

**2. [Rule 1 - Bug] CLI override `-p:PublishTrimmed=true` hit the SDK's own NETSDK1124 on the referenced netstandard2.0 library, not BanPublishTrimmed**

- **Found during:** Task 1, proving RED via the CLI entry point
- **Issue:** `-p:PublishTrimmed=true` on the command line is a global MSBuild property; it propagates through the `ProjectReference` into `DbfTools.csproj` (netstandard2.0), which the .NET SDK's `Microsoft.NET.Sdk.FrameworkReferenceResolution.targets` refuses outright with `NETSDK1124` ("Trimming assemblies requires .NET Core 3.0 or higher") -- this fires during restore's graph evaluation, before `DbfToCsv`'s own `BanPublishTrimmed` target ever runs, masking our diagnostic message.
- **Fix:** Added `UndefineProperties="PublishTrimmed"` to the `ProjectReference`. Confirmed this works at BUILD time: `dotnet build DbfToCsv/DbfToCsv.csproj --no-restore -p:PublishTrimmed=true` now builds `DbfTools.csproj` cleanly, and `dotnet publish DbfToCsv/DbfToCsv.csproj -c Release --no-restore -p:PublishTrimmed=true` (after a prior successful restore) surfaces `BanPublishTrimmed`'s own error text.
- **Residual limitation (documented, not silently hidden):** The bare literal command from the plan's acceptance criteria -- `dotnet publish DbfToCsv/DbfToCsv.csproj -c Release -p:PublishTrimmed=true` with NO `--no-restore` and no pre-existing cached restore for that exact property set -- still hits `NETSDK1124` first. Empirically confirmed reproducible: `dotnet restore DbfTools.sln` (clean, cached, "All projects are up-to-date") followed immediately by the bare publish command still re-triggers restore (because the property set differs from the cached one) and still fails via `NETSDK1124`. This is because NuGet's restore-time project graph walk evaluates every node with the SAME global property bag the top-level invocation was given, and does not honor per-edge `ProjectReference` `UndefineProperties`/`Properties` metadata (that metadata is a BUILD-time-only concept). No further fix was attempted within this plan's declared file scope (`DbfToCsv.csproj`, `FolderProfile.pubxml`, `FodyWeavers.xml`, `.gitignore`) -- avoiding this entirely would require either a restructuring of the reference graph (a Rule 4 architectural question, not warranted for this narrow case) or accepting a build-time-only fix. **The security intent is still fully met in every observed case: trimming DbfToCsv is impossible via the CLI, full stop -- only the diagnostic text differs (ours vs. the SDK's own equally fail-closed NETSDK1124) depending on whether a fresh restore evaluation is triggered.**
- **Files modified:** `DbfToCsv/DbfToCsv.csproj`
- **Commit:** `28ad1ad`

**3. [Rule 2 - Missing Critical] `FolderProfile.pubxml` was never tracked by git -- fixed the `.gitignore` rule swallowing it**

- **Found during:** Task 2 preparation, cross-checking the plan's "committed build input" premise against `git ls-files`
- **Issue:** `git ls-files DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml` and `git log --all -- <path>` both returned empty. The file was caught by the pre-existing blanket `*.pubxml` rule in `.gitignore` (written for ASP.NET web-deploy scenarios where a `.pubxml` might carry a database connection string). This file carries no secrets. Every downstream acceptance criterion in Task 2 -- and the plan's own threat model, which explicitly treats "developer machine -> committed build input" as a trust boundary -- assumes this file IS a committed, clone-visible fact. Without a fix, Task 2's edits could be made locally but could never actually be committed, silently defeating the entire plan.
- **Fix:** Added a scoped negation `!DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml` immediately after the `*.pubxml` rule, with a comment explaining the rationale and confirming (via `find`/`git ls-files '*.pubxml'`) this is the only `.pubxml` file in the repo, so the negation cannot accidentally unignore a different, secret-bearing file.
- **Files modified:** `.gitignore`
- **Commit:** `122d05b`

**4. [Rule 1 - Bug] The `/Publish/` gitignore rule, as first drafted, was not the rule git actually reported as authoritative**

- **Found during:** Task 3's own acceptance criterion ("`git check-ignore -v Publish/` ... names an explicit `.gitignore` rule, not a case-folding accident")
- **Issue:** The new `/Publish/` rule was first added in the "Build results" section, BEFORE the pre-existing lowercase `publish/` rule later in the file. Both rules matched `Publish/` on this machine (`core.ignorecase=true`), and `.gitignore` uses last-match-wins semantics -- so `git check-ignore -v` still reported the OLD, case-folding-dependent `publish/` rule as the match, exactly the accident the plan's Task 3 explicitly warned against relying on.
- **Fix:** Moved the new rule to immediately after the existing `publish/` rule. `git check-ignore -v Publish/` now reports `.gitignore:187:/Publish/`.
- **Files modified:** `.gitignore`
- **Commit:** `acc1605`

---

**Total deviations:** 4 auto-fixed (2 blocking/bug fixes to the guard's hook points, 1 missing-critical fix unblocking the whole plan's commit-ability, 1 bug fix to the gitignore rule ordering)
**Impact on plan:** All four were necessary to make the plan's own stated acceptance criteria actually true, not scope creep. Deviation 2 has a documented residual limitation (see above) rather than a full closure, because closing it fully would require an architectural change outside this plan's declared scope.

## Issues Encountered

None beyond the four deviations above, all resolved within this plan's file scope.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- TOOLS-02 is satisfied: `PublishTrimmed` is `false` in `FolderProfile.pubxml`, the reflection-by-name hazard is documented in that file, and `BanPublishTrimmed` makes reintroduction fail-closed (not merely discouraged) across the pubxml and the CLI's `--no-restore` path; the bare CLI restore path fails via the SDK's own equally fail-closed `NETSDK1124` instead, documented as a residual nuance rather than a gap.
- `FolderProfile.pubxml` is now a real, git-tracked, clone-visible build input for the first time in this repo's history -- a structural precondition future phases (and Crossbow's own build reproducibility goal) can now rely on.
- The Fody orphan is gone; the publish destination is unambiguously git-ignored on every platform, including CI's Linux `test` job.
- Plan 05-05 (EXE-smoke CI steps, TOOLS-03) can proceed immediately: it needs a working, non-trimmed `DbfToCsv.exe`/`Dbf2ClassGenerator.exe` publish, which this plan now provides, and can reuse this plan's exact observed `sample.dbf` failure text (`Field 'ASD' has unsupported field type byte 'M'`) as a known-behavior reference point if useful.
- No blockers.

---
*Phase: 05-repo-restructure-console-tool-modernization*
*Completed: 2026-07-14*

## Self-Check: PASSED

- FOUND: `.planning/phases/05-repo-restructure-console-tool-modernization/05-04-SUMMARY.md`
- FOUND: commit `28ad1ad` (Task 1)
- FOUND: commit `122d05b` (Task 2)
- FOUND: commit `acc1605` (Task 3)
- FOUND: `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`
- CONFIRMED DELETED: `DbfToCsv/FodyWeavers.xml`
