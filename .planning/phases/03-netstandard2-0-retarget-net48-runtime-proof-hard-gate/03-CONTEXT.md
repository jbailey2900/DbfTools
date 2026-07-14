# Phase 3: netstandard2.0 Retarget + net48 Runtime Proof (HARD GATE) - Context

**Gathered:** 2026-07-14
**Status:** Ready for planning

<domain>
## Phase Boundary

Retarget `DbfTools` to `netstandard2.0`, prove a **.NET Framework 4.8 CLR actually LOADS and
EXECUTES** it (not merely compiles against it), and stand up the repo's **first CI workflow** with
that proof as a blocking gate. This phase is the precondition for Phase 4 deleting the `DbfToolsNet`
fallback.

Requirements: **COMPAT-01, COMPAT-02, COMPAT-03, COMPAT-05, CI-01, CI-02, CI-03** (7 requirements).

**Locked upstream — do NOT re-litigate:**
- **netstandard2.0 ONLY.** Multi-targeting `net8.0` alongside is explicitly Out of Scope (PROJECT.md).
- **`<LangVersion>12.0</LangVersion>` is already pinned** in `DbfTools.csproj` — Phase 2 (D-18) did
  that *specifically* so this retarget is a TFM change and nothing else (netstandard2.0's C# 7.3
  default rejects nullable reference types).
- **"Compiling is not proof"** (PROJECT.md Key Decisions) — this phase's entire thesis.
- **Minimal public surface + minimal friend list** (Phase 2 D-12). `DbfHeader`, `FieldDescriptor`,
  and `DbfFieldReader` are `internal`; `InternalsVisibleTo` grants exist for exactly `DbfToolsTests`
  and `Dbf2ClassGenerator`. **The friend list is part of the public surface — adding a grant is a
  real cost, not a free move.**

**Not in scope:** deleting `DbfToolsNet` or the `.nrproj` files (Phase 4 — gated on this phase).
Repo restructure, `Directory.Build.props`/`Directory.Packages.props`, TFM alignment of the console
tools, `PublishTrimmed=false` (Phase 5). Packaging, `.nupkg` metadata, GitHub Packages auth, the
release workflow (Phase 6). Tagging v1.0.0 (Phase 7).

</domain>

<decisions>
## Implementation Decisions

### net48 test project shape (COMPAT-02, COMPAT-05)

- **D-01 — MULTI-TARGET the existing `DbfToolsTests` to `<TargetFrameworks>net8.0;net48</TargetFrameworks>`.**
  Do NOT create a second test project.

  **Why this and not a separate project:** the assembly name stays `DbfToolsTests`, so the existing
  `[assembly: InternalsVisibleTo("DbfToolsTests")]` in `DbfTools/AssemblyInfo.cs` **carries over
  unchanged**. `DbfFileBuilder` calls `Marshal.SizeOf(typeof(DbfHeader))` and `DbfHeader` is
  `internal` — so ANY new test assembly would require a NEW permanent friend grant, billed directly
  against Phase 2's D-12 ("the surface is only minimal if the friend list is minimal too"). This
  option costs **zero** additional public surface. Every alternative costs a grant or costs coverage.

  All ~38 non-generator tests — including the full `DataTableReaderTests` path that success criterion
  #3 names — then execute the **byte-identical Phase 1 fixtures under the desktop CLR** from one set
  of sources. That is precisely what criterion #2 asks for ("running the Phase 1 synthetic fixtures
  under the .NET Framework CLR and asserting the same field values").

  - **Rejected: a separate net48 project linking shared sources** (`<Compile Include="..\DbfToolsTests\**\*.cs">`).
    Needs a new friend grant, and the link glob silently pulls `obj/**/*.AssemblyInfo.cs` → duplicate
    attribute build errors, plus a duplicated `GlobalUsings.cs`.
  - **Rejected: a hand-written net48 smoke subset.** It only dodges the friend grant by abandoning
    `DbfFileBuilder` — which means duplicating the Phase 1 byte oracle, the one artifact Phase 1
    proved correct against an independent hand-authored golden. If it *uses* the builder it pays the
    grant anyway, for less coverage. Assertions would drift from the net8.0 suite.
  - **Rejected: a net48 console app with a nonzero exit code.** This existed purely as a hedge
    against "MSTest 4.x dropped .NET Framework" — **which research disproved** (see D-02). With that
    premise gone it is strictly worse than D-01: no discovery, no TRX, no category filters, a
    hand-rolled assert harness that rots.

- **D-02 — ⚠️ FOUR mechanical blockers must be handled, or the net48 leg will not restore or compile.**
  All four were found by inspecting the restored package cache and the actual sources — **not
  assumed.** A planner that misses any one of these produces a plan that fails on first run.

  | # | Blocker | Fix |
  |---|---|---|
  | a | **`coverlet.collector` 10.0.1 ships `build/{net8.0,net9.0,net10.0}` — NO `net462`, NO `netstandard2.0`.** It will **hard-fail net48 RESTORE** (NU1202), not just the build. | Condition the `PackageReference` to `'$(TargetFramework)'=='net8.0'`. (Coverlet 6.0.4 still ships `build/netstandard2.0` if a shared version is ever wanted.) |
  | b | **`LangVersion` defaults to 7.3 for .NET Framework TFMs.** `DbfToolsTests/GlobalUsings.cs` uses `global using`, which is C# 10+. | Set `<LangVersion>12.0</LangVersion>` in `DbfToolsTests.csproj` (the library already pins it). |
  | c | **`init` accessors need `System.Runtime.CompilerServices.IsExternalInit`, which net48's BCL does not have.** `DbfToolsTests/Fixtures/DbfFileBuilder.cs` (~lines 24-27) uses `{ get; init; }` on the private nested `FieldSpec`. | Either a ~5-line internal `IsExternalInit` shim, or simply change those four to `set` — `FieldSpec` is private-nested, so this has **zero API impact**. Prefer the `set` change; it is smaller. |
  | d | **`Dbf2ClassGenerator` targets net8.0 and CANNOT be referenced from a net48 leg.** `DbfToolsTests` has a `ProjectReference` to it, consumed by `GeneratorRoundTripTests.cs`. | TFM-condition the `ProjectReference` **and** `<Compile Remove="GeneratorRoundTripTests.cs" Condition="'$(TargetFramework)'!='net8.0'" />`. Both are required — the reference condition alone leaves the test file failing to compile. |

  Also verify: `sample.dbf`'s `CopyToOutputDirectory` resolves per-TFM (output paths become
  `bin/<cfg>/net8.0/` and `bin/<cfg>/net48/`).

- **D-03 — The MSTest stack needs NO version changes. Verified against the restored package cache:**

  | Package (pinned) | Assets shipped | net48 |
  |---|---|---|
  | `MSTest.TestFramework` 4.3.2 | `lib/{net462, net8.0, net9.0, netstandard2.0, uap10.0}` | ✅ via `net462` |
  | `MSTest.TestAdapter` 4.3.2 | `build/{net462, net8.0, net9.0, uap10.0}` | ✅ |
  | `Microsoft.NET.Test.Sdk` 18.7.0 | `build/{net462, net8.0, netcoreapp2.0, netstandard2.0}` | ✅ |

  **Two widely-believed premises are FALSE and were corrected by research:**
  1. MSTest 4.x did **not** drop .NET Framework — `net462` assets are present and net48 is
     asset-compatible (shown as "computed compatible", which is normal).
  2. MSTest 4.x does **not** default to Microsoft.Testing.Platform *here*. MTP-by-default is a
     property of the **`MSTest.Sdk` project SDK**, which this repo does not use.
     `mstest.testadapter/4.3.2/buildTransitive/net462/MSTest.TestAdapter.targets` sets
     `<EnableMSTestRunner Condition="'$(EnableMSTestRunner)'==''">false</EnableMSTestRunner>`.
     This repo is `Microsoft.NET.Sdk` + `Microsoft.NET.Test.Sdk` = the **classic VSTest path**.

  **This is what makes COMPAT-02 real:** `dotnet test -f net48` on `windows-latest` launches a
  **desktop-CLR `testhost.exe`** — a genuine .NET Framework process loading the netstandard2.0
  library. That IS the runtime proof, not a proxy for it.

### CI topology (CI-01, CI-02, CI-03)

- **D-04 — TWO JOBS WITH DIFFERENT SCOPES, and a committed `.slnf` scoping the Linux job.**

  | Job | Runner | Scope | Role |
  |---|---|---|---|
  | `test` | `ubuntu-latest` | `dotnet build`/`test` a committed **`DbfTools.CI.slnf`** solution filter (library + library tests) | 1×-cost **portability canary** — catches Windows-only API creep in a netstandard2.0 library |
  | `net48-smoke` | `windows-latest` | Full solution + `dotnet test -f net48` | **The real gate.** This is the job Phase 4's deletion depends on. |

  Satisfies CI-02 ("library tests on `ubuntu-latest`") and CI-03 ("net48 smoke test on
  `windows-latest`") **literally — no requirement amendment needed.**

  - **Why a `.slnf` and not explicit `.csproj` paths:** scope becomes a declarative, greppable,
    reviewable repo artifact rather than a shell argument buried in YAML. Phase 6's pack step reuses
    it. Cost: one file to keep in sync with the `.sln`.
  - **Rejected: Windows-only, dropping ubuntu.** Its premise ("only Windows can build all of it") is
    true but buys nothing, because the Windows job in D-04 *already* builds all of it. Its only real
    effect would be deleting the free Linux portability signal and spending a CI-02 amendment to do
    it.
  - **⚠️ The failure mode to design against is a GREEN run that silently skipped the net48 tests.**
    The plan must assert the smoke test **actually ran and executed N tests** — not merely that the
    job exited 0.

- **D-05 — Runner facts, verified against `actions/runner-images`:** Several contradict common
  assumptions; a planner working from memory will get these wrong.
  - **`windows-latest` is now Windows Server 2025 + Visual Studio *2026*** (the label migrated
    between 2026-06-08 and 2026-06-15 — roughly one month ago). It carries
    `Microsoft.Net.Component.4.8.TargetingPack`, `4.8.SDK`, and `Microsoft.Component.MSBuild`. Pin
    `windows-2022` only if the fresh VS2026 image causes trouble.
  - **.NET 10 is GA and PREINSTALLED on both images.** ubuntu-24.04 and windows-2025 both ship SDKs
    `8.0.x`, `9.0.x`, and `10.0.x`. `DbfToCsv` (net10.0) needs **no install step**. Use
    `actions/setup-dotnet` anyway for determinism (multiline `dotnet-version:` with `8.0.x` and
    `10.0.x`), since setup-dotnet can shift `DOTNET_ROOT` and hide preinstalled SDKs.
  - **`setup-dotnet` with `cache: true` WILL FAIL on this repo.** Its docs are explicit: *"If lock
    file does not exist, this action throws error."* It hashes `packages.lock.json`, and this repo
    has none. **Do not enable it.** Restore is seconds (4 packages). If caching is ever wanted, use
    plain `actions/cache` on `~/.nuget/packages` keyed by `hashFiles('**/*.csproj')`. (Committing
    lockfiles is a deferred idea — see `<deferred>`.)
  - **`microsoft/setup-msbuild` is NOT needed.** `dotnet build` handles the legacy `DbfToolsNet`
    csproj (see D-08), and nothing else in this phase requires raw `msbuild.exe`.
  - **Trigger shape:** `on: push: branches: [master]` + `pull_request: branches: [master]`.

### The gate: enforcement (COMPAT-03, CI-03)

- **D-06 — A GitHub RULESET on `master` requiring the `net48-smoke` check:** WITH pull requests
  required. Applied via `gh api` from a committed `rulesets/master.json`.

  **⚠️ Provenance note — an earlier research finding was WRONG and the user caught it.** A researcher
  concluded from GitHub's plan-tier docs that rulesets are unavailable on private repos on the Free
  plan, and inferred this repo was Free. **It never verified the account.** The `gh` CLI token's
  scopes (`gist, read:org, repo, workflow`) omit `user`, so `gh api user` returns `plan: null` —
  the claim was unsupported, not proven. **The user confirmed `jbailey2900` is a GitHub Pro
  account**, so rulesets on private repos ARE available. Do not carry the "Free plan" claim forward.

  **Verified by direct API call (2026-07-14):** repo is private, default branch `master`,
  **`/rulesets` returns `[]`**, and `/branches/master/protection` returns **404 "Branch not
  protected"**. There is nothing to migrate — this phase creates the first one.

- **D-07 — ⚠️ ORDERING TRAP, and it is FORCED. Plan these as separate, ordered steps:**
  1. Land the workflow file.
  2. Let it **run at least once on `master`** — a status check name does **not** appear in GitHub's
     required-checks list until a job with that name has reported at least once.
  3. **Then** apply the ruleset naming that check.

  A plan that tries to apply the ruleset in the same step that creates the workflow **will fail**.

- **D-08 — The ruleset takes effect NOW, not at milestone end. Phases 4–7 move to a branch + PR flow.**

  **Why now:** Phase 4 is the phase that **deletes the fallback** on the strength of a green net48
  run. That is the single riskiest moment in the milestone and the exact scenario the gate was
  designed for. A gate applied after v1.0.0 protects nothing during the window it exists for, and
  would leave COMPAT-03 arguably unmet in the very phase that claims it.

  **⚠️ DELIVERABLE, easy to miss:** `.planning/config.json` currently has
  `git.branching_strategy: "none"` and the author commits **straight to master**. With PRs required,
  that config is now **wrong and will break phases 4–7**. This phase must change it to a
  phase-branch strategy (`phase_branch_template` is already defined:
  `gsd/phase-{phase}-{slug}`). **This is not optional cleanup — it is load-bearing for the rest of
  the milestone.**

  **⚠️ The user has asked for hands-on help configuring the GitHub-side ruleset settings.** Do not
  hand them a docs link. The plan should produce the committed `rulesets/master.json` + the exact
  `gh api` invocation, and walk it through.

  - **Also captured (the argument that did NOT win, so it is not re-fought later):** a ruleset's
    enforcement state lives in **GitHub's settings database, not in the repo** — it cannot be
    diffed, does not survive a fork or migration, and does not come along in a clean checkout. That
    is in genuine tension with the milestone's core value ("builds from a clean checkout on a fresh
    machine, no manual steps"). The decision accepts that tension deliberately: `needs:` alone
    cannot stop a red push to master, and Phase 4 deletes the only fallback. Belt-and-braces was
    judged worth it. **Keep `needs: [test, net48-smoke]` on any downstream job regardless** — it is
    what makes Phase 6's CI-05 ("a red test suite cannot publish") a *structural fact of the YAML*
    rather than a policy.

### The `DbfToolsNet` fallback (roadmap criterion #5)

- **D-09 — Verify `DbfToolsNet` is UNTOUCHED, not that it "still builds."** Assert
  `git diff --exit-code` shows **zero changes under `DbfToolsNet/`** across the phase's commit range,
  and record one local build's output in `VERIFICATION.md` as a courtesy artifact. **Do not wire it
  into CI.**

  **Why the criterion's verb is wrong.** Criterion #5 reads *"still present and still building — it
  has not been touched."* The parenthetical is the real requirement; "building" is a proxy for it.
  And **untouched ⇒ still builds**, so a diff check is *strictly stronger* than a compile check —
  it catches the violation earlier and more precisely. Since Phase 3 modifies zero bytes of
  `DbfToolsNet/`, a CI compile step would be a **tautology whose result is known before the phase
  starts**, and it gets deleted one phase later.

  **Why a green badge on it would be actively misleading.** `DbfToolsNet`'s source is **stale by
  design**: it is the pre-Phase-1 parser, still carrying the `'T'`-field misalignment (Defect A) and
  the unmapped-column cursor desync (Defect B) that Phase 1 fixed, plus none of Phase 2's
  `DbfFormatException`, bounds checks, or culture-invariant parsing. A green CI check would assert
  *"the fallback is healthy"* about a parser **we have proven corrupts data**. That is worse than no
  check.

  **Why it is not really a runnable fallback anyway.** If the retarget fails its net48 proof, the
  author does not compile `DbfToolsNet` and ship it — they `git revert` and keep shipping what
  already works. What already works is the **Feb-2024 hand-obfuscated DLL**, which exists in **three
  byte-identical copies** on disk (md5 `7bc45e99994430fe0fdb45cd450e6941`, 100,352 bytes) at
  `POSabilitiesCytoplasm/DbfToolsNet.dll`, `HouseReport/HouseReport/bin/Release/DbfToolsNet.dll`, and
  `HarborDocks.Labor/HarborDocks.Labor/bin/Release/DbfToolsNet.dll`. **The real escape hatch is git
  history plus already-deployed binaries**, not a fresh build of a stale parser.

  **→ Requires amending ROADMAP.md criterion #5** to: *"`DbfToolsNet` is present and unmodified —
  `git diff` against the phase's base commit shows zero changes under `DbfToolsNet/`. The fallback
  survives this phase intact."*

- **D-10 — Correction to a scouting claim, so the planner does not inherit it:** `dotnet build
  DbfToolsNet/DbfToolsNet.csproj -c Release` **SUCCEEDS** (verified empirically: 0 errors, 1 warning
  — CS0219 unused `value` at `DbfToolsNet/DbfReader.cs:81`). The dotnet CLI only rejects legacy
  projects that hit Framework-only MSBuild *tasks* (`ResolveComReference`, `GenerateBootstrapper`);
  this one is BCL-only and hits none. It has **no `packages.config`, no `PackageReference`, no
  `HintPath`** — four BCL references only (`System`, `System.Core`, `System.Data`, `System.Xml`), so
  it needs **no NuGet restore at all**. This is why the Windows job can build the full solution
  without `setup-msbuild`. (It also means D-09's choice is a *judgment* about signal quality, not a
  cost dodge — building it would have been cheap.)

### Claude's Discretion

- Workflow file name and job names (though the net48 job's name becomes the **ruleset's required
  check name** — pick it once, deliberately, and do not rename it casually afterward; renaming it
  silently un-enforces the gate).
- Whether `DbfFileBuilder.FieldSpec`'s `init` accessors become `set` or get an `IsExternalInit` shim
  (D-02c). Prefer `set` — smaller, zero API impact.
- Exact `.slnf` file name (`DbfTools.CI.slnf` suggested) and which projects it lists.
- How the "the net48 tests actually RAN" assertion is implemented (test-count threshold, TRX
  artifact upload, `--logger` output check).
- Whether `DbfTools.csproj` needs any explicit `System.Data.Common` reference for COMPAT-05, or
  whether `DataTable` resolves from the netstandard2.0 ref pack unaided. **Verify, do not assume** —
  COMPAT-05 exists precisely to prove this.
- `Configuration` (Debug vs Release) used in CI.

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Phase scope and requirements
- `.planning/ROADMAP.md` § "Phase 3: netstandard2.0 Retarget + net48 Runtime Proof (HARD GATE)" —
  the 5 success criteria. **Criterion #5's wording is amended by D-09** (verify untouched, not
  building).
- `.planning/ROADMAP.md` § "Sequencing Rationale" items 2 and 3 — "Compiling is not proof", and the
  HARD GATE that forbids Phase 4 from deleting `DbfToolsNet` until this phase's net48 test is green
  in CI.
- `.planning/REQUIREMENTS.md` — COMPAT-01, COMPAT-02, COMPAT-03, COMPAT-05 (lines 49-53); CI-01,
  CI-02, CI-03 (lines 80-82). **Note the file's own footnote at ~line 221** explaining why
  CI-01/02/03 land in Phase 3 rather than Phase 6: CONS-01 gates the `DbfToolsNet` deletion on
  COMPAT-03 (net48 green **in CI**), so the build+test workflow must exist here.
  **COMPAT-03/CI-03 stay as written** — D-06's ruleset satisfies "required, blocking gate" literally.
- `.planning/PROJECT.md` § "Constraints" (the net48 compatibility constraint that forces
  netstandard2.0; the reflection-by-name mapping hazard) and § "Key Decisions" — especially
  *"'Compiling is not proof' — a net48 test project must EXECUTE against the library"* and
  *"Milestone ends at a published, proven package"*.

### Prior phase context (locked decisions — do NOT re-litigate)
- `.planning/phases/02-api-hardening/02-CONTEXT.md` — **D-12** (minimal public surface;
  `DbfHeader`/`FieldDescriptor`/`DbfFieldReader` are `internal`; **"the friend list is part of the
  public surface"** — this is the decision that makes D-01 the right call). **D-18** (`LangVersion`
  was pinned *anticipating this exact phase*). Its `<code_context>` § "Integration Points" already
  states: *"The parser must stay netstandard2.0-compatible (Phase 3). No `Span<T>`, no modern-only
  BCL surface."* — research confirms the library is clean on this axis today.
- `.planning/phases/01-characterization-test-harness/01-CONTEXT.md` — the `DbfFileBuilder` design
  and the `KnownDefects` category. **Caveat that still applies:** "all tests pass" includes tests
  that assert *buggy* behavior on purpose. Read the category before trusting a green run.

### Code under change
- `DbfTools/DbfTools.csproj` — `<TargetFramework>net8.0</TargetFramework>` → `netstandard2.0`
  (COMPAT-01). `<LangVersion>12.0</LangVersion>` is **already there** — leave it.
- `DbfToolsTests/DbfToolsTests.csproj` — becomes `<TargetFrameworks>net8.0;net48</TargetFrameworks>`
  (D-01). **All four of D-02's blockers live in this file or the files it compiles.**
- `DbfToolsTests/Fixtures/DbfFileBuilder.cs` (~lines 24-27) — the `init` accessors on the private
  nested `FieldSpec` (D-02c).
- `DbfToolsTests/GlobalUsings.cs` — `global using` requires `LangVersion` ≥ 10 on the net48 leg
  (D-02b).
- `DbfToolsTests/GeneratorRoundTripTests.cs` — must be `Compile Remove`d on the net48 leg (D-02d).
- `DbfTools/AssemblyInfo.cs` — **read it, change nothing.** D-01 exists specifically so this file
  does not grow a third grant.
- `.github/workflows/` — **does not exist. This phase creates the repo's first CI.**
- `rulesets/master.json` (new) — the committed ruleset definition (D-06).
- `DbfTools.CI.slnf` (new) — the Linux-job solution filter (D-04).
- `.planning/config.json` — `git.branching_strategy: "none"` → a phase-branch strategy (D-08).
  **Load-bearing for phases 4–7.**

### Files that must NOT change
- `DbfToolsNet/**` — **zero bytes.** D-09 makes this a verified assertion (`git diff --exit-code`),
  not a convention.

### Codebase maps
- `.planning/codebase/STACK.md`, `.planning/codebase/TESTING.md` — TFM inventory and the test
  layout. **Caveat: written before Phase 2**, so the API details are stale; the TFM/structure facts
  still hold.

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- **The Phase 1 fixture suite IS the net48 proof.** ~38 tests across `FieldTypeTests`,
  `DataTableReaderTests`, `DeletedRecordTests`, `EdgeCaseTests`, `DbfFieldReaderTests`,
  `CultureInvarianceTests`, `DbfFormatExceptionTests`, `OffsetSensitivityTests`, `KnownDefectsTests`.
  D-01 runs **all of them** under the desktop CLR for free. Nothing new needs to be written to
  satisfy COMPAT-02 or COMPAT-05 — `DataTableReaderTests` alone covers criterion #3.
- **`DbfFileBuilder`** emits DBF bytes with zero dependency on the parser and is proven byte-identical
  to an independent hand-authored oracle (`KnownGoodBytes.cs`). It is the reason the net48 leg can
  assert **by value** rather than merely "it didn't throw".

### Established Patterns
- The library is **already netstandard2.0-clean**: no `Span<T>`, no `record`, no range/index
  operators anywhere in `DbfTools/`. It uses `Marshal.SizeOf<T>()` / `Marshal.PtrToStructure<T>()`
  generic overloads, both of which **are** in netstandard2.0. The retarget should be a genuinely
  small diff.
- `[StructLayout(LayoutKind.Sequential, Pack = 1)]` is **load-bearing**. The TFM change must not
  perturb struct layout.
- Reflection-by-name column→property mapping. Anything that renames symbols breaks it silently.

### Integration Points
- **`dotnet test -f net48` on `windows-latest` → desktop-CLR `testhost.exe`.** This is the
  integration point that IS the phase's deliverable. It is a real .NET Framework process loading a
  netstandard2.0 assembly — the thing Crossbow will do.
- The `net48-smoke` **job name becomes the ruleset's required check name.** Workflow and repo
  settings are coupled through that string.
- Phase 6 extends this workflow with a tag-triggered release job. The `needs:` graph established
  here is what CI-05 ("a red test suite cannot publish") will hang off.

### Landmines
- ⚠️ **`coverlet.collector` 10.0.1 breaks net48 RESTORE**, not just build (D-02a). Restore failures
  are more confusing than compile failures — this will look like a broken multi-target setup.
- ⚠️ **`setup-dotnet`'s `cache: true` throws** when no lockfile exists (D-05). This repo has none.
- ⚠️ **The ruleset ordering trap** (D-07): the check name must exist before it can be required.
- ⚠️ **A green CI run that skipped the net48 tests** is the phase's worst outcome — it would
  authorize Phase 4 to delete the fallback on a lie. Assert the tests *ran*, not just that the job
  passed.
- ⚠️ **`.planning/config.json`'s `branching_strategy: "none"` becomes wrong the moment the ruleset
  lands** (D-08).

</code_context>

<specifics>
## Specific Ideas

- **The friend list is the tiebreaker, and it is why D-01 is not a close call.** Phase 2 spent real
  effort making the public surface minimal and explicitly priced `InternalsVisibleTo` as *part of
  that surface*. Every alternative to multi-targeting bills a new permanent grant. Multi-targeting
  bills zero. When a downstream option would spend a resource an upstream phase deliberately
  conserved, that is usually the answer.
- **"Compiling is not proof" has a CI corollary: "green is not proof."** The phase's thesis is that a
  successful build says nothing about runtime behavior. The same skepticism must apply to the gate
  itself — a job that exits 0 having discovered zero tests is exactly the failure this phase exists
  to prevent, one level up.
- **Three of the four framings I brought into this discussion were factually wrong** (MSTest dropping
  net48; `dotnet build` being unable to build the legacy csproj; .NET 10 needing installation), and
  a fourth (the GitHub Free plan) was an unverified inference the user caught. **The corrections are
  recorded inline above precisely so the planner inherits the facts, not the folklore.** Verify
  package asset TFMs and runner images against ground truth rather than memory.

</specifics>

<deferred>
## Deferred Ideas

- **Commit NuGet lockfiles** (`RestorePackagesWithLockFile=true` + `packages.lock.json`). Considered
  and set aside this phase. It would unblock `setup-dotnet`'s built-in cache **and** directly serve
  the milestone's core value ("builds from a clean checkout") by pinning transitive versions. Cost:
  lockfile churn on every dependency bump. **Natural home: Phase 5**, alongside
  `Directory.Packages.props` and central version pinning — that is where dependency management is
  already being restructured.
- **Multi-targeting the library `netstandard2.0;net8.0`** — explicitly Out of Scope per PROJECT.md.
  Revisit only if performance demands it.
- **Making the repo public** — raised only as a route to free rulesets, and rejected as a category
  error: it is a security decision requiring a full git-history audit for Aloha POS data, not a CI
  decision. Moot now that Pro is confirmed.
- **Restoring the deleted `DbfToolsNet/bin/Release/DbfToolsNet_Secure/` folder** — user decided to
  leave it. It is gitignored, Phase 4 deletes the project anyway, and three byte-identical copies of
  the Feb-2024 artifact survive on disk (paths recorded in D-09).
- **Inventorying the Feb-2024 obfuscated DLL's locations in PROJECT.md** — offered and declined.
  The paths are recorded in D-09 above if ever needed.

</deferred>

---

*Phase: 3-netstandard2.0 Retarget + net48 Runtime Proof (HARD GATE)*
*Context gathered: 2026-07-14*
