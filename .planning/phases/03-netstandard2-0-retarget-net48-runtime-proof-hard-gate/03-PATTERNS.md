# Phase 3: netstandard2.0 Retarget + net48 Runtime Proof (HARD GATE) - Pattern Map

**Mapped:** 2026-07-14
**Files analyzed:** 9 (7 modified, 2 new-but-already-present, 1 CI dir that does not exist)
**Analogs found:** 5 exact/role-match / 9 (in-repo). 3 items have **no in-repo analog** and are flagged explicitly.

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `DbfTools/DbfTools.csproj` | config (csproj) | build-config | itself (current content, before edit) | exact — edit in place |
| `DbfToolsTests/DbfToolsTests.csproj` | config (csproj) | build-config | `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj`, `DbfToCsv/DbfToCsv.csproj` (as TFM-conditioning precedent — see caveat below) | role-match, weak |
| `DbfToolsTests/Fixtures/DbfFileBuilder.cs` (FieldSpec init→set) | model/fixture | transform | itself (current content) | exact — edit in place |
| `DbfToolsTests/GlobalUsings.cs` | config | n/a | itself | exact — edit in place (LangVersion is fixed in csproj, not this file) |
| `DbfToolsTests/GeneratorRoundTripTests.cs` | test | request-response (round-trip) | itself, conditionally excluded via `Compile Remove` | exact — no code edit, csproj-level exclusion only |
| `DbfTools/AssemblyInfo.cs` | config (assembly attrs) | n/a | itself | exact — **read-only, do not touch** |
| `.github/workflows/ci.yml` (new) | CI pipeline | event-driven (push/PR trigger) | **none in this repo** | **no analog** |
| `rulesets/master.json` | config (GitHub ruleset) | n/a | **already exists in repo** — not new | pre-existing, verify only |
| `DbfTools.CI.slnf` (new) | config (solution filter) | n/a | **none in this repo** (only `DbfTools.sln` exists) | **no analog** |
| `.planning/config.json` (`git.branching_strategy`) | config | n/a | itself (current content) | exact — edit in place |
| `DbfToolsNet/**` | (frozen) | n/a | n/a | **must not change — verify via `git diff --exit-code`** |

## Pattern Assignments

### `DbfTools/DbfTools.csproj` (config, build-config)

**Analog:** itself — this is a targeted single-line edit, not a copy-from-elsewhere pattern.

**Current full content** (`DbfTools/DbfTools.csproj:1-29`):
```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <LangVersion>12.0</LangVersion>
    <AssemblyVersion>1.0.0716.2252</AssemblyVersion>
    <FileVersion>1.0.0716.2252</FileVersion>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <DebugType>portable</DebugType>
    <IncludeSymbols>true</IncludeSymbols>
    <SymbolPackageFormat>snupkg</SymbolPackageFormat>
  </PropertyGroup>

</Project>
```

**Required change:** line 4 only — `<TargetFramework>net8.0</TargetFramework>` →
`<TargetFramework>netstandard2.0</TargetFramework>`. `<LangVersion>12.0</LangVersion>` (line 7) is
already present per D-18 — **leave untouched**. No other property in this file is in scope
(COMPAT-05's `System.Data`/`DataTable` question is a verify-don't-assume item per CONTEXT.md
Discretion — if it fails, the fix is an explicit `<PackageReference Include="System.Data.Common" />`
here, but do not add it speculatively).

---

### `DbfToolsTests/DbfToolsTests.csproj` (config, build-config → multi-target)

**Analog:** itself for the base shape; the repo has **no existing multi-targeted `.csproj`** to copy
a TFM-conditioning idiom from — `Dbf2ClassGenerator.csproj` and `DbfToCsv.csproj` are single-target
(net8.0 and net10.0 respectively) and contain no `Condition=` attributes on `ItemGroup`/`PackageReference`.
This means the TFM-conditioned `PackageReference`/`ProjectReference`/`Compile Remove` syntax must be
written from first principles (standard MSBuild `Condition="'$(TargetFramework)'=='net8.0'"` idiom),
not copied from a sibling project.

**Current full content** (`DbfToolsTests/DbfToolsTests.csproj:1-31`):
```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>

    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.7.0" />
    <PackageReference Include="MSTest.TestAdapter" Version="4.3.2" />
    <PackageReference Include="MSTest.TestFramework" Version="4.3.2" />
    <PackageReference Include="coverlet.collector" Version="10.0.1" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\DbfTools\DbfTools.csproj" />
    <!-- Lets GeneratorRoundTripTests assert that Dbf2ClassGenerator's OUTPUT is actually readable by
         DbfReader. The two were allowed to drift out of contract with each other (CR-04). -->
    <ProjectReference Include="..\Dbf2ClassGenerator\Dbf2ClassGenerator.csproj" />
  </ItemGroup>

  <ItemGroup>
    <None Include="sample.dbf" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>

</Project>
```

**Required changes, each tied to a D-02 blocker:**
1. Line 4: `<TargetFramework>net8.0</TargetFramework>` → `<TargetFrameworks>net8.0;net48</TargetFrameworks>`
   (note the plural element name — mandatory when using `$(TargetFrameworks)`).
2. Add `<LangVersion>12.0</LangVersion>` inside the `PropertyGroup` (D-02b — `GlobalUsings.cs`'s
   `global using` needs C# 10+, and net48's default is 7.3).
3. Line 16 (`coverlet.collector`): add `Condition="'$(TargetFramework)'=='net8.0'"` on the
   `PackageReference` (D-02a — 10.0.1 has no `net462`/`netstandard2.0` build asset and will hard-fail
   net48 **restore**, not just build).
4. Line 23 (`Dbf2ClassGenerator` ProjectReference): add
   `Condition="'$(TargetFramework)'=='net8.0'"` (D-02d — a net8.0-only project cannot be referenced
   from the net48 leg).
5. New `<Compile Remove="GeneratorRoundTripTests.cs" Condition="'$(TargetFramework)'!='net8.0'" />`
   in an `ItemGroup` (D-02d — both the reference condition and the compile-remove are required
   together; the reference condition alone leaves the file failing to compile on net48).
6. Verify (no code change needed if it already works): `sample.dbf`'s
   `CopyToOutputDirectory="PreserveNewest"` resolves per-TFM automatically — SDK-style projects emit to
   `bin/<cfg>/<tfm>/`, so this should need no edit, only a build-output check.

---

### `DbfToolsTests/Fixtures/DbfFileBuilder.cs` (fixture/model, transform)

**Analog:** itself — Claude's Discretion selected the `set` change (smaller, zero API impact) over an
`IsExternalInit` shim.

**Current lines requiring edit** (`DbfToolsTests/Fixtures/DbfFileBuilder.cs:22-28`):
```csharp
private sealed class FieldSpec
{
    public string Name { get; init; } = string.Empty;
    public char Type { get; init; }
    public byte Len { get; init; }
    public byte DecimalCount { get; init; }
}
```

**Required change:** replace all four `init` with `set` (lines 24-27). `FieldSpec` is `private`
nested inside `DbfFileBuilder` (line 17: `internal sealed class DbfFileBuilder`), so this is a
zero-API-impact change — nothing outside this file references `FieldSpec`. Confirmed via the class
declaration on line 22 (`private sealed class FieldSpec`) — no `public`/`internal` modifier, so no
external callers exist to break.

---

### `DbfToolsTests/GlobalUsings.cs` (config)

**Analog:** itself. Full current content (1 line):
```csharp
global using Microsoft.VisualStudio.TestTools.UnitTesting;
```
**No code change required in this file.** It is the *reason* `DbfToolsTests.csproj` needs
`<LangVersion>12.0</LangVersion>` added for the net48 leg (D-02b) — `global using` is a C# 10+
feature and net48's implicit default `LangVersion` is 7.3. This file stays as-is; the fix lives in
the `.csproj`.

---

### `DbfToolsTests/GeneratorRoundTripTests.cs` (test, round-trip)

**Analog:** itself. First 20 lines confirm the dependency this file creates:
```csharp
using Dbf2ClassGenerator;
using DbfTools;
using DbfTools.Structs;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// CR-04 regression guard: Dbf2ClassGenerator's OUTPUT must remain readable by
    /// DbfReader.ReadDbf&lt;T&gt;()...
```
Line 1 (`using Dbf2ClassGenerator;`) is exactly why this file cannot compile on the net48 leg once the
`ProjectReference` is TFM-conditioned out (D-02d). **No edit to this file's content** — the fix is
purely at the `.csproj` level (`Compile Remove`, see above). Do not touch this file's source.

---

### `DbfTools/AssemblyInfo.cs` (config, assembly attributes)

**Analog:** itself. Full current content (`DbfTools/AssemblyInfo.cs:1-14`):
```csharp
using System.Runtime.CompilerServices;

// The friend list is part of the public surface. This phase's goal is a MINIMAL public surface, and
// the surface is only minimal if the friend list is minimal too.
[assembly: InternalsVisibleTo("DbfToolsTests")]

// Load-bearing: Dbf2ClassGenerator genuinely consumes internals today (DbfFieldReader and
// FieldDescriptor). That it needs a friend-assembly backdoor at all is a signal that the
// schema-analysis API may want to be properly public, with a public DTO -- worth revisiting when the
// package's surface is finalized.
[assembly: InternalsVisibleTo("Dbf2ClassGenerator")]

// WR-12: InternalsVisibleTo("DbfToCsv") was REMOVED. DbfToCsv touches exactly one value -- DbfReader.ReadDataTable...
```
**Change nothing.** D-01's entire justification is that multi-targeting `DbfToolsTests` under its
existing assembly name means the existing `InternalsVisibleTo("DbfToolsTests")` grant (line 5) covers
the net48 leg for free — no third grant needed. The planner should cite this file only as
confirmation that the grant list stays at exactly two entries.

---

### `.github/workflows/ci.yml` (new — NO IN-REPO ANALOG)

**No analog exists.** `.github/` does not exist anywhere in this repository (confirmed via directory
listing — the repo root contains `Dbf2ClassGenerator/`, `DbfToCsv/`, `DbfTools/`, `DbfTools.nrproj`,
`DbfTools.sln`, `DbfToolsNet/`, `DbfToolsTests/`, `Publish/`, `README.md`, `rulesets/`, no `.github/`).
This phase creates the repo's first CI workflow. The executor must get the following right from
first principles, since there is nothing to copy:

- **Two jobs** (D-04): `test` on `ubuntu-latest` scoped to `DbfTools.CI.slnf`; `net48-smoke` on
  `windows-latest` running the full solution with `dotnet test -f net48`.
- **The `net48-smoke` job name is load-bearing** — it is the literal string
  `rulesets/master.json`'s `required_status_checks[0].context` already names (see below). If the
  executor renames the job, the ruleset (already committed) points at a check that will never report.
- **The `test` job name is also load-bearing** — `rulesets/master.json` already names it too
  (`required_status_checks[1].context: "test"`), so job naming in the workflow is not free-form; it
  must match the already-committed ruleset file exactly.
- Trigger shape per D-05: `on: push: branches: [master]` + `pull_request: branches: [master]`.
- `actions/setup-dotnet` with **`cache: false`** (or omitted) — `cache: true` throws because this
  repo has no `packages.lock.json` (D-05).
- No `microsoft/setup-msbuild` step — `dotnet build`/`dotnet test` handles everything including the
  legacy `DbfToolsNet.csproj` (D-10 — verified 0 errors on `dotnet build DbfToolsNet/DbfToolsNet.csproj
  -c Release`), and the full-solution Windows job (`net48-smoke`) is what proves this, not a separate
  legacy-only step. `DbfToolsNet` is NOT wired into `test` or `net48-smoke`'s executed test set —
  D-09 says verify it via `git diff --exit-code`, not a CI build step.
- Must assert the net48 leg **actually ran N tests**, not merely exited 0 (D-04's failure mode to
  design against). Implementation left to Claude's Discretion — TRX artifact, `--logger` output
  parse, or a test-count threshold check.
- `needs: [test, net48-smoke]` should be established as a pattern any later job (Phase 6's release
  job) will depend on, per D-08.

---

### `rulesets/master.json` (config — ALREADY EXISTS, not a new file)

**Correction to the phase brief:** this file is **not new**. It already exists in the repo at
`rulesets/master.json` with a `rulesets/README.md` alongside it. Full current content:
```json
{
  "name": "master: require net48 runtime proof",
  "target": "branch",
  "enforcement": "active",
  "conditions": { "ref_name": { "include": ["~DEFAULT_BRANCH"], "exclude": [] } },
  "bypass_actors": [],
  "rules": [
    { "type": "deletion" },
    { "type": "non_fast_forward" },
    { "type": "pull_request", "parameters": { "required_approving_review_count": 0,
        "dismiss_stale_reviews_on_push": false, "require_code_owner_review": false,
        "require_last_push_approval": false, "required_review_thread_resolution": false,
        "allowed_merge_methods": ["squash", "merge", "rebase"] } },
    { "type": "required_status_checks", "parameters": {
        "strict_required_status_checks_policy": true, "do_not_enforce_on_create": false,
        "required_status_checks": [ { "context": "net48-smoke" }, { "context": "test" } ] } }
  ]
}
```
And `rulesets/README.md` (already present) documents the exact `gh api` apply/verify/update commands
and **explicitly states the D-07 three-step ordering trap** (land workflow → let it run once → then
apply ruleset). **The planner's job here is to follow the already-documented sequence, not invent a
new ruleset shape.** The required check names (`net48-smoke`, `test`) in this file are the ground
truth the workflow's job names (above) must match exactly.

---

### `DbfTools.CI.slnf` (new — NO IN-REPO ANALOG)

**No analog exists.** Only `DbfTools.sln` exists at the repo root (`DbfTools.sln:1-49`), listing five
projects: `DbfTools`, `DbfToolsTests`, `Dbf2ClassGenerator`, `DbfToolsNet`, `DbfToCsv`. No `.slnf` file
exists anywhere in the repo today. The executor must author this from scratch using the standard
`.slnf` JSON shape (`{"solution": {"path": "DbfTools.sln", "projects": [...]}}`), scoped per D-04 to
"library + library tests" — i.e. `DbfTools\DbfTools.csproj` and `DbfToolsTests\DbfToolsTests.csproj`
only, matching the `test`/ubuntu job's stated scope (portability canary, not the full solution).
Exact project list is Claude's Discretion per CONTEXT.md.

---

### `.planning/config.json` (`git.branching_strategy`)

**Analog:** itself. Current relevant excerpt (`.planning/config.json:13-19`):
```json
"git": {
  "branching_strategy": "none",
  "create_tag": true,
  "phase_branch_template": "gsd/phase-{phase}-{slug}",
  "milestone_branch_template": "gsd/{milestone}-{slug}",
  "quick_branch_template": null
},
```
**Required change:** `"branching_strategy": "none"` → a phase-branch strategy value (the template
`phase_branch_template: "gsd/phase-{phase}-{slug}"` is already defined and does not need editing —
only the strategy switch that activates it). D-08 makes this load-bearing: once the ruleset requires
PRs, direct-to-master commits (the current workflow) will be rejected starting with Phase 4.

---

## Shared Patterns

### TFM edit pattern (single-target library)
**Source:** `DbfTools/DbfTools.csproj:4`
**Apply to:** the library retarget only — a one-line element value swap, no structural change.

### TFM-conditioned MSBuild items (multi-target test project)
**Source:** none in-repo; standard MSBuild idiom `Condition="'$(TargetFramework)'=='net8.0'"` applied
to `PackageReference`, `ProjectReference`, and `Compile Remove` items.
**Apply to:** `DbfToolsTests/DbfToolsTests.csproj` for all four D-02 blockers.

### Friend-assembly minimalism
**Source:** `DbfTools/AssemblyInfo.cs:1-14`
**Apply to:** any file/plan step touching test-assembly identity — reaffirm zero new grants are
introduced by the multi-target change (D-01's central justification).

### CI-check-name ↔ ruleset coupling
**Source:** `rulesets/master.json:35-38` (`required_status_checks`)
**Apply to:** `.github/workflows/ci.yml` job naming — `net48-smoke` and `test` are not free-form; they
are contractually fixed by the already-committed ruleset file.

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `.github/workflows/ci.yml` | CI pipeline config | event-driven | `.github/` does not exist anywhere in the repo — this is the first workflow ever added. No GitHub Actions YAML precedent to copy structure, step ordering, or `actions/*` version pins from. |
| `DbfTools.CI.slnf` | solution filter | n/a | No `.slnf` file exists in the repo; only the single `DbfTools.sln` (5 projects, no filtering) exists. |

Note: `rulesets/master.json` was expected by the phase brief to be "new" but is **already present and
fully authored** in the repo, along with `rulesets/README.md` documenting the apply sequence — treat
it as an existing, ground-truth artifact to build the workflow's job names against, not something to
author from scratch.

## Metadata

**Analog search scope:** repo root, `DbfTools/`, `DbfToolsTests/`, `DbfToolsTests/Fixtures/`,
`rulesets/`, `.github/` (absent), solution file.
**Files scanned:** `DbfTools/DbfTools.csproj`, `DbfToolsTests/DbfToolsTests.csproj`,
`DbfToolsTests/Fixtures/DbfFileBuilder.cs`, `DbfToolsTests/GlobalUsings.cs`,
`DbfToolsTests/GeneratorRoundTripTests.cs`, `DbfTools/AssemblyInfo.cs`, `DbfTools.sln`,
`rulesets/master.json`, `rulesets/README.md`, `.planning/config.json`.
**Pattern extraction date:** 2026-07-14
