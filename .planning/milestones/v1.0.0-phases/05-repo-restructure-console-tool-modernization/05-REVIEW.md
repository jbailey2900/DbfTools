---
phase: 05-repo-restructure-console-tool-modernization
reviewed: 2026-07-14T00:00:00Z
depth: standard
files_reviewed: 11
files_reviewed_list:
  - .claude/CLAUDE.md
  - .github/workflows/ci.yml
  - .gitignore
  - Dbf2ClassGenerator/Dbf2ClassGenerator.csproj
  - DbfToCsv/DbfToCsv.csproj
  - DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml
  - DbfTools/DbfTools.csproj
  - DbfToolsTests/DbfToolsTests.csproj
  - DbfToolsTests/SmokeFixtureTests.cs
  - Directory.Build.props
  - Directory.Packages.props
findings:
  critical: 2
  warning: 9
  info: 6
  total: 17
status: issues_found
---

# Phase 5: Code Review Report

**Reviewed:** 2026-07-14
**Depth:** standard
**Files Reviewed:** 11
**Status:** issues_found

## Summary

This phase's substance is almost entirely *guards* — Directory.Build.props default-deny
`IsPackable`, Directory.Packages.props CPM, `BanPublishTrimmed`, and four new CI assertion
steps. Guards are the one class of code where "it looks right" is worth nothing: a guard that
cannot fail is indistinguishable from no guard, and it is worse, because it manufactures
confidence. The review therefore concentrated on falsifiability.

Verified as genuinely non-vacuous: the CONS-02 obfuscation guard (tri-state `git grep` handling
plus a same-pattern sentinel in its own file), the CONS-03 sln-absence assertion (`$mustRemain`
positive control), the REPO-04 pack guard (count **and** package-name assertion, packing into a
clean dedicated directory), and the two console-tool EXE smoke tests (real `.exe`, real DBF,
content assertions with explicit `$LASTEXITCODE` checks — an easy thing to get wrong in pwsh and
they got it right). The `.snupkg` produced by `IncludeSymbols` does not pollute the REPO-04
`-Filter *.nupkg` count. `DbfTools` still has zero `PackageReference` entries; all three consumers
still use `ProjectReference`; the library is still `netstandard2.0`. Those hold.

Two things do not hold, and both sit directly on top of a stated hard project constraint.

The PublishTrimmed ban — the only control standing between a trimmer and *silent, exception-free*
DBF column mis-mapping — is implemented as a per-project opt-in on `DbfToCsv` alone.
`Dbf2ClassGenerator` is an `Exe` with a `ProjectReference` to `DbfTools` and no ban whatsoever.
This is precisely the "the next project someone adds is trimmable by birth" failure mode that
`Directory.Build.props` itself argues against, in prose, twelve lines above, for `IsPackable`. The
reasoning was applied to packaging and not to trimming.

And the `.gitignore` PII deny-list — the enforcing control for "no real Aloha POS tables in git,
ever, history is permanent" — lists `*.dbf`/`*.DBF` and `*.dbt`/`*.DBT` in both cases but
`*.cdx`, `*.fpt`, `*.idx` in lowercase only. `.fpt` is the memo file: it holds actual field
content. On any case-sensitive checkout, `TABLE.FPT` is not ignored.

Separately, one of the four new CI guards is measurably vacuous today: the REPO-02 inline-version
regex matches nothing anywhere in the repository, and every "positive control" attached to it
tests a *different* pattern, so a typo in it would never be noticed. And the net48 anti-false-green
floor is set to 69 in a step whose own comment states the real count is 71 — the comment argues
against loose floors and the value is loose.

## Critical Issues

### CR-01: PublishTrimmed ban covers only DbfToCsv; Dbf2ClassGenerator and every future project are trimmable by default

**File:** `DbfToCsv/DbfToCsv.csproj:66-68`, `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj:1-23`, `Directory.Build.props:10-22`

**Issue:** The project constraint is that trimming must be **impossible**, not merely discouraged,
because `DbfTools` maps DBF columns to CLR properties by name via reflection and a trimmed-away
property does not throw — it silently reads its column as a default value. The enforcement is a
single MSBuild `Target` living inside `DbfToCsv.csproj`:

```xml
<Target Name="BanPublishTrimmed" BeforeTargets="Publish;PrepareForPublish" Condition="'$(PublishTrimmed)' == 'true'">
```

`Dbf2ClassGenerator.csproj` is also `<OutputType>Exe</OutputType>`, also `RuntimeIdentifier=win-x64`,
also `PublishSingleFile=true`, and also carries `<ProjectReference Include="..\DbfTools\DbfTools.csproj" />`
— with no `BanPublishTrimmed` target and no `UndefineProperties="PublishTrimmed"`. Nothing in the
repo prevents `dotnet publish Dbf2ClassGenerator -p:PublishTrimmed=true`, and nothing prevents the
*next* console/consumer project added to this solution from being trimmable from birth.

This is exactly the argument `Directory.Build.props:14-19` makes, in its own comment, for making
`IsPackable` a default-**deny** rather than a per-project opt-out:

> "the failure mode being defended against is the NEXT project someone adds to this repo: under a
> per-project opt-out, a new project is packable by birth and nobody notices until a stray .nupkg
> ships"

The identical reasoning applies verbatim to trimming, with a strictly worse blast radius (a stray
`.nupkg` is noisy; a trimmed reflection map is silent data corruption in POS data). The doctrine was
established this phase and then not applied to the hazard it was established for.

**Fix:** Hoist the ban to `Directory.Build.props` so it is repo-wide and default-deny, and keep the
`UndefineProperties` shim on every `ProjectReference` to the netstandard2.0 library (otherwise
NETSDK1124 fires on `DbfTools` first and masks the real diagnostic):

```xml
<!-- Directory.Build.props -->
<Target Name="BanPublishTrimmed"
        BeforeTargets="Publish;PrepareForPublish"
        Condition="'$(PublishTrimmed)' == 'true' or '$(PublishAot)' == 'true'">
  <Error Text="PublishTrimmed/PublishAot is incompatible with DbfTools' reflection-by-name property mapping. Trimming silently mis-maps DBF columns instead of failing loudly. See TOOLS-02." />
</Target>
```

```xml
<!-- Dbf2ClassGenerator/Dbf2ClassGenerator.csproj -->
<ProjectReference Include="..\DbfTools\DbfTools.csproj" UndefineProperties="PublishTrimmed" />
```

Note `PublishAot=true` implies trimming and is currently unguarded even in `DbfToCsv`.

---

### CR-02: .gitignore PII deny-list is case-asymmetric — `*.FPT`, `*.CDX`, `*.IDX` are not ignored on a case-sensitive checkout

**File:** `.gitignore:388-396`

**Issue:** "No PII in git" is a hard, irreversible project constraint (git history is permanent).
The enforcing control is this deny-list:

```gitignore
*.dbf
*.DBF
*.dbt
*.DBT
*.cdx     <-- no *.CDX
*.fpt     <-- no *.FPT
*.idx     <-- no *.IDX
```

`.dbf` and `.dbt` were correctly given both cases; `.cdx`, `.fpt` and `.idx` were not. On Windows
with the default `core.ignorecase=true` these still match by accident — but that is exactly the
"accident, not a guarantee" hazard this same file explicitly reasons about 200 lines earlier when
justifying the root-anchored `/Publish/` rule:

> "The `publish/` rule immediately above only matches this on a case-insensitive filesystem
> (core.ignorecase=true) -- an accident, not a guarantee."

The reasoning was applied to a build-output directory and not to the PII guard. On a case-sensitive
checkout (Linux/macOS dev machine, WSL, a Linux CI runner, or Windows with `core.ignorecase=false`),
a `git add -A` over a directory containing real Aloha tables commits `TABLE.FPT` — the FoxPro **memo
file, which holds actual field content** — plus `TABLE.CDX`/`TABLE.IDX`, whose index nodes carry
verbatim key values from the table. The `.DBF` itself would be blocked; its data would not be.

Legacy xBase/Aloha tooling routinely emits uppercase filenames, so this is not a hypothetical
casing.

**Fix:** Make the rules case-explicit rather than relying on the filesystem, matching the doctrine
already applied to `/Publish/`:

```gitignore
*.[Dd][Bb][Ff]
*.[Dd][Bb][Tt]
*.[Cc][Dd][Xx]
*.[Ff][Pp][Tt]
*.[Ii][Dd][Xx]
*.[Mm][Dd][Xx]
*.[Nn][Tt][Xx]
!DbfToolsTests/sample.dbf
!DbfToolsTests/smoke.dbf
```

## Warnings

### WR-01: net48 anti-false-green floor (69) contradicts its own comment (71) — two tests can vanish silently

**File:** `.github/workflows/ci.yml:455-460`

**Issue:** The comment states the floor is "deliberately close to the real count (71 as of this
commit, up from 69 after plan 05-05 added SmokeFixtureTests)" and warns that "a loose floor lets
whole suites vanish silently". The value on the next line is then `$FLOOR = 69`. The comment was
updated for the two new `SmokeFixtureTests` methods; the constant was not. The gate now tolerates
the silent disappearance of exactly the two tests this phase added — including
`SmokeDbf_MatchesDbfFileBuilderOutput_TamperEvidence`, the tamper-evidence test for the new fixture.

Counted from source (`[TestMethod]` + `[DataRow]` expansion, less the `Integration`-categorised
tests the filter excludes), net48 discovers ~71-72 tests and net10.0 ~77-78 (the six
`GeneratorRoundTripTests` are net10.0-only). The net10.0 floor of 75 (`ci.yml:48`) carries the same
~3-test slack.

**Fix:**

```yaml
$FLOOR = 71     # ci.yml:460 (net48)
```

```yaml
TRX="$TRX" FLOOR=77 python3 - <<'PY'   # ci.yml:48 (net10.0)
```

Confirm both against an actual run's TRX counters and treat any future gap as "tests went missing",
per the step's own stated intent.

---

### WR-02: REPO-02 inline-version guard is vacuous — its regex matches nothing, and none of its "positive controls" exercise that regex

**File:** `.github/workflows/ci.yml:169-223`

**Issue:** The step's own comment invokes the D-05/D-06 doctrine — "a negative-only guard goes
vacuous the moment its pattern is typo'd. Assert known-present content, not just the absence of a
pattern." The controls it then adds do not do that. They assert:

1. `Directory.Packages.props` exists
2. it contains `ManagePackageVersionsCentrally>true<`
3. it contains ≥6 `<PackageVersion ` lines

None of these three exercises the guard's actual regex, `PackageReference[^/]*Version=`. Verified
against the working tree: that pattern matches **zero** lines anywhere in the repo (`git grep -E
'PackageReference[^/]*Version=' -- '*.csproj'` → exit 1). If it were mistyped
(`PackageRefrence[^/]*Version=`, `[^/]+` instead of `[^/]*`, a stray anchor), all three positive
controls would still pass and the step would report green forever while scanning for a pattern that
can never match. This is the precise false-green class the CONS-02 guard above it defends against
correctly — CONS-02 greps its *own* file with the *same* `$PATTERN` as a sentinel. REPO-02 has no
such sentinel. Same for REPO-03's `PackageReference Include="DbfTools"` pattern, whose "positive
half" (WR-03) greps for `ProjectReference`, a different string.

Note this guard is defence-in-depth (NuGet's own NU1008 also rejects an inline version while CPM is
on), which is why this is a Warning and not a Blocker — but a defence-in-depth layer that cannot
fire is not a layer.

**Fix:** Give the regex a sentinel it must match, mirroring CONS-02's `git grep -q ... --
.github/workflows/ci.yml` control. Simplest: commit a fixture line the pattern is required to hit,
e.g. add to this step —

```bash
# Positive control: the REPO-02 pattern must still match a known-good synthetic sample, or it
# has gone vacuous. Mirrors the CONS-02 sentinel doctrine.
if ! printf '%s\n' '<PackageReference Include="Sentinel" Version="1.0.0" />' \
     | grep -q -E 'PackageReference[^/]*Version='; then
  echo "::error::REPO-02 pattern no longer matches a known inline-version line -- the regex is vacuous. Fix it."
  exit 1
fi
```

Apply the same treatment to the REPO-03 `PackageReference Include="DbfTools"` pattern.

---

### WR-03: REPO-03 positive control is a brittle backslash literal pinned to exactly 3 — it will go RED on a non-violation

**File:** `.github/workflows/ci.yml:228-233`

**Issue:**

```bash
PROJECT_REF_FILES="$(git grep -c -F 'ProjectReference Include="..\DbfTools\DbfTools.csproj"' -- '*.csproj' | wc -l)"
if [ "$PROJECT_REF_FILES" -ne 3 ]; then
```

Two brittleness sources, both producing a **false RED** (CI fails while the invariant it guards is
intact), which trains maintainers to weaken the guard:

1. `-F` fixed-string on a **backslash** path. MSBuild accepts `../DbfTools/DbfTools.csproj`
   equally, and that is what `dotnet add reference` writes on Linux/macOS. A single contributor
   touching a `ProjectReference` from a non-Windows machine breaks this guard for a legal path.
2. `-ne 3` hard-codes the current consumer count. Adding a fourth legitimate in-repo consumer of
   `DbfTools` fails the guard, and the "fix" is to bump a magic number — the same maintenance trap
   as WR-01.

The corresponding negative pattern, `PackageReference Include="DbfTools"`, is likewise a narrow
literal: it misses `Include='DbfTools'` (single quotes, legal XML) and
`<PackageReference Version="1.0.0" Include="DbfTools" />` (attribute reordering, legal MSBuild).

**Fix:** Match separator-agnostically and assert a floor rather than an exact count:

```bash
PROJECT_REF_FILES="$(git grep -l -E 'ProjectReference[^>]*Include="\.\.[\\/]DbfTools[\\/]DbfTools\.csproj"' -- '*.csproj' | wc -l)"
if [ "$PROJECT_REF_FILES" -lt 3 ]; then
  echo "::error::Expected at least 3 .csproj files with a ProjectReference to DbfTools.csproj, found $PROJECT_REF_FILES -- REPO-03's positive control failed."
  exit 1
fi
```

and widen the negative pattern to `PackageReference[^>]*Include=["'\'']DbfTools["'\'']`.

---

### WR-04: BanPublishTrimmed is never exercised in CI, and depends on an SDK-internal target ordering that can drift silently

**File:** `DbfToCsv/DbfToCsv.csproj:66-68`, `.github/workflows/ci.yml` (no publish step exists)

**Issue:** The repo's stated doctrine is "A guard that has only ever been green is an untested
guard" (`ci.yml:86`, `ci.yml:402-403`) — and it is applied rigorously to CONS-02, CONS-03, REPO-04.
`BanPublishTrimmed` gets none of it. No CI step ever runs `dotnet publish` at all, so:

- there is no evidence the target still fires;
- the target's correctness rests on `BeforeTargets="Publish;PrepareForPublish"` continuing to
  precede `PrepareForILLink`/`_RunILLink` in the SDK's publish graph. The comment documents this was
  empirically confirmed with `-v:diag` — against **one** SDK version. A .NET SDK upgrade that renames
  or reorders those internal targets makes the guard vacuous, and *nothing* would notice, because
  the failure is silent by construction: a trimmed `DbfToCsv.exe` is produced, exits 0, and writes a
  CSV with columns quietly reading as defaults.

The comment even notes the pre-fix failure mode: a guard hooked only to `Publish` "still lets the SDK
trim the assemblies and copy a trimmed DbfToCsv.exe into the publish directory before the Error
fires". That artifact-on-disk hazard is one SDK bump away from returning, undetected.

**Fix:** Add an expected-failure step to `net48-smoke` (the Windows job) that asserts both a non-zero
exit *and* the absence of a produced artifact:

```yaml
- name: Assert PublishTrimmed is banned (TOOLS-02, fail-closed proof)
  shell: pwsh
  run: |
    $out = Join-Path $env:RUNNER_TEMP 'trimguard'
    dotnet publish DbfToCsv\DbfToCsv.csproj -c Release -p:PublishTrimmed=true -o $out 2>&1 | Tee-Object -Variable log
    if ($LASTEXITCODE -eq 0) {
      Write-Error "dotnet publish -p:PublishTrimmed=true SUCCEEDED -- BanPublishTrimmed did not fire. The trim guard is vacuous."
      exit 1
    }
    if ($log -notmatch 'TOOLS-02') {
      Write-Error "Publish failed, but not with BanPublishTrimmed's diagnostic -- it failed for an unrelated reason, so the guard is unproven:`n$log"
      exit 1
    }
    if (Test-Path (Join-Path $out 'DbfToCsv.exe')) {
      Write-Error "A DbfToCsv.exe was produced despite the trim ban -- the guard fired too late in the publish graph."
      exit 1
    }
    Write-Host "Trim guard proven: publish blocked with the TOOLS-02 diagnostic, no artifact produced."
```

The `-notmatch 'TOOLS-02'` check is the positive control: it prevents a publish that fails for some
*other* reason (e.g. NETSDK1124 leaking through) from masquerading as a working guard.

---

### WR-05: Dbf2ClassGenerator left at `DebugType none` while DbfToCsv was fixed to `portable`, for a rationale that applies identically to both

**File:** `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj:11-12`

**Issue:**

```xml
<DebugType>none</DebugType>
<DebugSymbols>false</DebugSymbols>
```

`DbfToCsv.csproj:16` was changed this phase to `<DebugType>portable</DebugType>` with the stated
reason: "Without a PDB, a production stack trace from this app carries no file or line numbers."
That sentence is true of `Dbf2ClassGenerator` word for word — it is the other console tool, in a
phase titled *console tool modernization*, and it is the one whose exception path (`Environment.Exit`
from `SingleRun`/`BatchRun`, plus an unguarded `DbfFormatException` escaping `Process`) is *more*
likely to surface a raw stack trace to a user. It was modernized for TFM (net8.0 → net10.0) and CPM
but its debug configuration was not touched.

**Fix:** Bring it to parity with `DbfToCsv`, or hoist the setting to `Directory.Build.props`
alongside the other shared properties:

```xml
<DebugType>portable</DebugType>
```

(and drop the now-redundant `<DebugSymbols>false</DebugSymbols>`).

---

### WR-06: DbfTools is IsPackable=true with zero package metadata; package version (1.0.0) already diverges from AssemblyVersion (1.0.0716.2252)

**File:** `DbfTools/DbfTools.csproj:3-25`

**Issue:** The project now opts into packaging (`<IsPackable>true</IsPackable>`) and CI packs it on
every run, but the file declares no `PackageId`, `Version`/`PackageVersion`, `Description`,
`Authors`, `RepositoryUrl`, `PackageLicenseExpression`, or `PackageReadmeFile`. Consequences today:

- `dotnet pack` emits **`DbfTools.1.0.0.nupkg`** (the SDK's default `Version`), while
  `AssemblyVersion`/`FileVersion` say `1.0.0716.2252`. The package version and the assembly version
  inside it are already inconsistent — on a milestone whose Core Value is a "properly versioned
  NuGet package on GitHub Packages".
- The REPO-04 guard's assertion is `$nupkgs[0].Name -notmatch '^DbfTools\.\d'` — which happily
  accepts the accidental default `1.0.0`, so the guard confirms *a* package exists but not that it
  is the one anyone intended to ship.
- `1.0.0716.2252` is itself a date-stamped leftover (`0716` = a build date), not a semantic version.
  Consumers resolving `PackageReference Include="DbfTools" Version="1.0.0"` will bind to an assembly
  identity that no longer tracks it.

**Fix:** Establish the package identity explicitly and drive `AssemblyVersion` from it, so pack
output and assembly identity cannot drift:

```xml
<PropertyGroup>
  <PackageId>DbfTools</PackageId>
  <Version>1.0.0</Version>
  <Description>Reads legacy dBASE/DBF files into typed objects or a DataTable. netstandard2.0; consumable from .NET Framework 4.8.</Description>
  <Authors>Jon Bailey</Authors>
  <RepositoryUrl>https://github.com/&lt;owner&gt;/DbfTools</RepositoryUrl>
  <PackageLicenseExpression>MIT</PackageLicenseExpression>
  <!-- AssemblyVersion/FileVersion now derive from Version; the 1.0.0716.2252 literal was a
       date-stamped obfuscation-era leftover and is removed. -->
</PropertyGroup>
```

If GitHub Packages publishing is deliberately deferred to a later phase, at minimum reconcile the
two version numbers now and tighten the REPO-04 name assertion to the expected version, so the
guard means something.

---

### WR-07: smoke.dbf's byte-exact tamper-evidence test relies on git's heuristic binary detection under `* text=auto`

**File:** `DbfToolsTests/SmokeFixtureTests.cs:52-61`, `.gitattributes:4`, `.gitignore:396`

**Issue:** `SmokeDbf_MatchesDbfFileBuilderOutput_TamperEvidence` performs a byte-for-byte
`CollectionAssert.AreEqual(rebuilt, committed)` against the committed binary fixture. `.gitattributes`
declares `* text=auto`, which subjects **every** file to git's line-ending normalization unless git's
own heuristic classifies it as binary (NUL byte within the first 8000 bytes). `smoke.dbf` happens to
be safe — its field-descriptor name padding contains NULs — but that is a property of the current
fixture content, not a declared contract. Any `0x0D`/`0x0A` byte inside a record field (entirely
legal in a `C` field, and a plausible future fixture edit) combined with a fixture that ever loses its
early NULs would make the checked-out bytes differ from the committed bytes on a CRLF platform, and
the tamper-evidence test would fail with a message accusing the fixture of "drifting into an
unexplained blob" when the real culprit is git.

This is the same "safe on a case-insensitive/CRLF-by-default filesystem by accident, not by
guarantee" class that `.gitignore:182-187` was explicitly hardened against for `/Publish/`. A fixture
whose entire purpose is byte-exactness should say so.

**Fix:** Declare the fixtures binary explicitly, so no heuristic is involved:

```gitattributes
# Byte-exact test fixtures: SmokeFixtureTests asserts these byte-for-byte against
# DbfFileBuilder's output. `* text=auto` above must never touch them.
*.dbf binary
*.dbt binary
```

---

### WR-08: CLAUDE.md is stale on facts this phase changed — including a file it deleted

**File:** `.claude/CLAUDE.md:66`, `.claude/CLAUDE.md:88-90`

**Issue:** `CLAUDE.md` is the primary standing guard-rail for future agents working in this repo (it
carries the Anti-Patterns section that exists specifically to stop obfuscation and broad-catch
regressions). It now contains statements this phase falsified:

- **Line 88-90:** *"A stale `DbfToCsv/FodyWeavers.xml` still exists on disk but is inert — no
  `Costura.Fody` PackageReference remains."* — `FodyWeavers.xml` was **deleted** this phase
  (commit `122d05b`). The file no longer exists. Verified: no tracked reference to it remains
  anywhere (`git grep -i fody` returns only prose and the `.gitignore` `FodyWeavers.xsd` rule).
- **Line 66:** *"Lockfile: Implicit (`.csproj` PackageReference entries)"* — package versions are
  now centrally managed in `Directory.Packages.props`; no `.csproj` carries a version, and CI
  actively enforces that.

Also unmentioned anywhere in `CLAUDE.md`, despite being the load-bearing output of this phase:
`Directory.Build.props` (default-deny `IsPackable`, shared `LangVersion`/`Nullable`/`ImplicitUsings`),
`Directory.Packages.props` (CPM), the `BanPublishTrimmed` target, and the `smoke.dbf` fixture. An
agent reading only `CLAUDE.md` would not know trimming is banned or that inline `Version=` attributes
will fail CI.

**Fix:** Update the STACK-sourced block — delete the FodyWeavers.xml paragraph, change the lockfile
line to `Central Package Management (Directory.Packages.props)`, and add a short "Build
infrastructure" subsection naming `Directory.Build.props` (IsPackable default-deny; exactly one
packable project), `Directory.Packages.props` (no inline `Version=` — CI enforces), and
`BanPublishTrimmed` (trimming is a build error; reflection-by-name mapping). The trimming ban in
particular belongs in the **Anti-Patterns** section, next to "Reintroducing obfuscation" — it is the
same silent-symbol-renaming failure class.

---

### WR-09: FolderProfile.pubxml duplicates the TFM and drops the RID; nothing in CI publishes with it, so drift is undetectable

**File:** `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml:5-10`

**Issue:** The profile hard-codes `<TargetFramework>net10.0</TargetFramework>`, duplicating
`DbfToCsv.csproj:5`. This phase just moved that TFM (net8.0 → net10.0) in the csproj; the next such
move will silently desynchronize the profile, and no CI step publishes via this profile, so nothing
would catch it. The profile also omits `<RuntimeIdentifier>` and `<SelfContained>` while the csproj
sets `win-x64` / `false`, and declares `<Platform>Any CPU</Platform>` against a project pinned to a
win-x64 RID — a set of half-specified, half-inherited settings that is exactly the "unreproducible
build input" disease class the `.gitignore` comment (lines 195-201) says this file was committed to
cure.

**Fix:** Drop the duplicated `<TargetFramework>` (it is inherited from the csproj, which is the
single source of truth), or — better, and consistent with this phase's doctrine — add a CI step in
`net48-smoke` that actually runs `dotnet publish DbfToCsv\DbfToCsv.csproj -p:PublishProfile=FolderProfile`
and asserts a `DbfToCsv.exe` lands in `Publish\`. A committed build input that CI never executes is
documentation, not a build input.

## Info

### IN-01: DbfToCsv is registered in the solution with the legacy (non-SDK) C# project-type GUID

**File:** `DbfTools.sln:12`
**Issue:** `DbfToCsv` uses `{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}` (legacy csproj) while `DbfTools`,
`DbfToolsTests` and `Dbf2ClassGenerator` all use `{9A19103F-16F7-4668-BE54-9A1E7A4F7556}` (SDK-style).
`DbfToCsv.csproj` is `Sdk="Microsoft.NET.Sdk"`. The `dotnet` CLI ignores this, but Visual Studio can
load the project through the legacy project system, producing behavior that diverges from CI.
**Fix:** Change the GUID on `DbfTools.sln:12` to `{9A19103F-16F7-4668-BE54-9A1E7A4F7556}`.

---

### IN-02: Orphan `DbfToCsv/FodyWeavers.xsd` remains on disk after the FodyWeavers.xml deletion

**File:** `DbfToCsv/FodyWeavers.xsd` (untracked; matched by `.gitignore:378`)
**Issue:** The `.xml` was deleted; the auto-generated `.xsd` schema companion is still present in
working trees. It is gitignored so it cannot reach the repo, but it is dead weight that will confuse
the next person grepping for Fody.
**Fix:** Delete `DbfToCsv/FodyWeavers.xsd` locally. No repo change needed.

---

### IN-03: CI smoke's CSV header assertion is substring-based, so it cannot detect wrong column order or extra columns

**File:** `.github/workflows/ci.yml:338-343`
**Issue:** `$expectedColumns | Where-Object { $csvLines[0] -notmatch [regex]::Escape($_) }` asserts only
that each name *appears somewhere* in the header line. A header of `ACTIVE,NAME,CUST_NO,BALANCE,OPENED,BOGUS`
passes. Column *order* is precisely what a field-descriptor cursor desync corrupts — the known defect
class of the deleted `DbfToolsNet` parser.
**Fix:** Assert the exact header: `if ($csvLines[0] -ne 'CUST_NO,NAME,BALANCE,OPENED,ACTIVE') { ... }`.

---

### IN-04: Directory.Build.props pins LangVersion 12.0 globally, capping the net10.0 console apps below their TFM default

**File:** `Directory.Build.props:7`
**Issue:** `<LangVersion>12.0</LangVersion>` applies to all four projects. `CLAUDE.md:56` states "the
console apps target .NET 10.0 and may use newer language features" — net10.0's default LangVersion is
C# 14. The hoist ("verified duplicated identically before being hoisted here") preserved the old
value, silently making the stated intent false.
**Fix:** Either pin `12.0` only for `DbfTools` (where netstandard2.0 makes a conservative pin
defensible) and let the apps take their TFM default, or drop the global pin and update `CLAUDE.md`.

---

### IN-05: PII deny-list omits several xBase/FoxPro sidecar formats

**File:** `.gitignore:388-394`
**Issue:** Beyond the casing gap in CR-02, the list omits `*.mdx`, `*.ntx`, `*.dbc`, `*.dct`, `*.dcx`,
`*.tbk`, `*.smt` — other xBase index/container/backup companions that can accompany a real table
directory and can carry table content.
**Fix:** Extend the deny-list (with case-insensitive character classes, per CR-02).

---

### IN-06: The ubuntu `test` job builds the net48 TFM leg, which depends on Mono reference assemblies being present on the runner image

**File:** `.github/workflows/ci.yml:29`
**Issue:** `dotnet build DbfTools.CI.slnf -c Release --no-restore` builds `DbfToolsTests` with **no
`-f`**, so both `net48` and `net10.0` legs are built — on ubuntu. This resolves today only because
the `ubuntu-latest` image ships Mono's .NETFramework reference assemblies. It is not declared
anywhere, and no `Microsoft.NETFramework.ReferenceAssemblies` PackageReference exists in
`Directory.Packages.props`. A runner-image change dropping Mono breaks the required `test` check with
MSB3644, for reasons unrelated to any code change. Pre-existing (not introduced this phase), but the
phase touched both the TFM list and the CI job.
**Fix:** Either scope the build to the TFM under test (`dotnet build DbfTools.CI.slnf -c Release
--no-restore -f net10.0`) since the net48 leg is proven by the Windows `net48-smoke` job anyway, or
declare the dependency by adding `Microsoft.NETFramework.ReferenceAssemblies` to CPM and referencing
it under a `'$(TargetFramework)'=='net48'` condition.

---

_Reviewed: 2026-07-14_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
