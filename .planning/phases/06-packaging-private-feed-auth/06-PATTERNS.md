# Phase 6: Packaging & Private Feed Auth - Pattern Map

**Mapped:** 2026-07-14
**Files analyzed:** 8 (2 new, 6 modified)
**Analogs found:** 8 / 8 (all in-repo; this is a CI/build-infra phase — the analogs ARE the files being modified, plus one net48 EXE-smoke template for the new PackSmoke consumer)

⚠ Per the task brief: `.planning/codebase/*.md` predate Phase 4 and are factually wrong (describe
a deleted `DbfToolsNet/` project, `DbfTools` as net8.0). Everything below was read live from
working-tree files on 2026-07-14. Do not consult the codebase maps for this phase.

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `DbfTools/DbfTools.csproj` | config (package metadata) | batch (pack-time property resolution) | itself (live file, being edited in place) | exact — this IS the file |
| `Directory.Packages.props` | config (CPM version pins) | batch | itself (live file) | exact |
| `Directory.Build.props` | config (repo-wide MSBuild props/targets) | batch | itself (live file) | exact |
| `LICENSE` | config (static text) | file-I/O | — (net-new, no analog needed; standard MIT boilerplate) | n/a |
| `README.md` | config (docs) | file-I/O | itself (10-byte stub, live) | exact |
| `.github/workflows/ci.yml` | CI workflow / guard scripts | event-driven (push/PR triggered) | itself (live file); REPO-02/03 `sentinel()` step is the analog for the D-03 REPO-04 reshape; TOOLS-03 EXE-smoke step is the analog for D-12's PackSmoke consumer shape | exact (self) / role-match (cross-step reuse) |
| `.github/workflows/release.yml` | CI workflow | event-driven (tag push) | `.github/workflows/ci.yml` (job/step shape, checkout+setup-dotnet pattern, `--no-verify`-style discipline) | role-match — no reusable-workflow-caller exists yet in this repo, so ci.yml's job skeleton is the nearest analog |
| `PackSmoke/PackSmoke.csproj.template` | config (net48 console csproj, materialized at CI time) | request-response (build/restore/run) | `DbfToCsv/DbfToCsv.csproj` (Exe csproj shape) crossed with `DbfToolsTests/DbfToolsTests.csproj`'s net48 TFM leg | role-match |
| `PackSmoke/Program.cs` | utility / test-shaped console entry point | CRUD (read-only: reads one DBF, asserts values, exits) | `DbfToolsTests/SmokeFixtureTests.cs` (fixture spec/values) + the ci.yml TOOLS-03 EXE-smoke pwsh block (assertion *shape*: known values + positive control + explicit exit code) + `DbfToolsTests/sample.cs` (POCO shape for `ReadDbf<T>()`) | role-match (composite analog — no existing net48 standalone console asserter exists; nearest real analogs are the MSTest fixture test plus the EXE-smoke script it already backs) |

## Pattern Assignments

### `DbfTools/DbfTools.csproj` (config, batch)

**Analog:** itself — current packaging `PropertyGroup`, full, so the planner can specify exact
adds/removes.

**Current packaging PropertyGroup in full** (`DbfTools/DbfTools.csproj` lines 1-61):
```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>

    <!--
      WR-06: package identity, declared explicitly.
      ... [WR-06 comment block, lines 7-27] ...
      NOTE: PackageLicenseExpression is deliberately NOT set. This repo has no LICENSE file, and
      asserting a license the project does not actually carry would be worse than omitting it. Add
      both together when the license is decided.
    -->
    <PackageId>DbfTools</PackageId>
    <Version>1.0.0</Version>
    <Authors>Jon Bailey</Authors>
    <Company>Jon Bailey</Company>
    <Description>Reads legacy dBASE/DBF files into typed objects or an ADO.NET DataTable. Targets netstandard2.0 and is consumable from .NET Framework 4.8 as well as modern .NET. Malformed input throws DbfFormatException rather than being silently swallowed.</Description>
    <PackageTags>dbf;dbase;xbase;foxpro;parser;datatable</PackageTags>
    <RepositoryUrl>https://github.com/jbailey2900/DbfTools</RepositoryUrl>
    <RepositoryType>git</RepositoryType>
    <PackageReadmeFile>README.md</PackageReadmeFile>

    <!--
      WR-10: PlatformTarget x64 was REMOVED. ...
      WR-10: DebugType none becomes portable, in BOTH configurations. ... Symbols are published as
      a .snupkg alongside the package.
    -->
    <DebugType>portable</DebugType>
    <IncludeSymbols>true</IncludeSymbols>
    <SymbolPackageFormat>snupkg</SymbolPackageFormat>
    <IsPackable>true</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <!-- WR-06: PackageReadmeFile above requires the file to actually be packed. -->
    <None Include="..\README.md" Pack="true" PackagePath="\" Visible="false" />
  </ItemGroup>

</Project>
```

**Exact edits required by D-01/D-04/D-05/D-07:**
- DELETE: `<Version>1.0.0</Version>`
- CHANGE: `<DebugType>portable</DebugType>` → `<DebugType>embedded</DebugType>`
- DELETE: `<IncludeSymbols>true</IncludeSymbols>`
- DELETE: `<SymbolPackageFormat>snupkg</SymbolPackageFormat>`
- ADD: `<PackageLicenseExpression>MIT</PackageLicenseExpression>`
- ADD: `<PublishRepositoryUrl>true</PublishRepositoryUrl>`
- ADD new `<ItemGroup>`: `<PackageReference Include="MinVer" PrivateAssets="all" />`
- The WR-06 comment block (lines 7-27) references the REPO-04 guard's old `<Version>`-reading
  behavior and the "NOTE: PackageLicenseExpression is deliberately NOT set" sentence — both are
  now stale once D-01/D-07 land and MUST be updated/removed in the same edit, not left dangling
  (this repo's own doctrine: comments must track the code, see Phase 5 "comments are not
  controls").

---

### `Directory.Packages.props` (config, batch)

**Analog:** itself, full file (`Directory.Packages.props` lines 1-17, quoted above).

**Pattern:** every `<PackageVersion Include="X" Version="Y" />` line in this repo is a flat
alphabetical-by-need list under one `<ItemGroup>`; CPM is asserted centrally by the REPO-02 guard
(`ManagePackageVersionsCentrally>true<` string-match, plus a `PV_COUNT -lt 6` floor). Add exactly
one new line:
```xml
<PackageVersion Include="MinVer" Version="7.0.0" />
```
This bumps `PV_COUNT` from 6 to 7 — the REPO-02 guard's `-lt 6` floor (ci.yml line ~279) does not
need to change (a floor, not an exact count — see the guard's own comment on why growth is not a
violation), but the planner should note the count now exceeds the floor rather than sitting at it.

---

### `Directory.Build.props` (config, batch)

**Analog:** itself, full file (`Directory.Build.props` lines 1-76, quoted above in full during
mapping).

**Pattern to follow — a `Condition`-guarded `PropertyGroup` entry, same shape as the existing
`IsPackable` default-deny (lines 10-22):**
```xml
<PropertyGroup>
  <IsPackable Condition="'$(IsPackable)' == ''">false</IsPackable>
</PropertyGroup>
```
D-06 adds a **new**, similarly-shaped `PropertyGroup` (do not fold into the `IsPackable` group —
different concern, keep guards independently reviewable, matching how `BanPublishTrimmed` also
gets its own block):
```xml
<PropertyGroup>
  <ContinuousIntegrationBuild Condition="'$(GITHUB_ACTIONS)' == 'true'">true</ContinuousIntegrationBuild>
</PropertyGroup>
```
Comment style to match (see `BanPublishTrimmed`'s comment, lines 24-67): a load-bearing
"why placement matters" comment is expected here too — CONTEXT.md D-06 already supplies the exact
reasoning ("must be live at the real build step, not `dotnet pack --no-build`").

**Existing `BanPublishTrimmed` target (unmodified, but the planner must NOT let this phase touch
it — Directory.Build.props edits happen elsewhere in the same file):**
```xml
<Target Name="BanPublishTrimmed"
        BeforeTargets="Publish;PrepareForPublish"
        Condition="'$(PublishTrimmed)' == 'true' or '$(PublishAot)' == 'true'">
  <Error Text="PublishTrimmed/PublishAot is incompatible with DbfTools' reflection-by-name property mapping. Trimming silently mis-maps DBF columns instead of failing loudly. See TOOLS-02." />
</Target>
```

---

### `.github/workflows/ci.yml` (CI workflow) — four separate edits

#### 1. `sentinel()` function — the bidirectional-regex-proof idiom (VERBATIM, for D-03 reuse)

**Location:** `test` job, "Assert central package management is intact (REPO-02/REPO-03)" step,
`.github/workflows/ci.yml` lines 189-199:
```bash
sentinel() {
  # $1 = human name, $2 = regex, $3 = must-match sample, $4 = must-NOT-match sample
  if ! printf '%s\n' "$3" | grep -q -E "$2"; then
    echo "::error::$1 pattern did NOT match its known-violating sentinel -- the regex is vacuous and this guard has been silently dead. Sample: $3"
    exit 1
  fi
  if printf '%s\n' "$4" | grep -q -E "$2"; then
    echo "::error::$1 pattern DID match its known-good sentinel -- the regex is over-broad and would fail CI on legal content. Sample: $4"
    exit 1
  fi
}
```

**One full call site** (lines 201-207):
```bash
sentinel "REPO-02 (inline version)" "$INLINE_VERSION_PATTERN" \
  '<PackageReference Include="Sentinel" Version="1.0.0" />' \
  '<PackageReference Include="Sentinel" />'

sentinel "REPO-03 (DbfTools PackageReference)" "$PKGREF_PATTERN" \
  '<PackageReference Include="DbfTools" />' \
  '<ProjectReference Include="..\DbfTools\DbfTools.csproj" />'
```
D-03's reshaped REPO-04 guard MUST reuse `sentinel()` verbatim (same signature: name, regex,
must-match sample, must-NOT-match sample) for its filename-shape regex check. RESEARCH.md's own
draft (§ Code Examples, "Reshaped REPO-04 pack guard") already shows the call:
```bash
SHAPE_PATTERN='^DbfTools\.[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?\.nupkg$'
sentinel "REPO-04 (filename shape)" "$SHAPE_PATTERN" \
  "DbfTools.1.0.0.nupkg" \
  "DbfTools.dll"
```
Note: `sentinel()` as currently defined lives inside the bash-shell REPO-02/03 step in the
`test` (ubuntu) job. The REPO-04 guard lives in the **pwsh**-shell `net48-smoke` (windows) job.
The planner must decide: either (a) rewrite `sentinel()` as a pwsh function inside the REPO-04
step (mirroring the same two-branch shape), or (b) run the REPO-04 shape-sentinel check as a
`bash` step on windows-latest (bash is available via Git Bash on windows-latest runners). Given
the rest of the REPO-04 step already ships as `shell: pwsh` (existing lines 486-514) and reads a
csproj via `[xml](Get-Content ...)`, prefer (a) — a pwsh re-implementation of the identical
two-branch idiom — to avoid mixing shells inside one step.

#### 2. The `$mustRemain` assertion — positive-control idiom (VERBATIM)

**Location:** `net48-smoke` job, "Assert DbfToolsNet is absent from the solution (CONS-03)" step,
lines 339-349:
```powershell
# Guard against a pattern typo yielding a vacuous pass: assert the projects that
# MUST remain are still present, not just that the forbidden one is absent.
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
```
Apply the same idiom to D-03 check 4 (the MinVer-CLI cross-check is itself a `$mustRemain`-style
positive control — the artifact name must equal a value computed by a second, independent path)
and to D-12's PackSmoke consumer (assert the materialized `.csproj`/`.cs`/`smoke.dbf` files are
actually present in the temp work dir before restore/build/run — "a copy step that silently no-ops
must not pass", per D-09's plan-level gotcha).

#### 3. The TOOLS-03 EXE-smoke step — direct template for D-12's PackSmoke consumer

**Location:** `net48-smoke` job, "Smoke-test both console tools end-to-end (TOOLS-03)" step,
lines 379-467. Key excerpts:

**Invoking the real process + explicit `$LASTEXITCODE` check** (lines 385-398):
```powershell
$dbfToCsvExe = 'DbfToCsv\bin\Release\net10.0\win-x64\DbfToCsv.exe'
if (-not (Test-Path $dbfToCsvExe)) {
  Write-Error "DbfToCsv.exe not found at $dbfToCsvExe -- check the RID/TFM build output path."
  exit 1
}
$csvOut = Join-Path $work 'smoke.csv'
& $dbfToCsvExe -i 'DbfToolsTests\smoke.dbf' -o $csvOut
# pwsh does NOT fail a step on a non-zero native exit code by default -- $LASTEXITCODE
# must be checked explicitly, same doctrine as every other guard in this job.
if ($LASTEXITCODE -ne 0) {
  Write-Error "DbfToCsv.exe exited $LASTEXITCODE against smoke.dbf -- expected 0."
  exit 1
}
```

**Specific known-value assertions + positive control** (lines 404-424):
```powershell
$csvLines = Get-Content $csvOut
if ($csvLines.Count -ne 3) {
  Write-Error "Expected 3 CSV lines (1 header + 2 data rows -- the delete-flagged record must be skipped), found $($csvLines.Count):`n$($csvLines -join "`n")"
  exit 1
}

$expectedColumns = @('CUST_NO', 'NAME', 'BALANCE', 'OPENED', 'ACTIVE')
$missingColumns = $expectedColumns | Where-Object { $csvLines[0] -notmatch [regex]::Escape($_) }
if ($missingColumns) {
  Write-Error "CSV header is missing expected column(s): $($missingColumns -join ', '). Header was: $($csvLines[0])"
  exit 1
}

# Positive control: a specific known cell value (SmokeFixtureTests.cs is the source of
# truth for smoke.dbf's exact contents) must actually appear in the CSV body, or a
# typo'd comparison above could have passed vacuously.
$csvBody = ($csvLines[1..($csvLines.Count - 1)]) -join "`n"
if ($csvBody -notmatch [regex]::Escape('Anchor Bay Trading')) {
  Write-Error "Expected cell value 'Anchor Bay Trading' not found in DbfToCsv.exe's output CSV body:`n$csvBody"
  exit 1
}
```
**Never a whole-file byte/hash compare** — this repo's doctrine (row/line counts plus specific
known values only). D-12's PackSmoke `Program.cs` must follow this exact shape: call
`ReadDbf<T>()`, then assert individual known field values with `Environment.Exit(1)` on mismatch
(the net48 console equivalent of `Write-Error; exit 1`), never a full-record equality/hash check.

**⚠ Where NOT to reuse `DbfToCsv.exe`'s pattern:** DbfToCsv reads via the **DataTable path**
(`DbfReader.ReadDataTable`), not `ReadDbf<T>()`. D-12 explicitly requires PackSmoke to call
`ReadDbf<T>()` — the generic/reflection path — because that is what proves "reflection-by-name
mapping survived packaging." Model `Program.cs`'s read call after `DbfToolsTests/DbfToolTests.cs`
line 22 (`List<Sample> result = DbfReader.ReadDbf<Sample>(dbfFile);`) and
`DbfToolsTests/SmokeFixtureTests.cs`'s `SmokeDbf_ReadDataTable_PinsColumnsAndSurvivingRows` test
(lines 63-93) for the **expected values** (same fixture, different reader) — see the "PackSmoke
consumer" pattern assignment below for the exact numbers.

#### 4. The existing REPO-04 pack guard — what D-03 REPLACES (full quote)

**Location:** `net48-smoke` job, "Assert exactly one packable project (REPO-04)" step,
`.github/workflows/ci.yml` lines 486-514, **in full**:
```powershell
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

    # WR-06: the assertion used to be `-notmatch '^DbfTools\.\d'`, which happily accepted the
    # SDK's ACCIDENTAL default version. DbfTools declared no <Version> at all, so pack emitted
    # DbfTools.1.0.0.nupkg while the assembly inside said 1.0.0716.2252 -- and this guard
    # confirmed only that *a* package existed, not that it was the one anyone intended to ship.
    # Read the DECLARED version out of the csproj and require the artifact to match it exactly.
    # No magic constant here: bumping <Version> in the csproj is all that is ever needed.
    $declaredVersion = ([xml](Get-Content DbfTools/DbfTools.csproj)).Project.PropertyGroup.Version |
                        Where-Object { $_ } | Select-Object -First 1
    if (-not $declaredVersion) {
      Write-Error "DbfTools.csproj declares no <Version> -- pack would fall back to the SDK default and the shipped package version would be an accident."
      exit 1
    }
    $expected = "DbfTools.$declaredVersion.nupkg"
    if ($nupkgs[0].Name -ne $expected) {
      Write-Error "The single .nupkg is '$($nupkgs[0].Name)', expected '$expected' (from DbfTools.csproj <Version>$declaredVersion</Version>). Package identity and declared version have drifted."
      exit 1
    }
    Write-Host "Pack guard passed: exactly one nupkg, $($nupkgs[0].Name), matching the declared <Version> $declaredVersion."
```
**Precisely where it XML-parses `<Version>`:** the line
```powershell
$declaredVersion = ([xml](Get-Content DbfTools/DbfTools.csproj)).Project.PropertyGroup.Version |
                    Where-Object { $_ } | Select-Object -First 1
```
— this element is DELETED by D-01. Everything from `# WR-06: the assertion used to be...` through
the final `Write-Host` (lines 497-514) must be REPLACED, not patched, per D-03's four checks
(count / shape-regex-with-sentinel / `0.0.0` rejection / MinVer-CLI cross-check). Only the first
three lines (`New-Item`, `dotnet pack`, `$nupkgs = Get-ChildItem ...`, the count-check block at
lines 490-495) survive unmodified — reuse them as check (1).

#### 5. The fail-closed trim-ban proof — MUST STAY LAST (position)

**Location:** `net48-smoke` job, "Assert PublishTrimmed/PublishAot are banned (TOOLS-02,
fail-closed proof)" step, lines 633-665. It is the **final functional step** of the job (only an
`if: always()` TRX-upload step follows it, at line 667). The step's own comment states this
explicitly (lines 619-626):
```
# !! STEP ORDER IS LOAD-BEARING. THIS STEP MUST STAY LAST. !!
# Publishing with -p:PublishTrimmed=true runs a BUILD of each Exe with that global property
# set, and the SDK does not emit the apphost .exe into bin/ for that configuration. MEASURED:
# after this step runs, DbfToCsv/bin/Release/net10.0/win-x64/DbfToCsv.exe and its
# Dbf2ClassGenerator counterpart are GONE. Every earlier step that consumes build output --
# the TOOLS-03 console smoke tests (real .exe), the REPO-04 pack guard (--no-build), and the
# net48 test run (--no-build) -- would fail with a confusing "exe not found" if this step were
# moved above them. Do not reorder it upward.
```
**D-11's PR-side pack-smoke step (COMPAT-04) must be inserted BEFORE this step** — i.e.
immediately after "Test (net48 runtime proof)" / "Assert net48 tests actually ran" (lines
542-591) and before the "Assert PublishTrimmed/PublishAot are banned" step (line 633). It also
consumes real build output (`DbfTools/bin/Release/...` via pack), so it too must run before the
trim-ban step destroys `bin/`.

#### 6. TRX-floor counter assertions — anti-false-green idiom

**`test` job** (ubuntu, line 51): `FLOOR=77`, implemented as an inline Python heredoc (lines
51-59+, not fully re-quoted here — pattern: parse the TRX XML, compare `passed`/`total`/`executed`
against a hard floor, fail on any non-zero `failed`/`error`/`timeout`/`aborted`/`notExecuted`).

**`net48-smoke` job** (windows, lines 545-591), fully quoted — this is the pwsh sibling of the
same idiom and the one to copy verbatim if the planner adds any new TRX-producing step:
```powershell
$FLOOR = 71

$problems = @()
if ($passed -lt $FLOOR)  { $problems += "passed=$passed is below the floor of $FLOOR -- net48 tests went missing" }
if ($failed -ne 0)       { $problems += "failed=$failed (must be 0)" }
if ($errors -ne 0)       { $problems += "error=$errors (must be 0)" }
if ($timeout -ne 0)      { $problems += "timeout=$timeout (must be 0)" }
if ($aborted -ne 0)      { $problems += "aborted=$aborted (must be 0)" }
if ($notExecuted -ne 0)  { $problems += "notExecuted=$notExecuted -- a test was skipped, so it proved nothing" }
if ($executed -ne $total){ $problems += "executed=$executed != total=$total -- not every discovered test actually ran" }

if ($problems.Count -gt 0) {
  Write-Error ("Anti-false-green gate FAILED:`n  - " + ($problems -join "`n  - ") + "`nA green net48 job that did not actually execute the full suite is treated as a failure.")
  exit 1
}
```
Neither floor (77 / 71) changes in this phase — no new MSTest tests are added by Phase 6 (D-12's
PackSmoke is deliberately NOT MSTest). **Do not lower either floor.**

#### 7. Every `actions/checkout` invocation — D-02 targets

Exactly **two** checkout steps in the current file, both with **no `fetch-depth` specified**
(defaults to `1`):
```yaml
# Line 16-17, `test` job:
- name: Checkout
  uses: actions/checkout@93cb6efe18208431cddfb8368fd83d5badbf9bfd # v5

# Line 312-313, `net48-smoke` job:
- name: Checkout
  uses: actions/checkout@93cb6efe18208431cddfb8368fd83d5badbf9bfd # v5
```
Both build and pack (the `test` job builds `DbfTools.CI.slnf`; `net48-smoke` builds/packs
`DbfTools.sln`), so **both** need `with: fetch-depth: 0` added (D-02). `release.yml`'s own
checkout(s) — in the new `publish` job — also need it (RESEARCH.md's skeleton already shows this).

#### 8. `on:` trigger widening (D-13) — exact insertion point

**Location:** lines 3-7:
```yaml
on:
  push:
    branches: [master]
  pull_request:
    branches: [master]
```
Add a sibling key, `workflow_call:`, **widening only** — job ids `test` (line 13) and
`net48-smoke` (line 309) are NOT renamed or reordered.

---

### `.github/workflows/release.yml` (NEW)

**Analog:** `.github/workflows/ci.yml`'s own job/step skeleton (checkout pin, setup-dotnet pin,
`shell: pwsh` convention) — there is no existing reusable-workflow caller in this repo to copy
from directly, so RESEARCH.md's verified skeleton (cross-checked against GitHub's own
`workflow_call`/`needs:` docs) is the correct basis:
```yaml
name: Release
on:
  push:
    tags: ['v*']
permissions:
  contents: read
jobs:
  call-ci:
    uses: ./.github/workflows/ci.yml
    secrets: inherit
  publish:
    needs: [call-ci]
    runs-on: ubuntu-latest
    permissions:
      packages: write
    steps:
      - uses: actions/checkout@93cb6efe18208431cddfb8368fd83d5badbf9bfd # v5
        with:
          fetch-depth: 0
      - uses: actions/setup-dotnet@67a3573c9a986a3f9c594539f4ab511d57bb3ce9 # v4
        with:
          dotnet-version: 10.0.x
      - run: dotnet pack DbfTools/DbfTools.csproj -c Release -o artifacts/release
      - run: >
          dotnet nuget push artifacts/release/*.nupkg
          --api-key ${{ secrets.GITHUB_TOKEN }}
          --source https://nuget.pkg.github.com/jbailey2900/index.json
```
Reuse the **same pinned SHA** for `actions/checkout` and `actions/setup-dotnet` as ci.yml (lines
17, 20, 313, 316) — do not introduce a second, unpinned or differently-pinned copy of either
action; consistency of pinned SHAs across workflow files is an implicit repo convention (every
`uses:` in ci.yml is SHA-pinned with a version comment, e.g. `actions/upload-artifact@ea165f8d...
# v4` at line 669).

Per D-16: pack by explicit project path (`DbfTools/DbfTools.csproj`), never by solution — matches
Phase 5 D-06's established discipline, and is the *containment* half; the REPO-04 solution-pack
guard remains the *detection* half in ci.yml (must keep packing `DbfTools.sln`, not the single
project, at line 490).

---

### `PackSmoke/PackSmoke.csproj.template` (NEW)

**Analog:** `DbfToCsv/DbfToCsv.csproj` (Exe-shape) crossed with `DbfToolsTests/DbfToolsTests.csproj`'s
net48 leg (for the `<TargetFramework>` and the **`PackageReference` to DbfTools**, which is the
entire point of this consumer — unlike every in-repo consumer, this one must NOT use
`ProjectReference`).

**`DbfToCsv.csproj` shape to follow** (Exe OutputType, no RID/self-contained complexity needed
here — PackSmoke is a plain net48 console, not a single-file publish target):
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net48</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <!-- Version comes from the local throwaway feed (D-10), NOT Directory.Packages.props --
         this project is intentionally OUTSIDE CPM (it is not tracked as a real .csproj; REPO-03
         would reject a real PackageReference to DbfTools from any tracked .csproj anyway, which
         is exactly why this lives as a .template, per D-09). -->
    <PackageReference Include="DbfTools" Version="*" />
  </ItemGroup>
</Project>
```
**Note the REPO-03 collision this deliberately creates and why the `.template` extension avoids
it** — REPO-03's guard pattern, already established in ci.yml lines 205-207:
```bash
sentinel "REPO-03 (DbfTools PackageReference)" "$PKGREF_PATTERN" \
  '<PackageReference Include="DbfTools" />' \
  '<ProjectReference Include="..\DbfTools\DbfTools.csproj" />'
```
— `$PKGREF_PATTERN` is exactly what `PackSmoke.csproj.template`'s content would match if it were
a tracked `.csproj`. The `git grep ... -- '*.csproj'` pathspec (line 221, 250) never matches a
`.template` file, which is D-09's whole mechanism. **Do not rename the file extension.**

**Materialize-step mechanics** — no direct in-repo analog for "copy a template into a temp dir as
a real file", but the shape is the same `Copy-Item` + `Join-Path $env:RUNNER_TEMP` idiom already
used by the TOOLS-03 EXE-smoke step (`$work = Join-Path $env:RUNNER_TEMP 'exe-smoke'`, line 382)
and RESEARCH.md's Pattern 3 draft (already shows `Copy-Item PackSmoke/PackSmoke.csproj.template
(Join-Path $work 'PackSmoke.csproj')`).

---

### `PackSmoke/Program.cs` (NEW)

**Analogs (composite — no single existing file matches):**
1. **`DbfToolsTests/sample.cs`** — the POCO shape `ReadDbf<T>()` maps onto (public
   auto-properties, PascalCase-matches-column-name, no constructor):
   ```csharp
   public class Sample
   {
       public int CUST_NO { get; set; }
       public string NAME { get; set; }
       public string STREET { get; set; }
       ...
       public DateTime FRST_CNTCT { get; set; }
   }
   ```
   PackSmoke's POCO must mirror this shape but target `smoke.dbf`'s 5 columns instead (see below).

2. **`DbfToolsTests/SmokeFixtureTests.cs`** — tamper-evident source of truth for `smoke.dbf`'s
   spec and exact values (lines 28-93, quoted above during mapping). Column list, types, and
   expected surviving-row values for the PackSmoke POCO + assertions:

   | Column | DBF type | .NET property type for `ReadDbf<T>()` |
   |---|---|---|
   | `CUST_NO` | `N`, width 6, 0 dp | `int` (or `long` — `ReadDataTable` uses `long`/`100234L`; `ReadDbf<T>` for `Sample.CUST_NO` uses `int` per sample.cs — **follow `int`, matching the established `Sample` POCO convention**) |
   | `NAME` | `C`, width 20 | `string` — **note:** `ReadDbf<T>()` TRIMS `'C'` values (unlike `ReadDataTable`, see `DbfToolsTests/EdgeCaseTests.cs` line 222 and `DeletedRecordTests.cs` line 115 comments: `// ReadDbf<T>() trims 'C' (DbfReader.cs:124-125)`) — assert `"Anchor Bay Trading"` **without** `.PadRight(20)`, unlike `SmokeFixtureTests.cs`'s DataTable-path assertion at line 82 |
   | `BALANCE` | `N`, width 9, 2 dp | `decimal` |
   | `OPENED` | `D`, width 8 | `DateTime` |
   | `ACTIVE` | `L`, width 1 | `bool` |

   **Fixture facts (from `BuildSmokeSpec()`, lines 28-40): 3 records, 1 delete-flagged (record
   index 1, "Deleted Ghost Corp") → `ReadDbf<T>()` must yield exactly 2 records surviving:**
   - Record 0: `CUST_NO=100234`, `NAME="Anchor Bay Trading"`, `BALANCE=1250.75m`,
     `OPENED=new DateTime(2019, 3, 14)`, `ACTIVE=true`
   - Record 1 (surviving, was DBF index 2): `CUST_NO=317890`, `NAME="Blue Heron Supply"`,
     `BALANCE=42.10m`, `OPENED=new DateTime(2022, 11, 30)`, `ACTIVE=false`

3. **ci.yml's TOOLS-03 EXE-smoke assertion shape** (lines 379-467, quoted in full above under
   `.github/workflows/ci.yml` § 3) — the pattern to mirror in C# console form:
   - Specific known-value assertions (not a whole-record equality/hash compare)
   - A positive control (assert a specific non-default value is actually present, e.g.
     `"Anchor Bay Trading"` — proves the read didn't just return defaulted/empty properties)
   - Explicit non-zero exit on mismatch — the net48 console equivalent of pwsh's explicit
     `$LASTEXITCODE` check: `Environment.Exit(1)` (or return non-zero from `Main`) on ANY
     assertion failure, never an uncaught-exception-as-failure-signal (matches this repo's
     "do not swallow, fail loudly" doctrine, but note PackSmoke is NOT `DbfTools/` — it is a
     consumer app, so `Environment.Exit(code)` on validation failure is the correct pattern,
     matching `Dbf2ClassGenerator/Tasks/SingleRun.cs`'s established consumer-app convention
     (exit codes: 0 = success, 1 = critical/validation error) rather than the library's
     throw-only rule.

**Suggested skeleton (synthesizing the three analogs above):**
```csharp
using System;
using DbfTools;

var records = DbfReader.ReadDbf<SmokeRecord>("smoke.dbf");

if (records.Count != 2)
{
    Console.Error.WriteLine($"Expected 2 surviving records, found {records.Count}.");
    Environment.Exit(1);
}

var first = records[0];
if (first.CUST_NO != 100234 || first.NAME != "Anchor Bay Trading" ||
    first.BALANCE != 1250.75m || first.OPENED != new DateTime(2019, 3, 14) || first.ACTIVE != true)
{
    Console.Error.WriteLine($"Record 0 mismatch: {first.CUST_NO}, {first.NAME}, {first.BALANCE}, {first.OPENED:O}, {first.ACTIVE}");
    Environment.Exit(1);
}

// ... same shape for records[1] (Blue Heron Supply) ...

Console.WriteLine("PackSmoke: ReadDbf<T>() reflection-by-name mapping survived packaging.");

public class SmokeRecord
{
    public int CUST_NO { get; set; }
    public string NAME { get; set; }
    public decimal BALANCE { get; set; }
    public DateTime OPENED { get; set; }
    public bool ACTIVE { get; set; }
}
```

---

## Shared Patterns

### Regex sentinel doctrine (bidirectional proof)
**Source:** `.github/workflows/ci.yml` lines 189-199 (`sentinel()` function).
**Apply to:** D-03's reshaped REPO-04 pack guard (filename-shape check); reused verbatim, adapted
to pwsh if the REPO-04 step stays `shell: pwsh`.

### Positive-control / `$mustRemain` doctrine
**Source:** `.github/workflows/ci.yml` lines 337-349 (CONS-03 step).
**Apply to:** every new guard added this phase — D-03's MinVer-CLI cross-check, D-09's
materialize-step file-presence check, D-12's PackSmoke known-value assertions, D-19's AUTH-01
`totalHits` body-shape check.

### `$LASTEXITCODE` / native-exit-code explicit check
**Source:** `.github/workflows/ci.yml` line 393-398 (comment: "pwsh does NOT fail a step on a
non-zero native exit code by default").
**Apply to:** any new pwsh step in ci.yml or release.yml that shells out to a `.exe` or
`dotnet run` — including D-11's PR-side pack-smoke invocation of the materialized `PackSmoke.exe`.

### TRX-floor anti-false-green gate
**Source:** `.github/workflows/ci.yml` lines 545-591 (net48-smoke) and line 51 (test, FLOOR=77).
**Apply to:** informational only this phase — floors do not change (D-12 deliberately avoids
MSTest specifically to NOT need a new TRX-floor gate).

### `Directory.Build.props` Condition-guarded default
**Source:** `Directory.Build.props` lines 10-22 (`IsPackable` default-deny).
**Apply to:** D-06's new `ContinuousIntegrationBuild` property block — same `Condition="'$(X)' ==
''"` / `Condition="'$(X)' == 'value'"` shape, own `PropertyGroup`, own explanatory comment.

### Central Package Management — one line per dependency, never inline `Version=`
**Source:** `Directory.Packages.props` lines 7-14.
**Apply to:** the new MinVer `PackageVersion` entry (D-01). CI's REPO-02 guard
(`.github/workflows/ci.yml` lines 186, 201-203, 211-237) actively fails any inline
`Version=` attribute on a `PackageReference` — MinVer's `PackageReference` in `DbfTools.csproj`
must carry `PrivateAssets="all"` only, no `Version=`.

## No Analog Found

None outright — every file in scope has at least a role-match analog (see table above). The two
weakest matches, flagged so the planner treats them with extra scrutiny rather than copy-paste
confidence:

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `.github/workflows/release.yml` | CI workflow | event-driven (tag push) | No existing reusable-workflow **caller** in this repo; skeleton is synthesized from ci.yml's job/step conventions plus RESEARCH.md's independently-verified `workflow_call`/`needs:` mechanics, not copied from a sibling file. |
| `PackSmoke/Program.cs` | utility/console asserter | CRUD (read-only) | No existing standalone net48 console that asserts DBF field values outside MSTest — composite analog assembled from `sample.cs` (POCO shape), `SmokeFixtureTests.cs` (fixture values), and ci.yml's TOOLS-03 step (assertion/exit-code shape). |

## Metadata

**Analog search scope:** `.github/workflows/ci.yml` (full, 672 lines, read in 3 passes:
1-30, 130-450, 450-672 — non-overlapping); `DbfTools/DbfTools.csproj` (full, 61 lines);
`Directory.Build.props` (full, 76 lines); `Directory.Packages.props` (full, 17 lines);
`DbfToCsv/DbfToCsv.csproj` (full, 49 lines); `DbfToolsTests/SmokeFixtureTests.cs` (full, 95
lines); `DbfToolsTests/sample.cs` (POCO excerpt, lines 10-21); grep sweeps for
`actions/checkout`, `class Sample`, `ReadDbf<T>` usage across `DbfToolsTests/*.cs`.
**Files scanned:** 8 read in full/targeted-excerpt, plus grep-only surveys of ~12 test files for
`ReadDbf<T>()` POCO conventions.
**Pattern extraction date:** 2026-07-14
