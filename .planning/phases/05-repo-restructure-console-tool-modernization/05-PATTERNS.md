# Phase 5: Build Centralization & Console Tool Modernization - Pattern Map

**Mapped:** 2026-07-14
**Files analyzed:** 10 (2 new, 8 modified/deleted)
**Analogs found:** 10 / 10 (all found in-repo; this is a build-config phase, so analogs are existing MSBuild/YAML files, not application code)

**Phase shape note:** No controllers/services/components exist here. "Role" below is
reinterpreted for MSBuild/CI as: props-file, project-file (library/exe/test), publish-profile,
ci-workflow-job. "Data flow" is reinterpreted as: build-time (props resolution), restore-time
(package version resolution), publish-time (trim/output), ci-gate (guard/assertion).

## File Classification

| New/Modified File | Role | "Data Flow" | Closest Analog | Match Quality |
|---|---|---|---|---|
| `Directory.Build.props` (NEW) | props-file (shared MSBuild props, default-deny gate) | build-time | `DbfTools/DbfTools.csproj` (its `<PropertyGroup>` shape) + `dotnet/reproducible-builds` idiom cited in RESEARCH.md | role-match (no root props file exists yet in this repo; external idiom is the true analog) |
| `Directory.Packages.props` (NEW) | props-file (CPM version pinning) | restore-time | The 6 `PackageReference` sites across the 4 `.csproj` files (inventory below) | role-match (no CPM file exists yet; existing inline versions are the source of truth to migrate) |
| `DbfTools/DbfTools.csproj` | project-file (library, packable) | build-time + restore-time | itself (add `<IsPackable>true</IsPackable>`) | exact |
| `DbfToCsv/DbfToCsv.csproj` | project-file (console exe) | build-time + publish-time | itself (add `BanPublishTrimmed` target); `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` as sibling-exe analog for TFM/RID shape | exact |
| `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` | project-file (console exe) | build-time | `DbfToCsv/DbfToCsv.csproj` (already net10.0 — the TFM target state) | exact |
| `DbfToolsTests/DbfToolsTests.csproj` | project-file (test, multi-TFM) | build-time + restore-time | itself (TFM-conditioned `PackageReference`/`ProjectReference`/`Compile Remove` pattern already present) | exact |
| `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml` | publish-profile | publish-time | itself (existing file; also `DbfToCsv.csproj`'s own RID/SelfContained/PublishSingleFile properties as the "single source of truth" it should defer to) | exact |
| `DbfToCsv/FodyWeavers.xml` | config (orphan, to DELETE) | — | none needed — deletion only | n/a |
| `.github/workflows/ci.yml` (pack-guard step) | ci-workflow-job (guard) | ci-gate | `net48-smoke` job's `Assert DbfToolsNet is absent from the solution (CONS-03)` step (lines 172-197), specifically the `$mustRemain` positive-control array | exact |
| `.github/workflows/ci.yml` (EXE-smoke step) | ci-workflow-job (integration smoke) | ci-gate | `net48-smoke` job's `Test (net48 runtime proof)` + `Assert net48 tests actually ran` steps (lines 205-249) for the "run then assert real output" shape; `net48-smoke`'s TRX-floor pwsh block as the assertion-style analog | role-match (no existing step runs a built .exe directly — TRX assertion is the closest shape) |
| `.github/workflows/ci.yml` (TFM ripple: `-f net8.0`→`net10.0`, `net8.trx`→`net10.trx`) | ci-workflow-job (test step) | ci-gate | itself, `test` job lines 32-74 (the exact literals to edit) | exact |

## Pattern Assignments

### `Directory.Build.props` (NEW)

**Analog:** `DbfTools/DbfTools.csproj` for PropertyGroup shape; external idiom from
`dotnet/reproducible-builds` (cited verbatim in `05-RESEARCH.md` Pattern 1) for the default-deny
mechanic itself — no in-repo file does this today.

**Existing PropertyGroup shape to mirror** (`DbfTools/DbfTools.csproj` lines 3-27):
```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <LangVersion>12.0</LangVersion>
    ...
  </PropertyGroup>

</Project>
```
Every one of the 4 csproj files independently declares `ImplicitUsings=enable`, `Nullable=enable`;
3 of 4 declare `LangVersion=12.0` (`DbfTools.csproj` line 7, `DbfToolsTests.csproj` line 5 — note
`DbfToCsv.csproj` and `Dbf2ClassGenerator.csproj` do NOT set `LangVersion` explicitly). These are
the drift candidates for hoisting into `Directory.Build.props` (planner's discretion per CONTEXT.md).
**Do NOT hoist `TargetFramework`/`TargetFrameworks`** — explicitly reserved, the four projects
legitimately differ (netstandard2.0 / net10.0 / net10.0 / net10.0;net48).

**Default-deny gate** (from `05-CONTEXT.md` D-04, verbatim, already vetted):
```xml
<PropertyGroup>
  <!-- Default to not packaging a project. Override per-project where packaging is desired. -->
  <IsPackable Condition="'$(IsPackable)' == ''">false</IsPackable>
</PropertyGroup>
```
Note `DbfToolsTests/DbfToolsTests.csproj` line 9 already sets `<IsPackable>false</IsPackable>`
explicitly — this project's own value wins over the default-deny condition (no change needed there,
but it demonstrates the per-project override mechanic already works).

---

### `Directory.Packages.props` (NEW)

**Analog:** the live inline `PackageReference` inventory across all 4 `.csproj` files — this is
the exact set to centralize, not a copy of an existing CPM file (none exists yet).

**Inventory of every `PackageReference` in the repo today (6 declarations, verified live):**

| File | Line | Package | Version |
|---|---|---|---|
| `DbfToCsv/DbfToCsv.csproj` | 29 | `CsvHelper` | 33.1.0 |
| `DbfToCsv/DbfToCsv.csproj` | 30 | `CommandLineParser` | 2.9.1 |
| `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` | 18 | `CommandLineParser` | 2.9.1 |
| `DbfToolsTests/DbfToolsTests.csproj` | 21 | `Microsoft.NET.Test.Sdk` | 18.7.0 |
| `DbfToolsTests/DbfToolsTests.csproj` | 22 | `MSTest.TestAdapter` | 4.3.2 |
| `DbfToolsTests/DbfToolsTests.csproj` | 23 | `MSTest.TestFramework` | 4.3.2 |
| `DbfToolsTests/DbfToolsTests.csproj` | 26 | `coverlet.collector` | 10.0.1 (TFM-conditioned, see below) |

`DbfTools/DbfTools.csproj` has **zero** `PackageReference` entries — CLAUDE.md is explicit this
must stay true; CPM introduces no new dependency here.

**Critical: preserve the TFM condition on the consuming `PackageReference`, not in CPM.**
`DbfToolsTests/DbfToolsTests.csproj` line 26:
```xml
<PackageReference Include="coverlet.collector" Version="10.0.1" Condition="'$(TargetFramework)'=='net8.0'" />
```
becomes (per `05-RESEARCH.md` Pattern 2, condition literal must ALSO move net8.0→net10.0 per D-08):
```xml
<PackageReference Include="coverlet.collector" Condition="'$(TargetFramework)'=='net10.0'" />
```
CPM only removes the `Version=` attribute; the `Condition` stays on the `PackageReference` in the
consuming project, not in `Directory.Packages.props`.

---

### `DbfTools/DbfTools.csproj` (opt back into packable)

**Analog:** itself. Add one line inside the existing `<PropertyGroup>` (lines 3-27), near the
existing `SymbolPackageFormat` block (lines 24-26) since both are packaging-related:
```xml
<IsPackable>true</IsPackable>
```
Preserve `<SymbolPackageFormat>snupkg</SymbolPackageFormat>` (line 26) exactly — CONTEXT.md D-05
flags this as load-bearing for the pack-guard count (a `.snupkg` does not match `*.nupkg`).

---

### `DbfToCsv/DbfToCsv.csproj` (BanPublishTrimmed guard)

**Analog:** itself — append a new top-level `<Target>` element as a sibling to the existing
`<PropertyGroup>` (lines 3-19) and `<ItemGroup>` blocks (lines 28-35), matching the file's existing
top-level-elements-as-siblings shape.

**Exact target to add** (from `05-CONTEXT.md` D-11, already vetted, verbatim):
```xml
<Target Name="BanPublishTrimmed" BeforeTargets="Publish" Condition="'$(PublishTrimmed)' == 'true'">
  <Error Text="PublishTrimmed is incompatible with DbfTools' reflection-by-name property mapping. Trimming silently mis-maps DBF columns instead of failing loudly. See TOOLS-02." />
</Target>
```
**Comment style precedent for the surrounding rationale** — this file already documents WR-11
decisions inline (lines 14-18, 21-27) using long XML-comment blocks preceding the element they
justify. Follow that same convention for the new target's rationale comment.

---

### `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` (TFM bump)

**Analog:** `DbfToCsv/DbfToCsv.csproj` (already net10.0 — this is literally the target shape).

**Change** (line 5):
```xml
<TargetFramework>net8.0</TargetFramework>
```
→
```xml
<TargetFramework>net10.0</TargetFramework>
```
Note this file's `<DebugType>none</DebugType>` / `<DebugSymbols>false</DebugSymbols>` (lines 13-14)
diverge from `DbfToCsv.csproj`'s `<DebugType>portable</DebugType>` (line 18) — out of scope for
this phase (TOOLS-01 is TFM convergence only; do not silently "fix" this divergence unless
CONTEXT.md calls for it, which it does not).

---

### `DbfToolsTests/DbfToolsTests.csproj` (D-08 ripple)

**Analog:** itself — three exact conditioned literals to edit, all already using the
`Condition="'$(TargetFramework)'=='net8.0'"` idiom:

1. Line 4: `<TargetFrameworks>net8.0;net48</TargetFrameworks>` → `<TargetFrameworks>net10.0;net48</TargetFrameworks>`
2. Line 26: `coverlet.collector` PackageReference condition (shown above)
3. Line 34: `ProjectReference` to `Dbf2ClassGenerator.csproj`:
```xml
<ProjectReference Include="..\Dbf2ClassGenerator\Dbf2ClassGenerator.csproj" Condition="'$(TargetFramework)'=='net8.0'" />
```
→ condition literal `'net8.0'` → `'net10.0'`
4. Line 41: `Compile Remove` for `GeneratorRoundTripTests.cs`:
```xml
<Compile Remove="GeneratorRoundTripTests.cs" Condition="'$(TargetFramework)'!='net8.0'" />
```
→ condition literal `!='net8.0'` → `!='net10.0'`

All four sites use the identical `'$(TargetFramework)'=='net8.0'` (or `!=`) string — grep for this
exact literal to confirm all occurrences are caught (RESEARCH.md Pitfall 3 warns a partial edit
here is NU1201, a loud/safe failure, not silent).

---

### `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml` (D-10 full cleanup)

**Analog:** itself (full file, 16 lines) — every property in it is either deleted, changed, or
kept, per D-10.

**Current state (full file, lines 1-16):**
```xml
<?xml version="1.0" encoding="utf-8"?>
<!-- https://go.microsoft.com/fwlink/?LinkID=208121. -->
<Project>
  <PropertyGroup>
    <Configuration>Release</Configuration>
    <Platform>Any CPU</Platform>
    <PublishDir>D:\Dropbox\VS2022\DbfTools\Publish</PublishDir>
    <PublishProtocol>FileSystem</PublishProtocol>
    <_TargetId>Folder</_TargetId>
    <TargetFramework>net10.0</TargetFramework>
    <RuntimeIdentifier>win-x64</RuntimeIdentifier>
    <SelfContained>true</SelfContained>
    <PublishSingleFile>true</PublishSingleFile>
    <PublishReadyToRun>false</PublishReadyToRun>
    <PublishTrimmed>true</PublishTrimmed>
  </PropertyGroup>
</Project>
```

**Target state per D-10:**
- `<PublishDir>D:\Dropbox\VS2022\DbfTools\Publish</PublishDir>` → `<PublishDir>..\Publish\</PublishDir>`
- `<PublishTrimmed>true</PublishTrimmed>` → `<PublishTrimmed>false</PublishTrimmed>`
- `<SelfContained>true</SelfContained>` — **delete this line entirely**; `DbfToCsv.csproj` line 10
  (`<SelfContained>false</SelfContained>`) becomes the single source of truth
- `<RuntimeIdentifier>`, `<PublishSingleFile>`, `<PublishReadyToRun>` are all already redundant with
  `DbfToCsv.csproj` (lines 9, 11-12) — D-10 does not explicitly mandate deleting these, only the
  `SelfContained` override; planner's call whether to drop the redundant three too, but the
  `SelfContained` deletion is non-negotiable per D-10.
- Add the hazard-note comment IN this file (roadmap criterion #4) — follow the existing top-of-file
  comment convention (line 2, a single `<!-- ... -->` line) for placement style, though the hazard
  note will necessarily be longer prose; model its content on the `BanPublishTrimmed` `<Error>`
  Text in `DbfToCsv.csproj` for wording consistency.

**Comment-style analog for the hazard note** — `DbfToCsv/DbfToCsv.csproj` lines 14-18 and 21-27
already demonstrate this repo's convention for documenting a build hazard inline via XML comment
blocks with a `WR-##:`/decision-ID prefix; mirror that shape (e.g. prefix with `TOOLS-02:`).

---

### `DbfToCsv/FodyWeavers.xml` (DELETE)

**Analog:** none needed. Full current content (2 lines):
```xml
<Weavers xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:noNamespaceSchemaLocation="FodyWeavers.xsd">
  <Costura />
</Weavers>
```
Confirmed orphan: `DbfToCsv.csproj`'s `ItemGroup` (lines 28-35) has no `Costura.Fody`
`PackageReference` — the comment at lines 21-27 already documents its removal. Straight file
deletion, no pattern extraction needed.

---

### `.github/workflows/ci.yml` — pack-guard step (D-05)

**Analog:** `net48-smoke` job, `Assert DbfToolsNet is absent from the solution (CONS-03)` step
(lines 172-197) — this is the exact positive-control shape to replicate: assert what MUST be
present (not merely that the forbidden thing is absent), using a PowerShell array + `Where-Object`
diff pattern.

**Verbatim analog excerpt** (lines 183-195):
```powershell
$mustRemain = @(
  'DbfTools\DbfTools.csproj',
  'DbfToolsTests\DbfToolsTests.csproj',
  'Dbf2ClassGenerator\Dbf2ClassGenerator.csproj',
  'DbfToCsv\DbfToCsv.csproj'
)
$missing = $mustRemain | Where-Object { -not ($slnList -match [regex]::Escape($_)) }
if ($missing) {
  Write-Error "dotnet sln list is missing expected project(s): $($missing -join ', ')"
  exit 1
}

Write-Host "Assertion passed: DbfToolsNet absent, all 4 expected projects present."
```
The pack-guard step (see `05-RESEARCH.md` Code Examples for the full pwsh block already drafted)
should mirror this `Write-Error` + `exit 1` + final `Write-Host "... passed"` shape, and must be
placed AFTER the existing `Build (full solution)` step (line 202-203) since it needs `--no-build`
in the same `-c Release` configuration (D-05 lockstep requirement).

**Step placement:** insert as a new step after line 203 (`Build (full solution)`), before the
`Test (net48 runtime proof)` step (line 205) — or after it; either ordering satisfies D-05 as long
as it runs after the Release build.

---

### `.github/workflows/ci.yml` — EXE-smoke step (D-12)

**Analog:** `net48-smoke` job's `Test (net48 runtime proof)` + `Assert net48 tests actually ran`
step pair (lines 205-249) — the "run something, then assert real output with an explicit floor/
condition, never silently trust exit code alone" shape. Also reuse the `$trxPath`/`Test-Path`
existence-check idiom (lines 211-215) for asserting the produced CSV/class-file exists before
inspecting its content.

**Verbatim existence-check idiom to reuse** (lines 211-215):
```powershell
$trxPath = "TestResults/net48.trx"
if (-not (Test-Path $trxPath)) {
  Write-Error "net48.trx not found at $trxPath -- the net48 test run produced no results file."
  exit 1
}
```
Apply the same shape to the EXE-smoke output file (e.g. check the produced `.csv` exists before
parsing row count/cell values).

**Input fixture:** `DbfToolsTests/sample.dbf` (already committed, copied to output dir via
`DbfToolsTests.csproj` line 45: `<None Include="sample.dbf" CopyToOutputDirectory="PreserveNewest" />`).
The EXE-smoke step needs its own path to this file relative to the built EXE's `bin/Release/<tfm>/
win-x64/` directory (per RESEARCH.md Open Question 2 recommendation: use `dotnet build` output
directly, not a `dotnet publish` step).

**Assertion shape mandate (from CONTEXT.md/RESEARCH.md, not from an existing file — no in-repo
precedent asserts CSV cell values yet):** row count + specific cell values, never byte-equality;
include a positive control (assert a known field value is actually present) mirroring the
`$mustRemain` positive-control doctrine above.

---

### `.github/workflows/ci.yml` — `test` job literal ripple (D-08)

**Analog:** itself — exact literals in the `test` job (lines 13-74), all requiring edit:

- Line 33: `-f net8.0` → `-f net10.0`; `LogFileName=net8.trx` → `LogFileName=net10.trx`
- Line 32: step name `Test (net8.0 portability canary)` → `Test (net10.0 portability canary)` (per D-09)
- Line 41: step name `Assert net8.0 tests actually ran (anti-false-green gate)` → `net10.0`
- Line 44: `TRX="TestResults/net8.trx"` → `net10.trx`
- Line 46: error text `net8.trx not found...` → `net10.trx`
- Line 49: `TRX="$TRX" FLOOR=70` — FLOOR stays 70 per D-08 ("TRX floor of 70 stays"); only the TRX
  filename inside the heredoc changes (line 54, 58: `net8.trx has no ResultSummary` → `net10.trx`,
  and the printed label `"net8.0 counters:"` → `"net10.0 counters:"`)
- Line 63: `"net8.0 tests went missing"` → `"net10.0 tests went missing"`

**DO NOT** touch the job id `test:` (line 13) or `net48-smoke:` (line 154) — these are required
status-check contexts matched verbatim by `rulesets/master.json` per D-08's explicit warning.

## Shared Patterns

### RED-first guard doctrine
**Source:** `05-CONTEXT.md` D-05, D-11, citing Phase 4's CONS-02 guard (`.github/workflows/ci.yml`
lines 76-152, comment block lines 76-95 explicitly narrates the RED-first requirement) and CONS-03
(lines 167-171, comment explicitly states "A check that is green whether or not you did the thing
is not evidence that you did it").
**Apply to:** the pack-guard step (D-05) and the `BanPublishTrimmed` target (D-11) — both must be
observed failing for the right reason before the fix that makes them pass lands in the same/next
commit.

### Positive-control assertion shape
**Source:** `.github/workflows/ci.yml` `$mustRemain` array (lines 185-195) and the TRX
anti-false-green floor pattern (lines 49-74, 216-249).
**Apply to:** pack-guard name-match check (D-05: assert `DbfTools.*.nupkg`, not just count==1),
EXE-smoke cell-value assertion (D-12: assert a known value is present, not just "no exception").

### Fail-closed `<Error>` MSBuild target over XML comment
**Source:** `05-CONTEXT.md` D-11, contrasted against this same file's own existing comment-only
documentation style (`DbfToCsv.csproj` lines 14-18, 21-27) — those are prose explaining a past
decision; `BanPublishTrimmed` is a new enforced control, a categorically different mechanism.
**Apply to:** `DbfToCsv/DbfToCsv.csproj` only (TOOLS-02).

### `git ls-files` / `git grep` tri-state error handling
**Source:** `.github/workflows/ci.yml` lines 99-152, especially the explicit `set +e` / capture
`$RC` / `case "$RC" in 0|1|*)` pattern (lines 119-140) and its own comment explaining why a bare
`if git grep; then fail; fi` is unsafe (collapses git errors into a false pass).
**Apply to:** any new grep-based Wave-0 check the planner adds for REPO-02 (no inline
`PackageReference Version=` outside `Directory.Packages.props`) or REPO-03 (no `PackageReference`
to `DbfTools`) — RESEARCH.md Validation Architecture lists both as new grep-based checks with no
existing file yet; this tri-state handling pattern must be reused, not the naive `if git grep`
form.

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| REPO-02/REPO-03 grep-based CI assertions (no inline `Version=` outside CPM; no `PackageReference` to `DbfTools`) | ci-workflow-job (guard) | ci-gate | No existing step asserts either invariant today; RESEARCH.md Validation Architecture marks both "❌ Wave 0 — new". Use the tri-state `git grep` shared pattern above as the mechanism, but the assertion content itself has no direct precedent. |

## Metadata

**Analog search scope:** repo root (`.csproj`, `.sln`, `.slnf`, `.pubxml`, `.xml` files),
`.github/workflows/ci.yml`, `05-CONTEXT.md`, `05-RESEARCH.md`
**Files scanned:** `DbfTools/DbfTools.csproj`, `DbfToCsv/DbfToCsv.csproj`,
`Dbf2ClassGenerator/Dbf2ClassGenerator.csproj`, `DbfToolsTests/DbfToolsTests.csproj`,
`.github/workflows/ci.yml`, `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`,
`DbfToCsv/FodyWeavers.xml`, `DbfTools.CI.slnf`
**Pattern extraction date:** 2026-07-14
