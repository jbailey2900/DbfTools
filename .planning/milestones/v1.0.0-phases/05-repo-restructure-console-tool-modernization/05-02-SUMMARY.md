---
phase: 05-repo-restructure-console-tool-modernization
plan: 02
subsystem: infra
tags: [msbuild, central-package-management, directory-build-props, nuget, dotnet-pack]

# Dependency graph
requires:
  - phase: 05-repo-restructure-console-tool-modernization
    plan: 01
    provides: RED-first CI pack-guard step (`Assert exactly one packable project (REPO-04)`) in the net48-smoke job; empirically-confirmed RED baseline (3 .nupkg + 1 .snupkg)
provides:
  - Directory.Build.props (repo root) — hoisted shared MSBuild properties + default-deny IsPackable gate
  - Directory.Packages.props (repo root) — Central Package Management active for all 6 packages
  - DbfTools.csproj IsPackable=true opt-in — the sole packable project in the repo
  - Empirically-confirmed GREEN pack guard state (1 .nupkg named DbfTools.1.0.0.nupkg) closing the plan 05-01 RED-then-GREEN loop
affects: [05-03-console-tool-tfm-convergence, 06-packaging-release]

# Tech tracking
tech-stack:
  added: []
  patterns: [default-deny IsPackable via Condition-guarded Directory.Build.props property, Central Package Management (ManagePackageVersionsCentrally), TFM-conditioned PackageReference with version relocated to CPM]

key-files:
  created: [Directory.Build.props, Directory.Packages.props]
  modified: [DbfTools/DbfTools.csproj, DbfToCsv/DbfToCsv.csproj, Dbf2ClassGenerator/Dbf2ClassGenerator.csproj, DbfToolsTests/DbfToolsTests.csproj]

key-decisions:
  - "Hoisted only ImplicitUsings, Nullable, and LangVersion into Directory.Build.props -- all three were identically duplicated across all four projects (LangVersion=12.0 was missing from DbfToCsv/Dbf2ClassGenerator explicitly, so hoisting makes the repo consistent rather than lowering any project's effective value)."
  - "TargetFramework/TargetFrameworks deliberately NOT hoisted -- the four projects legitimately differ (netstandard2.0 / net10.0 / net8.0 / net8.0;net48) and CONTEXT.md explicitly reserves this as a prohibition for this plan (the net8.0->net10.0 ripple is plan 05-03's separable diff)."
  - "IsPackable default-deny implemented as a Condition-guarded property (not a per-project opt-out) in Directory.Build.props, so a per-project value or a -p:IsPackable override is never clobbered; DbfTools.csproj opts back in with an explicit IsPackable=true adjacent to its IncludeSymbols/SymbolPackageFormat packaging properties."
  - "coverlet.collector's Condition=\"'\\$(TargetFramework)'=='net8.0'\" literal left untouched in this plan -- CPM relocates only the Version= attribute, never the conditional-inclusion logic; the net8.0->net10.0 ripple is explicitly out of scope for 05-02 (owned by 05-03)."

patterns-established:
  - "Directory.Build.props at repo root hoists only genuinely repo-wide MSBuild properties (ImplicitUsings, Nullable, LangVersion), never TargetFramework(s), which stay per-project by design."
  - "Directory.Packages.props centralizes every package version; consuming PackageReference elements keep Include= and any Condition= but lose Version=."

requirements-completed: [REPO-01, REPO-02, REPO-04]

coverage:
  - id: D1
    description: "Directory.Build.props and Directory.Packages.props exist at repo root, auto-discovered by all four projects via MSBuild's upward walk"
    requirement: "REPO-01"
    verification:
      - kind: other
        ref: "find . -name Directory.Build.props -not -path './bin/*' -not -path '*/obj/*' returned exactly ./Directory.Build.props; dotnet build DbfTools.sln -c Release succeeded with 0 errors"
        status: pass
    human_judgment: false
  - id: D2
    description: "Central Package Management active; zero inline PackageReference Version= attributes remain in any .csproj"
    requirement: "REPO-02"
    verification:
      - kind: other
        ref: "git grep -n 'PackageReference' -- '*.csproj' | grep -c 'Version=' returned 0; dotnet restore DbfTools.sln --force restored all 4 projects with 0 NU1008/NU1009/NU1010 errors"
        status: pass
    human_judgment: false
  - id: D3
    description: "IsPackable defaults to false repo-wide via Condition-guarded default-deny; DbfTools.csproj opts back in"
    requirement: "REPO-04"
    verification:
      - kind: other
        ref: "dotnet msbuild -getProperty:IsPackable returned true for DbfTools.csproj and false for DbfToCsv.csproj, Dbf2ClassGenerator.csproj, and DbfToolsTests.csproj"
        status: pass
    human_judgment: false
  - id: D4
    description: "The pack guard landed RED in plan 05-01 (3 nupkg) now turns GREEN (1 nupkg, named DbfTools.*)"
    requirement: "REPO-04"
    verification:
      - kind: other
        ref: "dotnet build DbfTools.sln -c Release && dotnet pack DbfTools.sln -c Release --no-build -o <scratch> produced exactly 1 .nupkg (DbfTools.1.0.0.nupkg) and 1 .snupkg (DbfTools.1.0.0.snupkg, uncounted); net48 test leg 69/69 passed; net8.0 test leg (via DbfTools.CI.slnf) 75/75 passed"
        status: pass
    human_judgment: false
  - id: D5
    description: "DbfTools retains ZERO package dependencies"
    verification:
      - kind: other
        ref: "git grep -c 'PackageReference' -- DbfTools/DbfTools.csproj returned 0 matches (empty output, exit 1)"
        status: pass
    human_judgment: false

duration: 15min
completed: 2026-07-14
status: complete
---

# Phase 5 Plan 2: Directory.Build.props / Directory.Packages.props / IsPackable Summary

**Landed root-level `Directory.Build.props` (default-deny `IsPackable` + hoisted shared MSBuild properties) and `Directory.Packages.props` (Central Package Management for all 6 packages), turning the plan 05-01 pack guard from RED (3 packages) to GREEN (1 package, `DbfTools.1.0.0.nupkg`).**

## Performance

- **Duration:** ~15 min
- **Started:** 2026-07-14T19:17:00Z (approx.)
- **Completed:** 2026-07-14T19:32:00Z (approx.)
- **Tasks:** 3 completed (Task 3 was verification-only, no files modified)
- **Files modified:** 6 (2 new, 4 modified)

## Accomplishments

- Created `Directory.Packages.props` at the repo root with `ManagePackageVersionsCentrally=true` and a `PackageVersion` for all 6 packages (`CommandLineParser` 2.9.1, `CsvHelper` 33.1.0, `MSTest.TestFramework` 4.3.2, `MSTest.TestAdapter` 4.3.2, `Microsoft.NET.Test.Sdk` 18.7.0, `coverlet.collector` 10.0.1) — no version was bumped.
- Stripped every inline `Version=` attribute from the 7 `PackageReference` sites across `DbfToCsv.csproj`, `Dbf2ClassGenerator.csproj`, and `DbfToolsTests.csproj`; `coverlet.collector`'s `Condition="'$(TargetFramework)'=='net8.0'"` literal was preserved untouched on the consuming `PackageReference` (that TFM ripple belongs to plan 05-03).
- Confirmed `DbfTools.csproj` still has zero `PackageReference` entries — CPM introduces no dependency into the library.
- Created `Directory.Build.props` at the repo root: hoisted `ImplicitUsings`, `Nullable`, and `LangVersion` (all three identically duplicated or missing-but-consistent across the four projects) and set the default-deny `<IsPackable Condition="'$(IsPackable)' == ''">false</IsPackable>` gate with an explanatory rationale comment.
- Removed the now-redundant `ImplicitUsings`/`Nullable`/`LangVersion` declarations from all four `.csproj` files, making `Directory.Build.props` the single source of truth.
- Added `<IsPackable>true</IsPackable>` to `DbfTools.csproj`'s existing `PropertyGroup`, adjacent to `IncludeSymbols`/`SymbolPackageFormat` — the only project in the repo that opts back into packable. `DbfToolsTests.csproj`'s pre-existing explicit `<IsPackable>false</IsPackable>` was left untouched, demonstrating the per-project override path still works alongside the new default.
- Confirmed exactly one `Directory.Build.props` exists in the tree (no nested shadowing file, D-01 landmine avoided).
- Verified `dotnet msbuild -getProperty:IsPackable` returns `true` for `DbfTools.csproj` and `false` for `DbfToCsv.csproj`, `Dbf2ClassGenerator.csproj`, and `DbfToolsTests.csproj`.
- **Closed the RED-then-GREEN loop (D-05):** reproduced the pack guard's exact logic locally — `dotnet build DbfTools.sln -c Release` then `dotnet pack DbfTools.sln -c Release --no-build -o <scratch>` — and observed exactly **1** `.nupkg` (`DbfTools.1.0.0.nupkg`, matching `^DbfTools\.\d`) plus 1 `.snupkg` (uncounted). Plan 05-01 observed 3 `.nupkg` files (RED) at this same reproduction; this plan observes 1 (GREEN). That transition is the evidence the guard works.
- Ran both test legs to confirm CPM introduced no regression: net48 leg (`dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release -f net48 --filter "TestCategory!=Integration"`) passed 69/69 (floor 65); net8.0 leg (`dotnet test DbfTools.CI.slnf -c Release -f net8.0 --filter "TestCategory!=Integration"`) passed 75/75 (floor 70). The net8.0 TFM is unchanged in this plan — plan 05-03 owns that ripple.

## Task Commits

1. **Task 1: Create Directory.Packages.props and strip every inline PackageReference version** - `36c4b76` (feat)
2. **Task 2: Create Directory.Build.props with default-deny IsPackable and hoisted shared properties** - `26559c1` (feat)
3. **Task 3: Close the red-then-green loop on the pack guard** - no commit (verification-only, `git status --short` confirmed no tracked-file changes after reproduction, matching plan 05-01's Task 1 precedent).

**Plan metadata:** (this commit, `docs(05-02): complete Directory.Build.props / CPM / IsPackable plan`)

## Files Created/Modified

- `Directory.Packages.props` (NEW) - Central Package Management root file; 6 `PackageVersion` items.
- `Directory.Build.props` (NEW) - Hoisted `ImplicitUsings`/`Nullable`/`LangVersion`; default-deny `IsPackable` gate.
- `DbfTools/DbfTools.csproj` - Removed redundant `ImplicitUsings`/`Nullable`/`LangVersion`; added `IsPackable>true`.
- `DbfToCsv/DbfToCsv.csproj` - Removed redundant `ImplicitUsings`/`Nullable`; stripped `Version=` from `CsvHelper`/`CommandLineParser` PackageReferences.
- `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` - Removed redundant `ImplicitUsings`/`Nullable`; stripped `Version=` from `CommandLineParser` PackageReference.
- `DbfToolsTests/DbfToolsTests.csproj` - Removed redundant `LangVersion`/`ImplicitUsings`/`Nullable`; stripped `Version=` from all 4 PackageReferences (coverlet's `Condition` preserved).

## Decisions Made

- Hoisted only `ImplicitUsings`, `Nullable`, and `LangVersion` — the genuinely repo-wide drift candidates identified in `05-PATTERNS.md`. Did not hoist `TargetFramework`/`TargetFrameworks` per explicit CONTEXT.md prohibition.
- Left the `coverlet.collector` TFM `Condition` literal at `'net8.0'` (not `'net10.0'`) — that ripple is plan 05-03's separable diff, per the plan's own prohibition list.
- Did not bump `Microsoft.NET.Test.Sdk` from 18.7.0 to the registry's 18.8.1 — CPM's job here is centralization, not upgrades (RESEARCH.md Open Question 1).

## Deviations from Plan

None - plan executed exactly as written. Task 3's acceptance criteria included a 0-warnings expectation in the `dotnet build` acceptance line; the build produced 0 errors but 21 pre-existing nullable-reference warnings in `DbfToolsTests/sample.cs` (a test fixture model, not touched by this plan's `files_modified` list). These warnings were already present identically before this plan's changes (confirmed via the Task 1 build output) and are out of scope per the deviation-rules scope boundary — not caused by, or fixable within, this plan's diff.

## Issues Encountered

None beyond the pre-existing warning noise noted above.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- REPO-01, REPO-02, and REPO-04 are now satisfied and provable: `Directory.Build.props` and `Directory.Packages.props` exist at the repo root and are honored by all four projects; the pack guard added in plan 05-01 is GREEN on this commit.
- `DbfTools.csproj` remains the sole packable project with zero package dependencies.
- Plan 05-03 (console tool TFM convergence: `Dbf2ClassGenerator` net8.0 -> net10.0, plus the forced `DbfToolsTests`/CI ripple) can proceed immediately — this plan's diff is fully separable from that one, per D-08's own sequencing note.
- No blockers.

---
*Phase: 05-repo-restructure-console-tool-modernization*
*Completed: 2026-07-14*

## Self-Check: PASSED
