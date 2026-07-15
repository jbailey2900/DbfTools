# Phase 5: Build Centralization & Console Tool Modernization - Research

**Researched:** 2026-07-14
**Domain:** MSBuild/NuGet build configuration (Central Package Management, packable-project gating, multi-TFM console tooling, publish-profile trimming safety)
**Confidence:** HIGH

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

- **D-01: STAY FLAT.** Do NOT move projects into `src/` + `tests/`. The four project
  directories remain at repo root. MSBuild `Directory.Build.props`/`Directory.Packages.props`
  discovery walks up from each project and stops at the first match — a root-level pair covers
  a flat layout identically to `src/`. A `src/Directory.Build.props` would *shadow* the root one
  unless it re-imports via `GetPathOfFileAbove` — do not "helpfully" add a nested props file.
- **D-02:** Create `Directory.Build.props` and `Directory.Packages.props` at the repo root (both
  new files). Centralize shared MSBuild properties (REPO-01); enable Central Package Management
  (REPO-02); strip inline `Version=` from every `PackageReference` in all four csproj files.
- **D-03:** `ProjectReference` stays the in-repo linkage (REPO-03). No `PackageReference` to
  `DbfTools` from any in-repo project, ever. Already true today; must not regress.
- **D-04:** Default-deny. `Directory.Build.props` sets
  `<IsPackable Condition="'$(IsPackable)' == ''">false</IsPackable>`; `DbfTools.csproj` opts back
  in with `<IsPackable>true</IsPackable>`. Default-deny (not per-project opt-out) because the
  failure mode being guarded is "the next project someone adds."
- **D-05:** Add a solution-pack GUARD to CI, landed RED-FIRST. A step in the `net48-smoke` job
  runs `dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard` and asserts
  exactly one `.nupkg` AND that it matches `DbfTools.*.nupkg`. Must land BEFORE the
  `Directory.Build.props`/`IsPackable` change so it goes RED on the real 3-nupkg state, then
  GREEN after. Lives in `net48-smoke`, not `test` (the `test` job only builds
  `DbfTools.CI.slnf`, which excludes the console apps).
- **D-06:** Phase 6's release workflow packs by EXPLICIT PROJECT PATH, never the solution — this
  is *containment*, not redundant with the solution-pack guard's *detection*. Phase 5 owns the
  guard; Phase 6 owns the explicit-path pack.
- **D-07:** Converge BOTH console tools on `net10.0`. `Dbf2ClassGenerator` moves net8.0 → net10.0;
  `DbfToCsv` is already net10.0 and stays. Driven by the support calendar: .NET 8 EOS is
  2026-11-10 (~4 months out); .NET 10 is the current LTS through November 2028.
- **D-08:** Accept the forced ripple into the test project. A net8.0 project cannot
  `ProjectReference` a net10.0 project (NU1201), so `DbfToolsTests`'s modern leg is forced to
  net10.0 too. Exact ripple — all four files must move together or CI breaks:
  `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` (TFM), `DbfToolsTests/DbfToolsTests.csproj`
  (`TargetFrameworks` + all three `'$(TargetFramework)'=='net8.0'` conditions),
  `.github/workflows/ci.yml` (`-f net8.0` → `-f net10.0`, `net8.trx` → `net10.trx`, step names),
  `.claude/CLAUDE.md` (two stale lines). **DO NOT change the CI job names** (`test`,
  `net48-smoke` are required status checks matched verbatim by `rulesets/master.json`). The TRX
  floor of 70 stays — the test SET is unchanged, only the TFM it runs on.
- **D-09:** Losing the "net8.0 portability canary" is acceptable — net10.0 proves a
  netstandard2.0 assembly loads under modern .NET at least as well. The load-bearing portability
  proof (net48 leg) is untouched. Rename the step to "net10.0 portability canary."
- **D-10:** FULL cleanup of `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`, plus a
  fail-closed guard. Pubxml changes: `<PublishTrimmed>false</PublishTrimmed>`; document the
  reflection-by-name hazard IN the file (roadmap criterion #4 requires this); `<PublishDir>`
  changes from the machine-pinned absolute path to repo-relative `..\Publish\`; drop the
  `<SelfContained>` override (let `DbfToCsv.csproj` be the single source of truth); delete the
  inert `DbfToCsv/FodyWeavers.xml` (Costura.Fody's PackageReference is long gone). Do NOT delete
  the pubxml file itself — roadmap criterion #4 requires the hazard note to live inside it.
- **D-11:** Add a fail-closed MSBuild guard to `DbfToCsv.csproj`:
  ```xml
  <Target Name="BanPublishTrimmed" BeforeTargets="Publish" Condition="'$(PublishTrimmed)' == 'true'">
    <Error Text="PublishTrimmed is incompatible with DbfTools' reflection-by-name property mapping. Trimming silently mis-maps DBF columns instead of failing loudly. See TOOLS-02." />
  </Target>
  ```
  A comment cannot fail a build. Prove RED-first: temporarily set `PublishTrimmed=true`, watch
  publish fail, flip it back.
- **D-12:** Prove TOOLS-03 with a real EXE smoke step in the `net48-smoke` CI job, running BOTH
  console tools against the committed synthetic `DbfToolsTests/sample.dbf` and asserting real
  output (row count + specific cell values — never byte-compare whole files; include a positive
  control). `net48-smoke` is the only viable host: it's Windows (both tools declare
  `RuntimeIdentifier=win-x64`), already builds the full solution, already has the right SDKs. An
  in-process MSTest approach is structurally blocked (net48 test leg cannot reference a net10.0
  exe). This gives `DbfToCsv` its first-ever test coverage.
- **D-13:** Rename the phase to "Build Centralization & Console Tool Modernization" via
  `/gsd-phase` (not a hand-edit of ROADMAP.md). The phase DIRECTORY slug stays
  `05-repo-restructure-console-tool-modernization` — do not rename the directory.

### Claude's Discretion

- Exact property set hoisted into `Directory.Build.props` (`LangVersion`, `Nullable`,
  `ImplicitUsings`, etc.) — planner's call, but do NOT hoist `TargetFramework(s)`; the four
  projects legitimately differ (netstandard2.0 / net10.0 / net10.0;net48).
- Exact CPM version pinning layout in `Directory.Packages.props`.
- Precise pwsh assertion code for the pack guard and the EXE smoke.
- Whether the `Publish/` output dir needs a `.gitignore` entry (check — it may already be covered).

### Deferred Ideas (OUT OF SCOPE)

- Refresh `.planning/codebase/*.md` — all seven maps are pre-Phase-4 and now factually wrong.
  Not this phase's job. Candidate for `/gsd-map-codebase` or a Phase 7 docs pass.
- Tag-driven versioning / removing the hardcoded `AssemblyVersion` — Phase 6 (PKG-*).
- A `src/` + `tests/` directory move — explicitly rejected for this milestone (D-01). Revisit as
  a standalone, behavior-free `git mv` PR after v1.0.0 ships if the repo grows a second package,
  samples, or benchmarks.
- `DbfToCsv` unit tests (in-process) — D-12 gives it EXE-level smoke coverage only. Real
  in-process unit tests would need a net10.0 test leg pulling in `CsvHelper`/`CommandLineParser`.
  Not justified now.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| REPO-01 | `Directory.Build.props` centralizes shared MSBuild properties across projects | Pattern 1 (Architecture Patterns), Standard Stack — confirmed MSBuild discovery/precedence mechanics, live example cited from `dotnet/reproducible-builds` |
| REPO-02 | `Directory.Packages.props` (CPM) eliminates version drift across projects | Pattern 2 (Architecture Patterns) — CPM mechanics cited from Microsoft Learn; live inventory of all 6 `PackageReference` instances across the 4 csproj files (Standard Stack — Version verification table) |
| REPO-03 | Console apps reference the library via `ProjectReference`, never `PackageReference`, in-repo | Architectural Responsibility Map ("in-repo library linkage" row); confirmed already true today by reading all four `.csproj` files live |
| REPO-04 | Exactly ONE project is packable; CI packs it by explicit path, never the solution | Pattern 1 + Code Examples — RED baseline **empirically reproduced** via a live `dotnet pack DbfTools.sln` run (3 `.nupkg` files today); pack-guard step shape provided |
| TOOLS-01 | `DbfToCsv` and `Dbf2ClassGenerator` build against the consolidated library on consistent, current TFMs | State of the Art + Common Pitfalls (NU1201) — .NET 8 EOS (2026-11-10) / .NET 10 LTS (through Nov 2028) dates verified live, confirming D-07's net10.0 convergence rationale |
| TOOLS-02 | `PublishTrimmed` disabled for `DbfToCsv`; reflection-by-name mapping hazard documented | Pattern 3 + Pitfall 2 — pubxml-over-csproj precedence AND .NET 8+ `PublishTrimmed`⇒`SelfContained` implication both verified via official Microsoft sources, confirming trimming is LIVE today, not dormant |
| TOOLS-03 | Both tools verified to work end-to-end after consolidation | Validation Architecture (Phase Requirements → Test Map) + Open Question 2 — EXE smoke placement rationale and build-vs-publish-output recommendation |
</phase_requirements>

## Summary

This phase is pure build-configuration surgery on a 4-project .NET solution — no library
source changes, no directory moves (explicitly rejected, see `05-CONTEXT.md` D-01). Every
mechanical claim in `05-CONTEXT.md` (D-01 through D-13) was independently re-verified against
the live repo files and, where possible, against an actual `dotnet pack` run rather than taken
on faith. All checked out. The remaining domain knowledge this document adds is: (1) the exact
NuGet Central Package Management (CPM) mechanics with a citation trail, (2) the exact
`Directory.Build.props` discovery/precedence mechanics with a citation trail, (3) an
**empirically reproduced RED baseline** for the pack guard (today's `dotnet pack DbfTools.sln`
really does emit three `.nupkg` files), and (4) a Validation Architecture mapping each roadmap
success criterion to a concrete, automatable check.

**Primary recommendation:** Follow `05-CONTEXT.md`'s decisions verbatim — they are correct,
current, and already verified against live NuGet/MSBuild sources during the discuss-phase. This
document's job is to hand the planner authoritative citations and one additional empirically
reproduced fact (the pack-guard RED baseline) so the RED-first sequencing in D-05/D-11 can be
trusted without re-deriving it at plan time.

## Architectural Responsibility Map

This is a build-tooling phase, not an application-tier phase — the standard
browser/frontend/API/CDN/DB tiers do not apply. The equivalent tiers for a multi-project .NET
solution are used instead.

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Shared MSBuild property centralization | Build System (`Directory.Build.props`, repo root) | — | MSBuild's upward-walk discovery makes the root the single correct location; no per-project file should exist (D-01 landmine note) |
| Package version centralization | Build System (`Directory.Packages.props`, repo root) | NuGet restore | CPM is a NuGet-restore-time mechanism gated by `ManagePackageVersionsCentrally`; it does not touch build output |
| Packable-project gating | Build System (`IsPackable` in `Directory.Build.props` + `DbfTools.csproj`) | CI (`net48-smoke` pack-guard step) | `IsPackable` is evaluated at `dotnet pack` time; CI is the only place that can *prove* the gate holds, not merely declare it |
| In-repo library linkage | Build System (`ProjectReference`) | — | Never `PackageReference` in-repo — that would make the build consume its own not-yet-published package, which is circular and untestable before Phase 6 exists |
| Console tool TFM | Console App Runtime (net10.0) | Build System (targeting packs via NuGet restore) | The TFM is a runtime/compat contract, not a build-config nicety — it decides what CLR the shipped `.exe` needs and what `ProjectReference` compatibility rules apply |
| Trim-safety enforcement | Build System (`DbfToCsv.csproj` `<Target BeforeTargets="Publish">`) | Publish Profile (`FolderProfile.pubxml`) | The `<Error>` MSBuild target is the only mechanism that is fail-closed across all three publish entry points (CLI, VS button, CI); the pubxml alone cannot enforce, only configure |
| End-to-end tool verification | CI (`net48-smoke` job, EXE smoke step) | — | The only Windows, full-solution-build job with the win-x64 apphosts already produced; no other job can host this without new infrastructure |

## Standard Stack

### Core

| Tool/Mechanism | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| NuGet Central Package Management | Built into NuGet 6.4+ / SDK 7.0.100+ (repo uses SDK 10.0.301, 9.0.315 — both far above the floor) [CITED: learn.microsoft.com/nuget/consume-packages/central-package-management] | Single source of truth for every package version in the solution | Official, first-party NuGet feature — not a third-party tool. Zero new dependency introduced. |
| `Directory.Build.props` | MSBuild core feature (no version gate) [CITED: learn.microsoft.com/dotnet/core/project-sdk/msbuild-props] | Shared MSBuild properties auto-imported by every project under the root | Same reasoning — first-party MSBuild discovery mechanism, works identically for flat or nested layouts |
| `dotnet pack` (SDK-style) | SDK 10.0.301 (installed) [VERIFIED: local `dotnet --info`] | Produces `.nupkg`/`.snupkg` from any project whose `IsPackable` resolves `true` | The command this phase's entire boundary-safety story depends on |

### Supporting

| Tool/Mechanism | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| `VersionOverride` (CPM item metadata) | Same CPM feature | Override one project's package version without breaking central pinning | Not needed this phase — every project uses identical versions today (verified below); documented here so the planner recognizes it if a future drift needs a scoped exception |
| `GlobalPackageReference` (CPM item) | Same CPM feature | Apply a package (e.g. an analyzer) to every project automatically | Not needed this phase — no cross-cutting analyzer package is in scope; do not add one speculatively |

### Alternatives Considered

| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Central Package Management | Per-project inline `Version=` (status quo) | This is the version drift REPO-02 exists to kill — rejected by requirement, not a live option |
| Default-deny `IsPackable` in `Directory.Build.props` | Per-project `<IsPackable>false</IsPackable>` opt-out | Fails open for the next project added (D-04's own reasoning) — rejected in CONTEXT.md |
| `<Target BeforeTargets="Publish"><Error .../></Target>` guard | XML comment only in `FolderProfile.pubxml` | A comment cannot fail a build; this repo's established doctrine (Phase 4) is guards over prose — rejected in CONTEXT.md D-11 |

**Installation:** No new package installs this phase. `Directory.Build.props` and
`Directory.Packages.props` are hand-authored XML files, not NuGet packages.

**Version verification:** Every package version referenced by this phase's `Directory.Packages.props`
was checked live against the NuGet v3 flatcontainer index on 2026-07-14:

| Package | Pinned version | Latest on registry (2026-07-14) | Verdict |
|---------|----------------|----------------------------------|---------|
| `MSTest.TestFramework` / `MSTest.TestAdapter` | 4.3.2 | 4.3.2 [VERIFIED: nuget.org flatcontainer index] | current — keep as-is |
| `Microsoft.NET.Test.Sdk` | 18.7.0 | 18.8.1 [VERIFIED: nuget.org flatcontainer index] | one minor behind; **out of scope for this phase** (CPM centralizes existing pins, it does not license a version bump — see Open Questions) |
| `coverlet.collector` | 10.0.1 | 10.0.1 [VERIFIED: nuget.org flatcontainer index] | current — keep as-is |
| `CommandLineParser` | 2.9.1 | 2.9.1 stable (2.9.2-ci-210 is a CI prerelease, not a real bump) [VERIFIED: nuget.org flatcontainer index] | current — keep as-is |
| `CsvHelper` | 33.1.0 | 33.1.0 [VERIFIED: nuget.org flatcontainer index] | current — keep as-is |

## Package Legitimacy Audit

**No new external packages are installed in this phase.** REPO-02 centralizes the *versions* of
five packages that are already present and already restoring successfully in the repo today;
it does not add a sixth. The `gsd-tools package-legitimacy check` seam only supports
`npm|pypi|crates` ecosystems, not `nuget` — so verification was performed directly against the
authoritative NuGet v3 flatcontainer registry index (`api.nuget.org/v3-flatcontainer/<id>/index.json`),
which is the correct authoritative source for this ecosystem.

| Package | Registry | Status | Verdict | Disposition |
|---------|----------|--------|---------|-------------|
| `MSTest.TestFramework` | nuget.org | Microsoft first-party, long-established | OK | Approved — version already in use, just centralized |
| `MSTest.TestAdapter` | nuget.org | Microsoft first-party, long-established | OK | Approved — version already in use, just centralized |
| `Microsoft.NET.Test.Sdk` | nuget.org | Microsoft first-party, long-established | OK | Approved — version already in use, just centralized |
| `coverlet.collector` | nuget.org | Long-established OSS (tonerdo/coverlet), millions of downloads | OK | Approved — version already in use, just centralized |
| `CommandLineParser` | nuget.org | Long-established OSS (commandlineparser/commandline), millions of downloads | OK | Approved — version already in use, just centralized |
| `CsvHelper` | nuget.org | Long-established OSS (JoshClose/CsvHelper), millions of downloads | OK | Approved — version already in use, just centralized |

**Packages removed due to `[SLOP]` verdict:** none.
**Packages flagged as suspicious `[SUS]`:** none.

## Architecture Patterns

### System Architecture Diagram

```text
                    ┌─────────────────────────────┐
                    │  Directory.Build.props (NEW) │  repo root — auto-discovered
                    │  IsPackable default = false  │  by MSBuild's upward walk from
                    │  (shared props: TBD by       │  every project directory
                    │   planner, NOT TFM)           │
                    └───────────────┬───────────────┘
                                    │ imported early (before csproj body)
        ┌───────────────────────────┼───────────────────────────┐
        ▼                           ▼                           ▼
┌───────────────┐         ┌──────────────────┐        ┌──────────────────┐
│ DbfTools.csproj│         │ DbfToCsv.csproj  │        │Dbf2ClassGenerator│
│ netstandard2.0 │         │ net10.0          │        │ .csproj → net10.0│
│ IsPackable=true│◄────────┤ ProjectReference │◄───────┤ ProjectReference │
│ (opts back in) │         │ (never PkgRef)   │        │ (never PkgRef)   │
└───────┬────────┘         └────────┬─────────┘        └────────┬─────────┘
        │                           │                            │
        │              ┌────────────┴───────────┐                │
        │              │ FolderProfile.pubxml    │                │
        │              │ PublishTrimmed=false     │                │
        │              │ hazard note IN this file │                │
        │              │ PublishDir=..\Publish\   │                │
        │              └──────────────────────────┘                │
        │                                                          │
        └──────────────────┬───────────────────────────────────────┘
                            ▼
                 ┌─────────────────────────┐
                 │ DbfToolsTests.csproj     │  net10.0;net48
                 │ ProjectReference→both    │  (net10.0 leg only,
                 │ libs, TFM-conditioned    │   D-08 ripple)
                 └───────────┬──────────────┘
                             ▼
              ┌───────────────────────────────┐
              │ Directory.Packages.props (NEW) │  repo root — restore-time only
              │ ManagePackageVersionsCentrally │  every PackageReference below
              │ =true; PackageVersion for:     │  loses its inline Version=
              │  CommandLineParser 2.9.1       │
              │  CsvHelper 33.1.0              │
              │  MSTest.* 4.3.2                │
              │  Microsoft.NET.Test.Sdk 18.7.0 │
              │  coverlet.collector 10.0.1     │
              └───────────────────────────────┘

CI (.github/workflows/ci.yml)
┌────────────────────┐        ┌──────────────────────────────────────┐
│ test (ubuntu)       │        │ net48-smoke (windows)                 │
│ DbfTools.CI.slnf     │        │ full DbfTools.sln build               │
│ -f net10.0 (was net8)│        │ + pack-guard step (NEW, D-05)         │
│ TRX floor 70          │        │   dotnet pack --no-build → assert    │
└────────────────────┘        │   exactly 1 nupkg, name=DbfTools.*   │
                                │ + EXE smoke step (NEW, D-12)          │
                                │   run DbfToCsv.exe + Dbf2ClassGen.exe │
                                │   against sample.dbf, assert output  │
                                │ TRX floor 65                          │
                                └──────────────────────────────────────┘
```

### Recommended Project Structure

No structural change (D-01). Two new files at repo root, alongside the existing solution file:

```
DbfTools/                       (repo root — UNCHANGED, flat layout)
├── Directory.Build.props       # NEW — shared props, IsPackable default-deny
├── Directory.Packages.props    # NEW — CPM, PackageVersion for all 5 packages
├── DbfTools.sln
├── DbfTools.CI.slnf
├── DbfTools/                   # library — IsPackable=true (opt-in)
├── DbfToCsv/                   # console — TFM stays net10.0
├── Dbf2ClassGenerator/         # console — TFM net8.0 → net10.0
└── DbfToolsTests/              # tests — TargetFrameworks net8.0;net48 → net10.0;net48
```

### Pattern 1: Default-deny `IsPackable` in `Directory.Build.props`

**What:** A root `Directory.Build.props` sets `IsPackable` to `false` unless a project (or a
`-p:` override) has already set it, then the one project meant to be packable opts back in.

**When to use:** Any multi-project repo where exactly one project should ever produce a
`.nupkg`, and the failure mode being defended against is "the next project someone adds."

**Example (verified against `dotnet/reproducible-builds`'s own root props file):**
```xml
<!-- Directory.Build.props -->
<Project>
  <PropertyGroup>
    <!-- Default to not packaging a project. Override per-project where packaging is desired. -->
    <IsPackable Condition="'$(IsPackable)' == ''">false</IsPackable>
  </PropertyGroup>
</Project>
```
```xml
<!-- DbfTools/DbfTools.csproj -->
<PropertyGroup>
  <IsPackable>true</IsPackable>
</PropertyGroup>
```
Source: pattern independently confirmed live in `github.com/dotnet/reproducible-builds` (Microsoft's
own repo uses this exact idiom) [CITED: github.com/dotnet/reproducible-builds/blob/main/Directory.Build.props].

### Pattern 2: Central Package Management

**What:** `Directory.Packages.props` at the repo root declares every package version once;
individual `.csproj` files reference packages by id only.

**When to use:** Any solution with more than one project referencing overlapping package sets —
exactly this repo's shape (`CommandLineParser` appears in two projects today).

**Example:**
```xml
<!-- Directory.Packages.props -->
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="CommandLineParser" Version="2.9.1" />
    <PackageVersion Include="CsvHelper" Version="33.1.0" />
    <PackageVersion Include="MSTest.TestFramework" Version="4.3.2" />
    <PackageVersion Include="MSTest.TestAdapter" Version="4.3.2" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="18.7.0" />
    <PackageVersion Include="coverlet.collector" Version="10.0.1" />
  </ItemGroup>
</Project>
```
```xml
<!-- DbfToolsTests/DbfToolsTests.csproj (after) -->
<PackageReference Include="coverlet.collector" Condition="'$(TargetFramework)'=='net10.0'" />
```
Note the TFM `Condition` stays on the `PackageReference` in the consuming project — CPM does not
change where conditional inclusion logic lives, only where the version number lives.
Source: [CITED: learn.microsoft.com/nuget/consume-packages/central-package-management].

### Pattern 3: Fail-closed publish-trim guard

**What:** An MSBuild `<Target>` that runs `BeforeTargets="Publish"` and errors out if
`PublishTrimmed` resolves `true`, regardless of which of the three entry points (pubxml, CLI
`-p:`, VS Publish button) set it.

**When to use:** Any project whose correctness depends on reflection (property/type lookup by
name) where a trimmer could remove a "used only via reflection" member and the tool would not
notice — it just silently returns wrong data instead of throwing.

**Example (from `05-CONTEXT.md` D-11, already vetted):**
```xml
<Target Name="BanPublishTrimmed" BeforeTargets="Publish" Condition="'$(PublishTrimmed)' == 'true'">
  <Error Text="PublishTrimmed is incompatible with DbfTools' reflection-by-name property mapping. Trimming silently mis-maps DBF columns instead of failing loudly. See TOOLS-02." />
</Target>
```

### Anti-Patterns to Avoid

- **Per-project `IsPackable=false` opt-out (instead of default-deny):** fails open — the next
  new console/test project is packable by birth and nobody notices until a stray `.nupkg` ships.
- **A `src/Directory.Build.props` "for tidiness":** would *shadow* the root file entirely unless
  it re-imports via `GetPathOfFileAbove` — an import-chaining hazard with zero payoff in a flat
  4-project repo (D-01's explicit landmine warning).
- **Hoisting `TargetFramework`/`TargetFrameworks` into `Directory.Build.props`:** the four
  projects legitimately differ (`netstandard2.0` / `net10.0` / `net10.0;net48`) — this is
  explicitly reserved as Claude's discretion NOT to do in `05-CONTEXT.md`.
- **A code comment as the trim-safety control:** `FolderProfile.pubxml` cannot itself fail a
  build; only an MSBuild `<Error>` target can (D-11's whole rationale).
- **Packing the solution in the release workflow (Phase 6):** even with `IsPackable` correct,
  packing by explicit project path is the *containment* control; the solution-pack guard here is
  only *detection*. Do not treat one as making the other redundant (D-06).

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Version drift across projects | A script that greps every `.csproj` for `Version=` and diffs them | NuGet Central Package Management (`Directory.Packages.props`) | First-party, restore-time-enforced, IDE-aware (VS/Rider both understand CPM natively) |
| "Which projects got packed" detection | A custom MSBuild `AfterTargets="Pack"` that writes a marker file and a separate script that counts markers | `dotnet pack --no-build -o <dir>` + count `*.nupkg` in that directory (D-05's approach) | Simpler, uses the actual pack output as ground truth instead of a side-channel proxy that could itself drift out of sync |
| Enforcing "don't trim this app" | A README note or code comment | MSBuild `<Target BeforeTargets="Publish"><Error .../></Target>` | A comment is not evaluated by any tool; the `<Error>` target is fail-closed across CLI, pubxml, and IDE publish flows |

**Key insight:** every mechanism this phase needs (CPM, default-deny packable gating, a
fail-closed MSBuild guard target) is a first-party MSBuild/NuGet feature already documented by
Microsoft. There is no domain-specific reason to hand-roll any of it — the risk in this phase is
entirely in getting the *sequencing* right (RED-first guards, D-08's forced ripple), not in
picking the right primitive.

## Common Pitfalls

### Pitfall 1: Landing the props files before the pack-guard CI step

**What goes wrong:** If `Directory.Build.props`/`IsPackable` land in the same commit/PR as the
pack-guard CI step, the guard has never been observed catching a real defect — it could have a
typo'd project-name assertion and nobody would know.

**Why it happens:** It feels natural to "add the fix and the check together."

**How to avoid:** Land the guard step FIRST against the *current* (three-nupkg) state, observe
it fail red for the right reason, THEN land `Directory.Build.props`. This repo already has a
proven RED-first empirical baseline (see Validation Architecture below) — reuse it directly
rather than re-deriving.

**Warning signs:** A PR diff where the guard step and the `IsPackable` change appear in the same
commit is a signal the RED state was never observed.

### Pitfall 2: Believing `PublishTrimmed=true` is dormant because `SelfContained` looked contradictory

**What goes wrong:** `FolderProfile.pubxml` sets `SelfContained=true` while `DbfToCsv.csproj`
sets `SelfContained=false`. It is tempting to conclude these cancel out and trimming never
actually activates.

**Why it happens:** Reading only the `.csproj` and missing that publish-profile properties are
imported by the SDK's publish targets AFTER the csproj body and win for that profile.

**How to avoid:** Treat pubxml properties as authoritative for anything published via that
profile. [CITED: learn.microsoft.com/aspnet/core/host-and-deploy/visual-studio-publish-profiles] —
".pubxml settings override .csproj for that specific profile." Separately, since the .NET 8 SDK,
`PublishTrimmed=true` **automatically implies** `SelfContained=true` during publish — so even a
csproj `SelfContained=false` would be overridden by the trimming flag itself, independent of the
pubxml override. [CITED: github.com/dotnet/sdk PublishTrimmed-implies-self-contained tracking issue].
Two independent mechanisms both make today's `DbfToCsv` publish self-contained AND trimmed; there
is no lucky contradiction saving it.

**Warning signs:** Any reasoning of the form "flag X is false in the csproj, so behavior Y can't
happen" without checking every file that sets that flag (csproj, pubxml, and any `-p:` in a
workflow/script).

### Pitfall 3: Cross-TFM `ProjectReference` (NU1201)

**What goes wrong:** After moving `Dbf2ClassGenerator` to `net10.0`, forgetting to also move
`DbfToolsTests`'s conditioned `ProjectReference` (and its TFM condition literal) produces a
restore-time `NU1201` — "Project is not compatible with net8.0. Project supports net10.0" (or
the reverse, depending on which side lags).

**Why it happens:** NuGet enforces that a referencing project's TFM must be compatible with
(generally, equal to or resolving to) what the referenced project supports; a `netX.0`
console app referenced by a `net(X-2).0` test leg is exactly the incompatible direction.
[CITED: learn.microsoft.com/nuget/reference/errors-and-warnings/nu1201]

**How to avoid:** Treat the four files enumerated in `05-CONTEXT.md` D-08 as one atomic change —
`Dbf2ClassGenerator.csproj` TFM, `DbfToolsTests.csproj` `TargetFrameworks` + all three
`'$(TargetFramework)'=='net8.0'` conditions, `.github/workflows/ci.yml`'s `-f net8.0` / `net8.trx`
literals, and `.claude/CLAUDE.md`'s two stale lines. A partial edit here fails the build, not
silently — which is actually the safe failure mode (compare to Pitfall 2).

**Warning signs:** `dotnet restore` reporting NU1201 immediately after a TFM bump on any one
project in the chain.

### Pitfall 4: Trusting `dotnet pack DbfTools.sln` output without a clean output directory

**What goes wrong:** A stale `.nupkg` from a previous manual pack sitting in
`bin/Release/` inflates the guard's file count, producing a false failure (or worse, masking a
real one if the stale file happens to also match the name pattern).

**Why it happens:** `dotnet pack` without `-o` writes into each project's own `bin/<Config>/`,
which is not cleaned by a normal `dotnet build`.

**How to avoid:** Always pack into a clean, dedicated output directory
(`-o artifacts/packguard`) as `05-CONTEXT.md` D-05 already specifies. Verified empirically below —
the reproduction used a scratch temp directory precisely to avoid this contamination.

## Code Examples

### Reproducing the RED baseline for the pack guard (verified live, 2026-07-14)

```bash
# Source: verified live against this repo's actual DbfTools.sln, 2026-07-14
dotnet pack DbfTools.sln -c Release -o <clean-scratch-dir>
```
Produced, on the current `master`-based state (pre-Phase-5):
```
DbfTools.1.0.0.nupkg
DbfTools.1.0.0.snupkg
DbfToCsv.1.0.0.nupkg
Dbf2ClassGenerator.1.0.0.nupkg
```
Three `.nupkg` files (the `.snupkg` is a distinct extension and does not match a `*.nupkg` glob).
This **empirically confirms** `05-CONTEXT.md` D-05's claim verbatim — the pack guard has a real,
reproduced RED state to prove itself against before `IsPackable` lands. `DbfToolsTests` did not
produce a package (it already has `<IsPackable>false</IsPackable>` explicitly set), confirming
per-project opt-out already works — the gap D-04 closes is only for projects that never set it.

### CI pack-guard step shape (pwsh, to live in `net48-smoke`)

```yaml
# Source: pattern matches the existing $mustRemain positive-control idiom in this same job
- name: Assert exactly one packable project (REPO-04)
  shell: pwsh
  run: |
    New-Item -ItemType Directory -Force -Path artifacts/packguard | Out-Null
    dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard
    $nupkgs = Get-ChildItem artifacts/packguard -Filter *.nupkg
    if ($nupkgs.Count -ne 1) {
      Write-Error "Expected exactly 1 .nupkg, found $($nupkgs.Count): $($nupkgs.Name -join ', ')"
      exit 1
    }
    if ($nupkgs[0].Name -notmatch '^DbfTools\.\d') {
      Write-Error "The single .nupkg is '$($nupkgs[0].Name)', expected DbfTools.*.nupkg"
      exit 1
    }
    Write-Host "Pack guard passed: exactly one nupkg, $($nupkgs[0].Name)"
```
This step must run AFTER `dotnet build DbfTools.sln -c Release` (it uses `--no-build`) and in
the SAME configuration (`-c Release`), per D-05's explicit lockstep note.

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|---------------|--------|
| Inline `<PackageReference Include="X" Version="Y" />` per project | Central Package Management (`Directory.Packages.props` + versionless `PackageReference`) | GA since NuGet 6.4 / SDK 7.0.100 (2022) [CITED: devblogs.microsoft.com/dotnet/introducing-central-package-management] | This repo has always used the old approach; adopting CPM is not "catching up to a recent change," it is adopting a ~4-year-old, fully stable first-party feature |
| Per-project `IsPackable=false` opt-out | Repo-wide default-deny via `Directory.Build.props` | Not a framework-version change — an established community/OSS idiom (seen verbatim in `dotnet/reproducible-builds`) | No SDK-version gate; adoptable today |
| `PublishTrimmed=true` requiring an explicit `SelfContained=true` or erroring `NETSDK1102` | `PublishTrimmed=true` automatically implies `SelfContained=true` | .NET 8 SDK [CITED: github.com/dotnet/sdk tracking issue #30104] | Strengthens the Pitfall 2 finding — trimming is *more* automatically active in net8+/net10, not less |

**Deprecated/outdated:** none directly relevant — no library API surface changes this phase.

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | `Microsoft.NET.Test.Sdk` 18.8.1 exists as a newer version than the pinned 18.7.0, and bumping is out of scope for this phase | Standard Stack — Version verification | Low. Verified live against the registry; the *existence* of 18.8.1 is [VERIFIED: nuget.org], but the *decision* to not bump is this document's own scoping judgment, not a locked CONTEXT.md decision — flag to the planner as confirmable in 2 minutes if the user wants it bumped alongside the CPM work |

**If this table is empty:** N/A — one low-risk scoping note above; every other claim in this
research was independently verified against either the live repo, the NuGet registry, an actual
`dotnet pack` run, or an official Microsoft documentation source.

## Open Questions

1. **Should `Microsoft.NET.Test.Sdk` be bumped 18.7.0 → 18.8.1 while `Directory.Packages.props` is being authored anyway?**
   - What we know: 18.8.1 is the current latest on the registry as of 2026-07-14; the jump from
     18.7.0 is two minor versions, released after this repo's Phase 1 pin.
   - What's unclear: whether a version bump belongs in a "centralize existing versions" phase or
     should be deferred to keep this phase's diff pack-boundary-focused only.
   - Recommendation: Leave at 18.7.0 for this phase (REPO-02's job is centralization, not
     upgrades) unless the user explicitly asks for it during planning. Note it so it isn't
     silently forgotten for a future phase.

2. **Does the `net48-smoke` EXE smoke step (D-12) need a `dotnet publish` step, or can it run the `bin/Release/net10.0/win-x64/DbfToCsv.exe` produced by `dotnet build`?**
   - What we know: `net48-smoke` already runs `dotnet build DbfTools.sln -c Release --no-restore`
     before the (pre-existing) test step; both console apps declare `RuntimeIdentifier=win-x64`,
     so a build (not just publish) already produces a runnable apphost `.exe` under
     `bin/Release/<tfm>/win-x64/`.
   - What's unclear: whether `PublishSingleFile=true` behavior differs meaningfully between a
     `build` output and a `publish` output for this smoke check's purposes (it does not need the
     single-file behavior — it just needs a working executable against `sample.dbf`).
   - Recommendation: Use the `dotnet build` output directly (`bin/Release/net10.0/win-x64/*.exe`)
     — cheaper, no extra publish step, and the pubxml's `PublishTrimmed=false`/guard behavior is
     specifically a *publish*-time concern (`BeforeTargets="Publish"`) that a build-only smoke
     test does not need to exercise. If the planner wants publish-path coverage too, that is a
     valid addition but is not required to satisfy TOOLS-03's "verified to still work end-to-end"
     wording.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET SDK (net10.0 targeting) | `DbfToCsv`, `Dbf2ClassGenerator` (post-D-07), `DbfToolsTests` net10.0 leg | ✓ [VERIFIED: local `dotnet --info`] | 10.0.301 | — |
| .NET SDK (netstandard2.0 targeting) | `DbfTools` library | ✓ (any SDK ≥ 2.1 can target netstandard2.0; 10.0.301 present) | 10.0.301 | — |
| .NET Runtime 8.0.x (execute, not build, net8.0 today) | Current `Dbf2ClassGenerator` (pre-Phase-5) | ✓ [VERIFIED: `Microsoft.NETCore.App 8.0.28` listed in local runtimes] | 8.0.28 | Becomes moot once D-07 lands (net10.0) |
| .NET Framework 4.8 (net48 leg execution) | `DbfToolsTests` net48 leg, `net48-smoke` CI job | ✓ (windows-latest GitHub runner preinstalls it; this repo's Phase 3 already proved it locally and in CI) | — | — |
| GitHub Actions `windows-latest` runner | `net48-smoke` job (pack guard + EXE smoke both land here) | ✓ (already in use, required check) | — | — |
| NuGet registry reachability (for version verification) | Confirming package versions during research/planning | ✓ [VERIFIED: live `curl` to `api.nuget.org/v3-flatcontainer/*`] | — | — |

**Missing dependencies with no fallback:** none.

**Missing dependencies with fallback:** none — every dependency this phase needs is already
present and already exercised by the existing CI jobs.

## Validation Architecture

### Test Framework

| Property | Value |
|----------|-------|
| Framework | MSTest 4.3.2 (`MSTest.TestFramework` + `MSTest.TestAdapter`), `Microsoft.NET.Test.Sdk` 18.7.0, `coverlet.collector` 10.0.1 — all unchanged by this phase, only their version *location* moves to `Directory.Packages.props` |
| Config file | `DbfToolsTests/DbfToolsTests.csproj` (no separate MSTest runsettings file exists) |
| Quick run command | `dotnet test DbfTools.CI.slnf -c Release -f net10.0 --filter "TestCategory!=Integration"` (net10.0 leg only, mirrors the current `test` job) |
| Full suite command | `dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release -f net48 --filter "TestCategory!=Integration"` (net48 leg, mirrors `net48-smoke`) **plus** the net10.0 leg above — both TFMs must be green |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| REPO-01 | `Directory.Build.props` exists at root and is honored by every project | build-config assertion | `dotnet build DbfTools.sln -c Release` succeeds; manual/CI grep confirms no per-project TFM override was accidentally hoisted | ❌ Wave 0 — no existing check asserts props-file presence |
| REPO-02 | No `.csproj` carries an inline `PackageReference` `Version=`; CPM active | build-config assertion | `git grep -n 'PackageReference.*Version=' -- '*.csproj'` returns zero matches outside `Directory.Packages.props`'s own `PackageVersion` items; `dotnet restore DbfTools.sln` succeeds under `ManagePackageVersionsCentrally=true` | ❌ Wave 0 — new grep-based CI or pre-merge check |
| REPO-03 | Console apps use `ProjectReference`, never `PackageReference`, to `DbfTools` | build-config assertion | `git grep -n 'PackageReference Include="DbfTools"'` returns zero matches | ❌ Wave 0 — new grep-based check (cheap; consider adding to the existing CONS-02-style guard step) |
| REPO-04 | Exactly one packable project; CI packs by explicit path (Phase 6), guarded in Phase 5 | integration (CI) | `dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard` → exactly 1 `.nupkg` named `DbfTools.*` | ❌ Wave 0 — new `net48-smoke` step (D-05), RED-first required |
| TOOLS-01 | Both console tools build on one consistent, current TFM via `ProjectReference` | build | `dotnet build DbfTools.sln -c Release` succeeds; `grep TargetFramework` on both `.csproj` shows `net10.0` | ❌ Wave 0 — no existing check asserts TFM equality across the two console projects |
| TOOLS-02 | `PublishTrimmed=false`, hazard note in `FolderProfile.pubxml`, fail-closed guard present | build-config + negative test | `dotnet publish DbfToCsv/DbfToCsv.csproj -c Release -p:PublishTrimmed=true` MUST fail with the `BanPublishTrimmed` error text (RED-first per D-11); default publish (no override) MUST succeed | ❌ Wave 0 — new manual/CI negative-test step |
| TOOLS-03 | Both tools run end-to-end against a real DBF file and produce correct output | integration (CI, EXE-level) | `net48-smoke` EXE smoke step: run built `DbfToCsv.exe` and `Dbf2ClassGenerator.exe` against `DbfToolsTests/sample.dbf`, assert row count + specific cell values in the produced CSV/class output (never byte-equality) | ❌ Wave 0 — new `net48-smoke` step (D-12), first-ever coverage for `DbfToCsv` |
| (regression) | Every Phase 1–3 test still green from new paths | regression | `dotnet test DbfTools.CI.slnf -f net10.0` (was net8.0) TRX floor 70; `dotnet test DbfToolsTests/DbfToolsTests.csproj -f net48` TRX floor 65 | ✅ exists — floors/gates already in `ci.yml`, only the `-f`/TRX-filename literals change (D-08) |

### Sampling Rate

- **Per task commit:** `dotnet build DbfTools.sln -c Release` (fast structural check — catches
  NU1201, missing `IsPackable`, broken CPM references immediately)
- **Per wave merge:** Full `test` + `net48-smoke` CI run (both required checks), including the
  new pack-guard and EXE-smoke steps once they land
- **Phase gate:** All five roadmap success criteria reproduced from a fresh clone — this is a
  brownfield build-config phase, so "fresh clone builds and packs correctly" IS the phase gate,
  not a separate concern

### Wave 0 Gaps

- [ ] Pack-guard CI step in `net48-smoke` — must land RED-first against the empirically
      reproduced three-`.nupkg` baseline above, BEFORE `Directory.Build.props`/`IsPackable` (D-05, D-06 doctrine)
- [ ] `BanPublishTrimmed` MSBuild `<Target>` in `DbfToCsv.csproj` — must be proven RED-first by
      temporarily forcing `-p:PublishTrimmed=true` and observing the `<Error>` fire, then reverting (D-11)
- [ ] EXE smoke step in `net48-smoke` — no existing test exercises `DbfToCsv.exe` at all (D-12
      notes this is `DbfToCsv`'s first-ever coverage); `Dbf2ClassGenerator` has partial coverage
      via `GeneratorRoundTripTests` but not at the EXE level
- [ ] A grep-based (or equivalent) check confirming zero inline `PackageReference Version=`
      remain outside `Directory.Packages.props` — not currently asserted anywhere

*(No gaps around MSTest/coverlet infrastructure itself — that is Phase 1–3's completed work and
is reused unchanged.)*

## Security Domain

### Applicable ASVS Categories

This phase has no user-facing input surface, no authentication, no session state, and no network
listener — it is internal build tooling for two offline console apps and a class library. Most
ASVS categories are structurally not applicable.

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V1 Architecture | yes | Packable-boundary default-deny (D-04) IS an architectural access-control decision in miniature — "only this one artifact may leave the build as a distributable package." Treated with the same rigor as any authorization boundary. |
| V2 Authentication | no | No auth surface introduced or touched this phase (GitHub Packages auth is Phase 6/AUTH-*) |
| V3 Session Management | no | N/A — console apps, no sessions |
| V4 Access Control | no | N/A — no multi-principal access model |
| V5 Input Validation | no | No new input surface; `DbfToCsv`/`Dbf2ClassGenerator` CLI argument parsing (`CommandLineParser`) is unchanged by this phase |
| V6 Cryptography | no | N/A |

### Known Threat Patterns for this stack

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Wrong project accidentally packed and published (supply-chain: a console `.exe`'s dependency tree shipped as a "library" package) | Tampering / Elevation of Privilege (of the packaging pipeline) | Default-deny `IsPackable` (D-04) + CI pack-guard detection (D-05) + explicit-path pack in Phase 6 (D-06) — defense in depth across declaration, detection, and containment |
| Reflection-based property mapping silently mis-mapping data after a trim pass | Tampering (silent data corruption, not a crash) | Fail-closed `BanPublishTrimmed` MSBuild target (D-11) — this IS the ASVS-relevant control for this phase; it is a data-integrity guard implemented as a build-time hard-fail rather than a runtime check, which is the strongest possible enforcement point (it cannot ship at all) |
| A machine-pinned absolute path (`D:\Dropbox\...`) committed as a build input | Information Disclosure (developer machine/directory structure leaked in a public-facing artifact, low severity here since repo is private) + Tampering (build breaks on any other machine) | Repo-relative `PublishDir` (D-10) — same disease class this whole milestone exists to kill (per `05-CONTEXT.md`'s own framing re: the gitignored obfuscated DLL) |

## Sources

### Primary (HIGH confidence)
- Live repo files, read directly on 2026-07-14: `DbfTools/DbfTools.csproj`, `DbfToCsv/DbfToCsv.csproj`,
  `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj`, `DbfToolsTests/DbfToolsTests.csproj`,
  `.github/workflows/ci.yml`, `DbfTools.sln`, `DbfTools.CI.slnf`, `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`,
  `DbfToCsv/FodyWeavers.xml`, `.gitignore`, `rulesets/master.json`, `.claude/CLAUDE.md`
- `dotnet pack DbfTools.sln -c Release -o <scratch>` — executed live, 2026-07-14, confirmed 3 `.nupkg` + 1 `.snupkg`
- `dotnet --info` — executed live, confirmed installed SDKs (9.0.315, 10.0.301) and runtimes (8.0.11, 8.0.28, 9.0.17, 10.0.9)
- `api.nuget.org/v3-flatcontainer/<id>/index.json` — queried live for all 6 packages this phase touches

### Secondary (MEDIUM confidence)
- [Central Package Management | Microsoft Learn](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management) — CPM mechanics, `ManagePackageVersionsCentrally`, `PackageVersion`, `VersionOverride`, `GlobalPackageReference`, SDK/NuGet version floor
- [Introducing Central Package Management - .NET Blog](https://devblogs.microsoft.com/dotnet/introducing-central-package-management/) — GA timeline
- [dotnet/reproducible-builds Directory.Build.props](https://github.com/dotnet/reproducible-builds/blob/main/Directory.Build.props) — live example of the exact default-deny `IsPackable` idiom used in a Microsoft-maintained repo
- [MSBuild properties for Microsoft.NET.Sdk | Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props) — `Directory.Build.props` discovery mechanics
- [dotnet pack command | Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-pack) — `IsPackable` gating confirmation
- [.NET 8 and .NET 9 will reach End of Support on November 10, 2026 - .NET Blog](https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/) — EOS date for D-07's rationale
- [Visual Studio publish profiles (.pubxml) | Microsoft Learn](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/visual-studio-publish-profiles) — pubxml > csproj precedence
- [dotnet/sdk#30104 "PublishTrimmed should imply self-contained"](https://github.com/dotnet/sdk/issues/30104) — confirms .NET 8+ automatic `SelfContained` implication
- [NuGet Error NU1201 | Microsoft Learn](https://learn.microsoft.com/en-us/nuget/reference/errors-and-warnings/nu1201) — cross-TFM `ProjectReference` incompatibility

### Tertiary (LOW confidence)
- None used as the basis for any claim in this document — every finding above was either
  independently reproduced against the live repo/registry or corroborated by an official
  Microsoft Learn / Microsoft-maintained-repo source.

## Metadata

**Confidence breakdown:**
- Standard stack (CPM, `Directory.Build.props`, pack gating): HIGH — first-party MSBuild/NuGet
  features, confirmed via official docs AND independently reproduced against this repo's actual
  `dotnet pack` output
- Architecture (packable-boundary pattern, publish-trim guard): HIGH — the exact `IsPackable`
  default-deny idiom was found live in a Microsoft-maintained repo, not just described in prose;
  the `<Error>` guard target is standard MSBuild syntax with no version-gate risk
- Pitfalls (NU1201, pubxml precedence, PublishTrimmed-implies-SelfContained): HIGH — each is
  independently documented by Microsoft (an official GitHub issue tracking the exact SDK
  behavior change, and the canonical NU1201 error-code reference page)
- TOOLS-03 verification approach (EXE smoke in `net48-smoke`): MEDIUM — the *placement* rationale
  (only Windows job with the win-x64 apphosts) is sound and empirically grounded in this repo's
  own CI structure, but the exact assertion code is new and unexercised until planning specifies it

**Research date:** 2026-07-14
**Valid until:** 30 days for the MSBuild/NuGet mechanics (stable, first-party, no fast-moving
API surface); re-check the `.NET 8 EOS` / `.NET 10 LTS` dates and the `Microsoft.NET.Test.Sdk`
latest-version note if this phase is replanned after 2026-08-13.
