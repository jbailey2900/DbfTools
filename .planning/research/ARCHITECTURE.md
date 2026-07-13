# Architecture Research

**Domain:** .NET library consolidation & packaging (repo/solution restructuring, not parser internals)
**Researched:** 2026-07-13
**Confidence:** MEDIUM (established .NET tooling conventions, cross-checked against Microsoft/GitHub official docs and multiple independent sources; no single canonical spec exists for "repo layout," so treat structural recommendations as strong convention, not law)

## Standard Architecture

### Target End-State Overview

```
┌───────────────────────────────────────────────────────────────────────┐
│  External consumer (separate repo)                                    │
│  Crossbow (.NET Framework 4.8 console app)                            │
│  PackageReference DbfTools 1.0.0  (GitHub Packages, PAT-authenticated)│
└───────────────────────────────────┬───────────────────────────────────┘
                                    │ NuGet restore (published .nupkg)
┌───────────────────────────────────┴───────────────────────────────────┐
│  DbfTools repo (this repo) — ONE solution, ONE shipping library       │
│                                                                         │
│  src/DbfTools/                    netstandard2.0, package id "DbfTools"│
│    DbfReader.cs + DtDbfReader.cs  (partial class, untouched internals)│
│    DbfFieldReader.cs                                                  │
│    Structs/DbfHeader.cs, FieldDescriptor.cs                            │
│         │                    │                    │                   │
│         │ ProjectReference   │ ProjectReference    │ ProjectReference  │
│         ▼                    ▼                    ▼                   │
│  src/DbfToCsv/          src/Dbf2ClassGenerator/  tests/DbfTools.Tests/│
│  (console, net8.0)      (console, net8.0)        (MSTest, net8.0,    │
│                                                    synthetic fixtures) │
│                                                                         │
│  tests/DbfTools.Net48SmokeTests/   ← NEW, the crux of Q5              │
│  (net48, ProjectReference to src/DbfTools, proves real net48 load)     │
│                                                                         │
│  Directory.Build.props / Directory.Packages.props   (repo root)       │
│  .github/workflows/ci.yml (build+test, all TFMs incl. net48 job)      │
│  .github/workflows/release.yml (tag → pack → PAT-publish, + pack      │
│      smoke test consuming the actual .nupkg from net48)               │
└─────────────────────────────────────────────────────────────────────────┘
```

### Component Responsibilities (post-consolidation)

| Component | Responsibility | Notes |
|-----------|----------------|-------|
| `src/DbfTools` | Sole shipping library, netstandard2.0, package id/namespace `DbfTools` | Only project ever `dotnet pack`ed |
| `src/DbfToCsv` | Console app, ProjectReference to DbfTools | In-repo, always builds against tip-of-tree source |
| `src/Dbf2ClassGenerator` | Console app, ProjectReference to DbfTools | Same |
| `tests/DbfTools.Tests` | Correctness oracle — synthetic byte-level fixtures for every DBF field type, runs on a modern TFM (net8.0) | Fast inner-loop regression suite |
| `tests/DbfTools.Net48SmokeTests` | **Runtime compatibility oracle** — proves the netstandard2.0 assembly actually loads and executes correctly hosted in net48 | New project; this is what makes the netstandard2.0 claim verifiable rather than assumed |
| `Directory.Build.props` | Shared MSBuild properties across every project (LangVersion, Nullable, RepositoryUrl, deterministic build, SourceLink) | Repo root |
| `Directory.Packages.props` | Central Package Management — one version per package id (MSTest, coverlet, CsvHelper, Costura.Fody if kept) | Repo root |
| `DbfTools.sln` | Developer convenience for Visual Studio; not load-bearing for CI | Root |
| Crossbow (external repo) | Downstream consumer, PackageReference only, never ProjectReference | Cutover is the last step, not part of this repo |

## Answers to the Specific Questions

### Q1 — `src/` + `tests/` vs flat-at-root

**Recommendation: adopt `src/` + `tests/`.** This is the dominant convention in current .NET OSS (ASP.NET Core and most actively maintained libraries use it), and it earns its keep here specifically because after consolidation the repo will contain a mix of "things that get packed" (`src/DbfTools`) and "things that never get packed" (console apps, two test projects) — the folder split makes that distinction visible at a glance and lets CI glob `src/**/*.csproj` for pack candidates without an allowlist.

For a 4-5 project repo the *organizational* win is modest, but the *packaging clarity* win is real: it prevents someone later adding `dotnet pack` to a workflow matcher that accidentally sweeps up a console app.

**Trade-offs of moving files:**
- `git mv` preserves history via rename detection (content similarity heuristic, not an explicit "this is a rename" marker) — `git log --follow` and `git blame` keep working as long as the move commit doesn't also rewrite the file's content.
- Do the physical move as **its own commit with zero code changes** — if breaking API changes and the folder move land in the same commit, the diff stops reading as a rename and history gets murkier for no benefit.
- Cost is one-time and mechanical: update `.csproj` paths, the `.sln` project entries, and any hardcoded relative paths (e.g., the test fixture path fix already planned for `sample.dbf`).
- Given the milestone already deletes `DbfToolsNet` and both `.nrproj` files, doing the move in the *same window* (after netstandard2.0 is proven, see Q4) means you're not reshuffling a project you're about to delete anyway.

### Q2 — `Directory.Build.props` / `Directory.Packages.props`

**Worth it, yes**, even at this size, because after consolidation you'll have one library + two console apps + two test projects, several of which currently disagree on TFM and none of which centrally pin package versions (MSTest 2.2.10 in one project, `Microsoft.NET.Test.Sdk` in another, `CommandLineParser` referenced from three separate `.csproj` files today).

- **`Directory.Build.props`** (repo root, auto-discovered by MSBuild walking up the tree): shared, non-package build settings — `LangVersion`, `Nullable`, `ImplicitUsings`, `Deterministic`, `RepositoryUrl`, `Authors`/`Company`, common analyzer settings, and (recommended) `<ContinuousIntegrationBuild>` + SourceLink wiring for the packed library. Keep it thin — global settings only, not per-project overrides.
- **`Directory.Packages.props`** (repo root, `ManagePackageVersionsCentrally=true`): one `<PackageVersion>` entry per package id (MSTest, `Microsoft.NET.Test.Sdk`, `coverlet.collector`, `CsvHelper`, `Costura.Fody` if retained). Individual `.csproj` files then use bare `<PackageReference Include="X" />` with no version. This directly prevents the version drift already visible in the current stack (MSTest 2.2.10 pinned nowhere authoritative).
- Explicitly **not** a place to put per-project things like `<TargetFramework>` (that varies deliberately: netstandard2.0 for the library, net8.0 for consumers, net48 for the smoke test) — those stay in each `.csproj`.

### Q3 — Console apps: ProjectReference vs PackageReference; console app TFM

**ProjectReference, unambiguously**, for the in-repo console apps. They live in the same repo/solution as the library; PackageReference would mean round-tripping every local change through `dotnet pack` + a NuGet feed just to test a one-line change in `DbfReader.cs` — pure friction with no safety benefit, since these apps aren't validating the *packaging*, just the *code*. Reserve PackageReference for the one place it actually matters: the external consumer (Crossbow) and the dedicated pack-smoke-test (Q5).

**Console app TFM:** the library is netstandard2.0, which any current TFM (net8.0, net9.0, net10.0) can reference directly — no compatibility question there. The actual problem named in the requirements is that `DbfToCsv` (net10.0) and `Dbf2ClassGenerator` (net8.0) disagree today. Recommend **consolidating both onto net8.0** (current LTS) rather than net10.0 — LTS gives longer support windows for tools that aren't performance-critical, and it matches the TFM already used by the test project, keeping the whole non-library part of the repo on one version. (Net10.0 would also work; the requirement is consistency, not which LTS/STS is chosen — net8.0 is the safer default because it's already used elsewhere in the repo.)

One adjacent observation worth flagging for the roadmap even though it's not this question: `DbfToCsv` currently uses **both** `Costura.Fody` and a `PublishSingleFile` publish profile — these solve the same problem (embedding dependencies into one exe) two different ways, and modern SDK single-file publish makes Costura.Fody largely redundant. Not required by this milestone, but worth a one-line cleanup note since the console apps are being touched anyway.

### Q4 — Sequencing (the core deliverable)

**Dependency graph — what truly gates what:**

```
[1] Characterization tests on CURRENT code
    (synthetic byte-level fixtures, all field types, fix hardcoded sample.dbf path)
              │
              │  must exist before touching behavior — this is the regression
              │  oracle for every step below
              ▼
[2] Breaking API changes, still on net8.0 SDK-style DbfTools
    (ArrayList → List<FieldDescriptor>, stop swallowing exceptions,
     bounds-checked reads, remove CommandLineParser + Options.cs)
              │
              │  fast inner loop (net8.0 only) — do this BEFORE introducing
              │  a second TFM so failures are unambiguously about the API,
              │  not about targeting
              ▼
[3] Retarget DbfTools.csproj → netstandard2.0
    + add tests/DbfTools.Net48SmokeTests (net48, ProjectReference)
              │
              │  HARD GATE: DbfToolsNet must NOT be deleted until this step's
              │  net48 smoke test is green. This is the fallback-until-proven
              │  discipline — netstandard2.0 is a claim, not a fact, until a
              │  real net48 process has loaded and exercised the assembly.
              ▼
[4] Delete DbfToolsNet + both .nrproj files
              │
              │  only reachable once [3] is proven; from here there is only
              │  ONE library source tree, satisfying the milestone's core
              │  consolidation goal
              ▼
[5] Repo restructure: src/ + tests/ folders, Directory.Build.props,
    Directory.Packages.props, console app TFM consolidation
              │
              │  orthogonal to correctness — could technically happen earlier,
              │  but doing it after [4] means you never move a project (DbfToolsNet)
              │  that's about to be deleted, and you don't conflate "moved files"
              │  diffs with "changed behavior" diffs from [2]/[3]
              ▼
[6] CI workflow: build + test (incl. net48 smoke test as a REQUIRED job)
              │
              │  depends on final project paths from [5]; the net48 smoke
              │  test job must be wired in as a gate here, not added later,
              │  or regressions in net48 compatibility ship silently
              ▼
[7] Pack + GitHub Packages auth (PAT/read:packages, nuget.config)
    — can be prepared IN PARALLEL with [6], not gated by it
              │
              ▼
[8] Tag v1.0.0 → CI packs, runs the pack-smoke-test (Q5b), publishes
              │
              │  the pack-smoke-test in THIS step is a second, stronger
              │  verification than the ProjectReference-based smoke test in
              │  [3]/[6] — it consumes the actual .nupkg, catching packaging
              │  bugs (wrong lib/ folder, nuspec issues) that ProjectReference
              │  can never catch
              ▼
[9] Crossbow cutover: update namespace (DbfToolsNet → DbfTools) and any
    breaking-API call sites, switch hint path → PackageReference,
    restore using the PAT from [7], build, run
              │
              │  final validation: real net48 consumer in a REAL separate
              │  repo, not a smoke test standing in for it
              ▼
Core Value achieved: "Crossbow builds from a clean checkout, no manual DLL steps"
```

**True dependencies (must be ordered):**
- [1] before [2] — no regression oracle, no safe breaking changes.
- [2] before/with [3] — fewer moving parts per step; don't debug "is it the API change or the retarget" simultaneously.
- [3] before [4] — never delete the only proven-working fallback until the replacement is proven, not just built.
- [7] before [9] — Crossbow cannot restore without auth solved.
- [8] before [9] — nothing to cut over to until a version is actually published.
- [6]'s net48 job should exist before [8] ships anything, so the release pipeline itself is guarded, not just the dev-loop CI.

**Things that are NOT hard-ordered (parallelizable / flexible):**
- [5] (restructure) and [7] (auth/PAT prep) have no dependency on each other — auth can be solved anytime, restructuring can happen anytime after [4] (or even before, at modest extra care).
- Console app TFM consolidation (part of [5]) has no dependency on the netstandard2.0 retarget completing — it could happen as early as [2], since it only touches the console `.csproj` files.
- Removing `CommandLineParser`/`Options.cs` from the library (part of [2]) doesn't depend on the retarget either; it's independent of TFM.
- Directory.Build.props / Directory.Packages.props could be introduced at step [1] with no risk — doing it later is a sequencing *preference* for clean diffs, not a technical requirement.

**What must be TRUE before Crossbow can switch off its hint path:**
1. `DbfTools` package is published at a resolvable version (v1.0.0) on GitHub Packages.
2. The PAT/`nuget.config` auth path is solved and documented (both locally and — if Crossbow has its own CI — in that CI too).
3. The package has been proven, in *this* repo's CI, to load and execute under net48 (steps [3] and [8]) — otherwise the first real proof happens inside Crossbow's build, which is exactly the failure mode this whole milestone exists to prevent.
4. Crossbow's own source has been updated for the namespace change and any breaking API usage (`ArrayList` casts, reliance on swallowed exceptions, etc.) — this is Crossbow-repo work, but it is *sequenced after* DbfTools ships v1.0.0, not before, since the breaking changes must be final and versioned before Crossbow codes against them.

### Q5 — Verifying netstandard2.0 actually works under net48 (the crux)

Yes, this is testable in CI, and it should be tested with **two complementary layers**, not one:

**Layer 1 — ProjectReference smoke test (fast, always-on).** Add `tests/DbfTools.Net48SmokeTests`, an SDK-style `net48` test project (MSTest or xUnit) that `ProjectReference`s `src/DbfTools` directly and runs a meaningful subset (or all) of the synthetic-fixture tests. GitHub-hosted `windows-latest` runners ship the .NET Framework 4.8 targeting pack and MSBuild preinstalled, so this project builds and runs via the ordinary `actions/setup-dotnet` + `dotnet test` steps — no extra `setup-msbuild` action needed for an SDK-style net48 project. This runs on every PR and proves the *code* is correct when executed under the net48 CLR, and would surface classic netstandard2.0/net48 friction (e.g., `System.ValueTuple`/facade binding-redirect mismatches) immediately if it ever occurred. Because the library has zero of its own `PackageReference`s once `CommandLineParser` is removed, this risk is low today — but it's exactly the kind of risk that reappears silently if a future PR adds a dependency, which is why this must be a **permanent CI gate**, not a one-time manual check.

**Layer 2 — Pack-smoke-test (release-time, catches packaging bugs Layer 1 can't).** ProjectReference tests the *source*; they cannot catch bugs in the *.nupkg itself* — wrong `lib/netstandard2.0/` targeting in the nuspec, a dependency group mismatch, or metadata errors. In the release workflow (triggered by the version tag), after `dotnet pack` produces the `.nupkg`, add a step that: publishes it to a throwaway local folder-based NuGet feed, then restores/builds/runs a minimal net48 console project (or reuses the smoke test project's assembly, if reconfigured to install-from-nupkg-not-project-reference for this one job) against that feed. This is the only way to prove "the thing Crossbow will actually restore" works — a ProjectReference test can be green while the real package is broken.

Recommend Layer 1 in the standard CI workflow (`ci.yml`, every push/PR) and Layer 2 specifically in the release workflow (`release.yml`, tag-triggered), since it needs pack output that only exists at release time.

### Q6 — Where the partial-class split and `Structs/` folder should land

No internal reorganization — this is explicitly out of scope per the milestone framing ("do NOT redesign the DBF parser's internals"). `DbfReader.cs` + `DtDbfReader.cs` (partial class) and `Structs/DbfHeader.cs` + `Structs/FieldDescriptor.cs` move as a unit, mechanically, from `DbfTools/` to `src/DbfTools/` — same relative layout, same partial-class relationship, same `Structs/` subfolder. There is no packaging or build reason to split them further; a netstandard2.0 class library has no folder-to-namespace enforcement the way some other ecosystems do.

The one optional, very low-priority freebie: the struct is named `DBFHeader` (inconsistent casing vs. `DbfHeader.cs`'s filename and vs. `FieldDescriptor`). Since breaking changes are already permitted this milestone, renaming it to `DbfHeader` for consistency could ride along with the other breaking API changes in step [2] — but it's a nice-to-have, not a reason to touch the architecture, and shouldn't gate anything.

### Q7 — Solution structure

**Keep one `.sln`.** There is no scenario here (single library, two console apps, two test projects, one consumer external to the repo) that benefits from multiple solutions — that pattern only pays off at a scale this repo doesn't have.

**Solution folders:** optional, cosmetic, Visual-Studio-only (they don't need to mirror disk layout, but for clarity they should — a "src" solution folder containing `DbfTools`/`DbfToCsv`/`Dbf2ClassGenerator`, a "tests" solution folder containing both test projects). Zero effect on CI.

**Does the `.sln` matter for CI?** Not much, and where it does, prefer targeting individual projects over the solution:
- `dotnet build DbfTools.sln` / `dotnet test DbfTools.sln` work fine and are a reasonable "does everything compile" smoke step.
- For `dotnet pack`, **explicitly target `src/DbfTools/DbfTools.csproj`**, never the `.sln` — packing the solution risks accidentally producing `.nupkg`s for the console apps or test projects if someone later adds packable metadata to them by mistake. This is a small but real footgun worth designing out now rather than relying on discipline later.
- For `dotnet test`, prefer an explicit test-project glob (`tests/**/*.csproj`) or naming the two test projects directly, so CI doesn't need to know about the console apps at all in that job.

## Anti-Patterns to Avoid

### Anti-Pattern 1: Deleting the fallback before the replacement is proven
**What people do:** Retarget the library to netstandard2.0, see it compile, and immediately delete `DbfToolsNet` because "netstandard2.0 covers net48 anyway."
**Why it's wrong:** Compiling is not the same as loading correctly at runtime under net48 (see Q5 — facade/binding-redirect issues are a real, documented failure mode). If the only proof is "it compiled," there's no way back once `DbfToolsNet` is gone and the .nrproj files are deleted.
**Instead:** Gate the deletion on a green net48 smoke test (Q4 step [3] → [4]).

### Anti-Pattern 2: Packing the whole solution
**What people do:** `dotnet pack DbfTools.sln` in the release workflow because it's the simplest command.
**Why it's wrong:** Without explicit `<IsPackable>false</IsPackable>` discipline on every non-library project, this can silently produce and publish unwanted packages for console apps or test projects.
**Instead:** Always pack the specific library project path, never the solution.

### Anti-Pattern 3: Bundling the folder move with behavior changes
**What people do:** Do the `git mv` to `src/`/`tests/` in the same commit as breaking API changes or the netstandard2.0 retarget, "since we're already touching everything."
**Why it's wrong:** Destroys the rename-detection signal in the diff, makes `git blame`/`--follow` less useful, and conflates two independent risk categories in one review.
**Instead:** Move-only commits, separate from behavior-change commits (Q1, Q4).

## Integration Points

### External Consumer

| Consumer | Integration Pattern | Notes |
|----------|---------------------|-------|
| Crossbow (net48, separate repo) | `PackageReference` to `DbfTools` via GitHub Packages, PAT-authenticated `nuget.config` | Last step in the sequence (Q4 step [9]); gated on package publish + auth solved + net48 verified in this repo's own CI first |

### Internal Boundaries

| Boundary | Communication | Notes |
|----------|----------------|-------|
| `src/DbfTools` ↔ `src/DbfToCsv`, `src/Dbf2ClassGenerator` | `ProjectReference` | In-repo, same solution, always tip-of-tree |
| `src/DbfTools` ↔ `tests/DbfTools.Tests` | `ProjectReference` (net8.0) | Correctness oracle, synthetic fixtures |
| `src/DbfTools` ↔ `tests/DbfTools.Net48SmokeTests` | `ProjectReference` (net48) | Runtime-compatibility oracle — the answer to Q5 layer 1 |
| Release workflow ↔ freshly packed `.nupkg` | Local throwaway NuGet feed + net48 consumer | The answer to Q5 layer 2 — proves the actual artifact, not the source |

## Sources

- [System.ValueTuple compatibility issue between net48 and netstandard2.0 — dotnet/runtime #84618](https://github.com/dotnet/runtime/issues/84618) — MEDIUM confidence (official repo issue, cross-checked pattern appears in multiple independent GitHub issues)
- [System.Net.Http assembly binding redirect behavior, net4.x + netstandard2.0 — dotnet/docs #46894](https://github.com/dotnet/docs/issues/46894) — MEDIUM confidence
- [Central Package Management — Microsoft Learn (NuGet docs)](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management) — MEDIUM confidence (official docs)
- [Introducing Central Package Management — .NET Blog](https://devblogs.microsoft.com/dotnet/introducing-central-package-management/) — MEDIUM confidence (official)
- [Directory.Build.props & Directory.Packages.props — ryanbuening.com](https://ryanbuening.com/posts/central-package-management/) — MEDIUM confidence (corroborates official docs)
- [Building and testing .NET — GitHub Docs](https://docs.github.com/en/actions/tutorials/build-and-test-code/net) — MEDIUM confidence (official GitHub docs)
- [GitHub Actions for .Net Full Framework: Build and Test — DEV Community](https://dev.to/felipetofoli/github-actions-for-net-full-framework-build-and-test-299h) — LOW/MEDIUM (community source, consistent with general knowledge that windows-latest ships net48 targeting pack)
- [.NET project structure gist — David Fowler (ASP.NET Core architect)](https://gist.github.com/davidfowl/ed7564297c61fe9ab814) — MEDIUM confidence (recognized authority in .NET community)
- [Standard .NET Project Layout](https://dotnet-template.github.io/project-layout/) — LOW/MEDIUM (community convention documentation)
- [Working with the NuGet registry — GitHub Docs (GitHub Packages)](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry) — MEDIUM confidence (official)
- [GitHub Packages: Private NuGet Packages via GitHub Actions — GeoffHudik.com](https://geoffhudik.com/tech/2020/10/04/github-packages-private-nuget-packages-via-github-actions/) — LOW/MEDIUM (community, corroborated by official docs on PAT scope requirements)
- Project-internal sources: `.planning/PROJECT.md`, `.planning/codebase/ARCHITECTURE.md`, `.planning/codebase/STRUCTURE.md`, `.planning/codebase/STACK.md` (2026-07-13 codebase mapping) — HIGH confidence (direct inspection of this repo)

---
*Architecture research for: .NET library repo/solution consolidation and packaging*
*Researched: 2026-07-13*
