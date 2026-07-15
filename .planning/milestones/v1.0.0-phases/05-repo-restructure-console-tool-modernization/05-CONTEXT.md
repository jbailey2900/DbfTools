# Phase 5: Repo Restructure & Console Tool Modernization - Context

**Gathered:** 2026-07-14
**Status:** Ready for planning

<domain>
## Phase Boundary

Make the packaging boundary obvious and mistake-proof before Phase 6 packs anything:
exactly one project can ever be packed, package versions are centrally pinned, the two
console tools build against the consolidated library on one consistent TFM, and the
`PublishTrimmed` landmine is defused with a fail-closed guard.

Requirements: **REPO-01, REPO-02, REPO-03, REPO-04, TOOLS-01, TOOLS-02, TOOLS-03.**

**"Restructure" in this phase's title means BUILD CONFIGURATION, not directories.**
The discussion explicitly rejected a `src/` + `tests/` directory move (see D-01). The
phase is to be renamed accordingly (D-11).

Out of scope: any packing/publishing/feed auth (Phase 6), any library source change,
any directory moves.

</domain>

<decisions>
## Implementation Decisions

### Repo layout (REPO-01, REPO-02)

- **D-01: STAY FLAT. Do NOT move projects into `src/` + `tests/`.** The four project
  directories (`DbfTools/`, `DbfToCsv/`, `Dbf2ClassGenerator/`, `DbfToolsTests/`) remain
  at the repo root, exactly where they are.

  **Why:** MSBuild has no concept of "src/ means packable." `Directory.Build.props` and
  `Directory.Packages.props` are discovered by walking *up* from each project directory
  and stopping at the first match — a root-level pair covers a flat layout and a `src/`
  layout **identically**. The move delivers nothing for REPO-01..04 while charging real
  cost: it rewrites the inputs of both REQUIRED CI checks in the same PR, forces the
  `.gitignore` `*.dbf` negation to be re-pointed (or the committed `sample.dbf` fixture
  silently de-tracks), and injects a bulk rename diff mid-milestone — the exact hazard
  ROADMAP.md already names in Phase 5's own dependency rationale ("never conflate a
  rename diff with a behavior diff").

  **Landmine for the planner:** a `src/Directory.Build.props` would *shadow* a root one
  entirely unless it re-imports via `GetPathOfFileAbove`. Not applicable now, but do not
  "helpfully" add a nested props file.

- **D-02: Create `Directory.Build.props` and `Directory.Packages.props` at the repo root.**
  Both are new files. Centralize shared MSBuild properties (REPO-01) and enable Central
  Package Management (REPO-02); strip inline `Version=` attributes from every
  `PackageReference` in all four csproj files.

- **D-03: `ProjectReference` stays the in-repo linkage (REPO-03).** No `PackageReference`
  to `DbfTools` from any in-repo project, ever. This is already true today; the phase
  must not regress it.

### Packable boundary (REPO-04)

- **D-04: Default-deny.** `Directory.Build.props` sets
  `<IsPackable Condition="'$(IsPackable)' == ''">false</IsPackable>`; `DbfTools.csproj`
  opts back in with `<IsPackable>true</IsPackable>`.

  **Why default-deny over per-project opt-out:** the failure mode being guarded is *the
  next project someone adds*. Default-allow means that project is packable by birth and
  nobody finds out. `Directory.Build.props` is imported before the csproj body (via
  `Microsoft.Common.props`), so the library's `true` cleanly wins last-write. The
  `Condition="'$(IsPackable)' == ''"` guard ensures a per-project value or a `-p:` override
  is never clobbered.

  **Verified:** `IsPackable` is the complete knob. NuGet's `Pack`/`GenerateNuspec` targets
  are conditioned on it, so `OutputType=Exe` projects emit no `.nupkg` under
  `dotnet pack <solution>` regardless of `PackAsTool` / `GeneratePackageOnBuild` (both are
  downstream of the same gate). `-o` / `-p:PackageOutputPath` only redirects output; it
  cannot re-enable a non-packable project.

- **D-05: Add a solution-pack GUARD to CI, and land it RED-FIRST.** A step in the
  **`net48-smoke`** job runs `dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard`
  and asserts **exactly one `.nupkg` AND that it matches `DbfTools.*.nupkg`**.

  **Why RED-first:** today `dotnet pack DbfTools.sln` produces **THREE** `.nupkg` files —
  the library plus both console Exe apps, which are packable by default. Land the guard
  step BEFORE the `Directory.Build.props`/`IsPackable` change so it goes RED on three real
  packages, then GREEN after. This is the Phase 4 doctrine verbatim: *"a guard that has
  only ever been green is an untested guard."* Do not land the props file first.

  **Why `net48-smoke` and not `test`:** the `test` job builds only `DbfTools.CI.slnf`
  (library + tests — the console apps are not even in it). A full-solution pack on ubuntu
  would drag in the net48 test leg and the win-x64 Exe apps, introducing restore/build
  fragility unrelated to packing. `net48-smoke` already does
  `dotnet restore DbfTools.sln` + `dotnet build DbfTools.sln -c Release`, so a `--no-build`
  pack is seconds of marginal cost on an already-required check.

  **The name assertion is the positive control** — a bare count check passes if someone
  flips the packable flag onto the *wrong* project. Follow the existing `$mustRemain`
  pattern in that same job.

  **Plan-level gotchas:**
  - Pack into a clean dedicated output dir (`-o artifacts/packguard`) so a stale
    `bin/Release/*.nupkg` cannot inflate the count.
  - `--no-build` requires the same `-c Release` as the preceding build step. Keep in lockstep.
  - Phase 6 must use `SymbolPackageFormat=snupkg`. A `symbols.nupkg` would break this
    count guard. (`DbfTools.csproj` already sets `snupkg` — preserve it.)

- **D-06: Phase 6's release workflow packs by EXPLICIT PROJECT PATH, never the solution.**
  This is **not** redundant with a correct `IsPackable`. Packing by explicit path is
  *containment* (a flag mistake can never leak a console app to GitHub Packages); the
  solution-pack guard is *detection* (it is the only thing that can see the flag mistake
  at all). They fail differently. Assert both. Phase 5 owns the guard; Phase 6 owns the
  explicit-path pack.

### Console tool TFMs (TOOLS-01)

- **D-07: Converge BOTH console tools on `net10.0`.** `Dbf2ClassGenerator` moves
  `net8.0` → `net10.0`; `DbfToCsv` is already `net10.0` and stays.

  **Why — the support calendar decides this:** **.NET 8 reaches End of Support on
  2026-11-10** — roughly four months from this phase. **.NET 10 is the current LTS,
  supported through November 2028.** "Current" in TOOLS-01 therefore resolves to net10.0.
  Converging on net8.0 would mean converging on a TFM that dies inside this milestone's
  own lifetime — churn now plus churn again in Q4.

- **D-08: Accept the forced ripple into the test project.** A `net8.0` project **cannot**
  `ProjectReference` a `net10.0` project (fails `NU1201`). `DbfToolsTests` holds a net8.0-
  conditioned `ProjectReference` to `Dbf2ClassGenerator` for `GeneratorRoundTripTests`.
  So D-07 *forces* the test project's modern leg to net10.0. This is a known, accepted,
  mechanical cost — not a surprise to be re-litigated at plan time.

  **Exact ripple (all four files must move together or CI breaks):**
  - `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` — `<TargetFramework>` net8.0 → net10.0
  - `DbfToolsTests/DbfToolsTests.csproj` — `<TargetFrameworks>net8.0;net48</TargetFrameworks>`
    → `net10.0;net48`, **and all three** `Condition="'$(TargetFramework)'=='net8.0'"`
    occurrences → `'net10.0'` (the `coverlet.collector` reference, the `Dbf2ClassGenerator`
    ProjectReference, and the `GeneratorRoundTripTests.cs` `Compile Remove`)
  - `.github/workflows/ci.yml` — `test` job: `-f net8.0` → `-f net10.0`;
    `net8.trx` → `net10.trx` (both in the `dotnet test` logger arg AND the TRX path in the
    anti-false-green gate); step names mentioning net8.0
  - `.claude/CLAUDE.md` — the ".NET 8.0 — Dbf2ClassGenerator" and "net48 + net8.0" lines
    are now stale

  **DO NOT change the CI JOB NAMES.** `test` and `net48-smoke` are required status checks
  matched verbatim by `rulesets/master.json`. Renaming a job silently un-gates master.

  **The TRX floor of 70 stays** — the test SET is unchanged, only the TFM it runs on.

- **D-09: Losing the "net8.0 portability canary" is acceptable.** Its job is proving a
  `netstandard2.0` assembly loads and behaves under modern .NET; net10.0 proves that at
  least as well — better, since it is the runtime a modern consumer would actually use.
  The load-bearing portability proof for this milestone's core value is the **net48 leg**,
  and that leg is untouched. Rename the step to "net10.0 portability canary" and move on.
  Verify `coverlet.collector` 10.0.1 ships net10.0 assets (it should — v10 added them).

### Publish profile & trimming (TOOLS-02)

- **D-10: FULL cleanup of `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`, plus a fail-closed MSBuild guard.** — Set `PublishTrimmed=false`, document the reflection hazard in the file, de-machine-pin `PublishDir`, drop the `SelfContained` override, and delete the orphaned `FodyWeavers.xml`.

  **CRITICAL CORRECTION — the trimming is LIVE, not inert.** Publish-profile properties
  are imported *after* the csproj `PropertyGroup` and **win**. The pubxml's
  `<SelfContained>true</SelfContained>` overrides the csproj's `false`, so a profile
  publish today is self-contained **and trimmed**. (And in .NET 8+, `PublishTrimmed=true`
  *implies* `SelfContained` anyway — the SDK does not error, it just makes the app
  self-contained for you.) There is no lucky contradiction saving this. The ONLY thing
  standing between the current state and silent, exception-free data loss is that
  `DbfToCsv` happens to use the non-generic `DataTable` path rather than reflection-based
  `ReadDbf<T>()`. One refactor away.

  **The pubxml changes:**
  - `<PublishTrimmed>false</PublishTrimmed>` — **the requirement (TOOLS-02)**
  - Document the reflection-by-name hazard **in the file** — roadmap criterion #4 requires
    the note to live in `FolderProfile.pubxml` specifically
  - `<PublishDir>` — `D:\Dropbox\VS2022\DbfTools\Publish` → **repo-relative `..\Publish\`**
    (same destination the author already uses, but no longer machine-pinned). A hardcoded
    one-machine absolute path in a committed build input is the SAME DISEASE CLASS as the
    gitignored obfuscated DLL this entire milestone exists to kill.
  - **Drop the `<SelfContained>` override** — let `DbfToCsv.csproj` be the single source of
    truth for RID / SelfContained / PublishSingleFile (it already declares all of them).
  - Delete the inert `DbfToCsv/FodyWeavers.xml` (Costura.Fody's `PackageReference` is long
    gone; only the orphan xml remains).

  **NOT chosen:** deleting the pubxml entirely. It would contradict roadmap criterion #4,
  which requires `PublishTrimmed=false` and the hazard note to live *inside* that file —
  a deleted file can host neither. It would also cost the VS one-click publish flow.

- **D-11 (add-on to D-10): Add a fail-closed MSBuild guard to `DbfToCsv.csproj`.** — A `BanPublishTrimmed` `<Target>` that errors the build whenever `PublishTrimmed` is `true`, proven RED-first:

  ```xml
  <Target Name="BanPublishTrimmed" BeforeTargets="Publish" Condition="'$(PublishTrimmed)' == 'true'">
    <Error Text="PublishTrimmed is incompatible with DbfTools' reflection-by-name property mapping. Trimming silently mis-maps DBF columns instead of failing loudly. See TOOLS-02." />
  </Target>
  ```
  **Why:** *a comment cannot fail a build.* This team's doctrine is guards, not prose. The
  `<Error>` target is fail-closed across all three entry points — pubxml, `dotnet publish`
  CLI, and the VS Publish button — where an XML comment covers none of them. Prove it
  RED-first the same way as D-05: temporarily set `PublishTrimmed=true`, watch publish
  fail, flip it back.

### Tool end-to-end verification (TOOLS-03)

- **D-12: Prove TOOLS-03 with a real EXE smoke step in the `net48-smoke` CI job**, running
  BOTH console tools against the committed synthetic `DbfToolsTests/sample.dbf` and
  asserting real output.

  **Why there:** `net48-smoke` (windows-latest) already builds the FULL solution and
  already has the 10.0.x SDK installed. It is the only viable host and costs zero new
  infrastructure.

  **Why NOT the ubuntu `test` job:** it restores `DbfTools.CI.slnf` — the console apps are
  not even in that solution filter — and both tools declare `RuntimeIdentifier=win-x64` in
  their csproj, so their apphost is a Windows `.exe`. Relaxing the RID just to relocate a
  check that already has a free, correct home is work that buys nothing.

  **Why NOT an in-process MSTest test:** structurally blocked. `DbfToolsTests` targets
  net48 + net10.0(post-D-08); referencing a net10.0 exe from the net48 leg is impossible,
  and pulling `CsvHelper` + `CommandLineParser` into the test project to do it is real cost
  for peripheral tooling.

  **Assertion shape (do NOT byte-compare whole files):** assert row count plus specific
  cell values. Byte-equality on a whole CSV is brittle to formatting churn. **Include a
  positive control** (assert the expected fixture is non-empty and that a known field value
  actually appears) so a typo'd comparison cannot pass vacuously — same pattern as the
  existing `$mustRemain` and TRX-floor gates.

  **Note:** this gives `DbfToCsv` its **first-ever** test coverage. It currently has none.
  `Dbf2ClassGenerator` has partial in-process coverage via `GeneratorRoundTripTests`.

### Phase naming

- **D-13: Rename the phase to "Build Centralization & Console Tool Modernization."**
  Given D-01 (no directory move), the current title argues for work the requirements never
  asked for and that the discussion explicitly rejected.

  **HOW — do not hand-edit ROADMAP.md.** Use `/gsd-phase` to perform the rename so
  ROADMAP.md and STATE.md stay in sync.

  **The phase DIRECTORY slug stays `05-repo-restructure-console-tool-modernization`** —
  it already exists and holds this file. Do not rename the directory; a slug/roadmap
  mismatch breaks gsd-tools path resolution mid-phase. Cosmetic title only.

### Claude's Discretion

- Exact property set hoisted into `Directory.Build.props` (`LangVersion`, `Nullable`,
  `ImplicitUsings`, etc.) — planner's call, but do NOT hoist `TargetFramework(s)`; the four
  projects legitimately differ (netstandard2.0 / net10.0 / net10.0;net48).
- Exact CPM version pinning layout in `Directory.Packages.props`.
- Precise pwsh assertion code for the pack guard and the EXE smoke.
- Whether the `Publish/` output dir needs a `.gitignore` entry (check — it may already be
  covered).

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Phase scope & requirements
- `.planning/ROADMAP.md` § "Phase 5: Repo Restructure & Console Tool Modernization" — the
  five success criteria that define done. **Note criterion #1 is about `dotnet pack` on the
  SOLUTION; criterion #4 requires the hazard note to live IN `FolderProfile.pubxml`.**
- `.planning/REQUIREMENTS.md` — REPO-01..REPO-04 (lines ~64-67), TOOLS-01..TOOLS-03
  (lines ~96-98). TOOLS-02's text is itself the hazard rationale; reuse its wording.
- `.planning/PROJECT.md` § Key Decisions, § Constraints, § Out of Scope — the
  reflection-by-name constraint and the "kill work that buys nothing" posture.
- `.planning/STATE.md` § Known Risks — the `PublishTrimmed` entry explicitly says
  *"Defused in Phase 5."*

### Files this phase modifies (all verified live, 2026-07-14)
- `Directory.Build.props` — **NEW**, repo root (REPO-01, D-02, D-04)
- `Directory.Packages.props` — **NEW**, repo root (REPO-02, D-02)
- `DbfTools/DbfTools.csproj` — add `<IsPackable>true</IsPackable>`; strip inline
  PackageReference versions (there are none today — it has ZERO package deps; keep it that way)
- `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj` — TFM net8.0 → net10.0
- `DbfToCsv/DbfToCsv.csproj` — the `BanPublishTrimmed` `<Error>` target (D-11)
- `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml` — D-10
- `DbfToCsv/FodyWeavers.xml` — **DELETE** (inert orphan)
- `DbfToolsTests/DbfToolsTests.csproj` — TargetFrameworks + 3 TFM conditions (D-08)
- `.github/workflows/ci.yml` — pack guard step + EXE smoke step in `net48-smoke`; `-f`/TRX
  literals in `test` (D-05, D-08, D-12)
- `.claude/CLAUDE.md` — stale TFM facts after D-07/D-08

### CI — read before touching (both jobs are REQUIRED status checks)
- `.github/workflows/ci.yml` — the `test` job's TRX anti-false-green gate (floor 70) and the
  Phase 4 CONS-02 obfuscation guard; the `net48-smoke` job's `$mustRemain` project-path
  array and its TRX gate (floor 65).
- `rulesets/master.json` — required check contexts are the literal job ids `test` and
  `net48-smoke`. **Renaming a job un-gates master.**
- `DbfTools.CI.slnf` — hardcodes `DbfTools\DbfTools.csproj` and
  `DbfToolsTests\DbfToolsTests.csproj`. Console apps are NOT in it (this is why the EXE
  smoke cannot live in the `test` job).

### Prior phase context (patterns to follow)
- `.planning/phases/04-consolidation-de-obfuscation/04-CONTEXT.md` — the red-first guard
  doctrine that D-05 and D-11 replicate.

### ⚠ STALE — do not trust
- `.planning/codebase/*.md` (STRUCTURE.md, ARCHITECTURE.md, STACK.md, …) — all written
  **2026-07-13, before Phase 4**. They still describe `DbfToolsNet/`, `DbfTools` as net8.0,
  and `Options.cs` in the library. **All three are now false.** Read the live `.csproj`
  files instead. (Refreshing these maps is a candidate for a later docs pass — see Deferred.)

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- **`net48-smoke` job's `$mustRemain` assertion** (`.github/workflows/ci.yml`) — the exact
  positive-control pattern D-05's pack-name check and D-12's smoke assertion should copy:
  assert what MUST be present, not merely that the forbidden thing is absent.
- **The TRX anti-false-green gates** (both jobs) — the precedent for "a green check that
  executed nothing is a failure." D-05 and D-12 must not regress below this bar.
- **`DbfToolsTests/sample.dbf`** — the committed synthetic fixture. It is the ONLY `.dbf`
  git will accept (`.gitignore` refuses the whole DBF family with exactly one negation for
  this path). D-12's EXE smoke feeds this file to both tools.
- **`GeneratorRoundTripTests.cs`** — already proves `Dbf2ClassGenerator`'s OUTPUT is readable
  by `DbfReader`, in-process. D-12's smoke complements it at the EXE level; it does not
  replace it.

### Established Patterns
- **Guards must be proven RED before being trusted GREEN** (Phase 4, D-06). Both D-05 and
  D-11 are written to honor this. A guard landed already-green is, by this repo's own
  standard, untested.
- **Comments are not controls.** Phase 4 chose a CI grep over a code comment for the same
  reason D-11 chooses an `<Error>` target over an XML comment.
- **`DbfTools` has ZERO package dependencies** and CLAUDE.md says to keep it that way —
  every dep becomes a transitive dep net48 Crossbow must resolve from the private feed.
  CPM (D-02) must not accidentally introduce one.

### Integration Points
- `Directory.Build.props` / `Directory.Packages.props` sit at the repo ROOT and are picked
  up by all four projects via MSBuild's upward walk. No csproj edit is needed to "wire them
  in" — that is automatic, and is exactly why D-01's flat layout costs nothing.
- The library's `AssemblyVersion`/`FileVersion` are currently hardcoded
  (`1.0.0716.2252`) in `DbfTools.csproj`. **Phase 6 replaces these with tag-driven
  versioning** — Phase 5 should NOT try to solve versioning, but should avoid entrenching
  the hardcoded values further.

</code_context>

<specifics>
## Specific Ideas

- `PublishDir` → **repo-relative `..\Publish\`** (user's explicit choice — keeps the existing
  `Publish/` destination and muscle memory, without the machine-pinned absolute path).
- The pack guard asserts **exactly one nupkg AND the name matches `DbfTools.*.nupkg`** — the
  count alone is insufficient.
- The EXE smoke asserts **row count + specific cell values**, never whole-file byte equality.

</specifics>

<deferred>
## Deferred Ideas

- **Refresh `.planning/codebase/*.md`** — all seven maps are pre-Phase-4 and now factually
  wrong (they describe `DbfToolsNet`, a net8.0 library, and `Options.cs` in the library).
  Not this phase's job. Candidate for `/gsd-map-codebase` or a Phase 7 docs pass.
- **Tag-driven versioning / removing the hardcoded `AssemblyVersion`** — Phase 6 (PKG-*).
- **A `src/` + `tests/` directory move** — explicitly rejected for this milestone (D-01). If
  the repo ever grows a second package, samples, or benchmarks, revisit as a standalone,
  behavior-free `git mv` PR *after* v1.0.0 ships, so the rename diff is reviewable on its own
  and CI guards are stable while it lands.
- **`DbfToCsv` unit tests (in-process)** — D-12 gives it EXE-level smoke coverage only. Real
  unit tests for its CSV-writing logic would need a net10.0 test leg. Not justified now.

</deferred>

---

*Phase: 5-Repo Restructure & Console Tool Modernization*
*Context gathered: 2026-07-14*
