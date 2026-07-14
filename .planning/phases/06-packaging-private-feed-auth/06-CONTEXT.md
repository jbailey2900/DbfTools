# Phase 6: Packaging & Private Feed Auth - Context

**Gathered:** 2026-07-14
**Status:** Ready for planning

<domain>
## Phase Boundary

Make the artifact Crossbow will actually restore **correct and reachable**: a complete,
MIT-licensed, deterministic, source-linked `.nupkg` whose version comes from a **git tag**
(not a hand-edited csproj), proven installable from the **private** GitHub Packages feed by a
token that actually works, behind a release pipeline that **cannot publish a failing build**.

Requirements: **PKG-01..PKG-06, COMPAT-04, AUTH-01, AUTH-02, AUTH-03, CI-04, CI-05, CI-06.**

**In scope:** package metadata completion (LICENSE + `PackageLicenseExpression`), embedded-PDB
symbols + SourceLink, deterministic CI builds, MinVer tag-driven versioning, the reshaped REPO-04
pack guard, the net48 pack-smoke rig (COMPAT-04), `release.yml` (tag-triggered, reusable-workflow
based), the `curl -u` PAT validity check, a real-feed restore proof, a throwaway `0.0.1-packtest`
prerelease publish, and the README auth section.

**Out of scope:** the bare `v1.0.0` tag itself and the README's usage/migration content
(Phase 7 — CI-07, REL-01, REL-02, DOCS-01, DOCS-02); the Crossbow cutover (different repo, not this
milestone); any library source change; a GitHub Release page (`gh release create` — explicitly
judged scope creep, see D-14).

</domain>

<decisions>
## Implementation Decisions

### Versioning (PKG-06)

- **D-01: MinVer.** Add `MinVer` as a `PackageReference` with `PrivateAssets="all"` (and a
  `Directory.Packages.props` entry, per CPM/REPO-02). Delete the literal
  `<Version>1.0.0</Version>` from `DbfTools/DbfTools.csproj`.

  **Why:** it derives the version from the nearest git tag and — unlike a hand-rolled
  `-p:Version=${GITHUB_REF_NAME#v}` shell expression — it also produces a *deterministic,
  library-backed* version on **non-tag commits** (e.g. `1.0.1-alpha.0.4`). PR/branch builds are
  not on a tag, and the REPO-04 pack guard runs on every PR, so the non-tag case is not a corner
  case here — it is the common case. The alternative required writing that fallback by hand, with
  nothing validating it. Rejected. GitVersion was researched and dropped (GitFlow-grade config,
  most CI-fragile of the three, for a repo with one package and one release branch).
  Nerdbank.GitVersioning was a near-miss — see D-03.

  **The zero-dependency rule survives:** `PrivateAssets="all"` keeps MinVer out of the produced
  nuspec entirely. It is a build-time MSBuild-target package with no `lib/` assets. Crossbow (net48)
  **never sees it** and never has to resolve it from the private feed. Verified in research; state
  this explicitly in the plan so a future reader does not "helpfully" remove it as a dependency
  violation.

- **D-02: `fetch-depth: 0` on EVERY `actions/checkout` that builds or packs.** MinVer needs tag
  history. Without it, MinVer **fails OPEN, not closed** — it silently falls back to
  `0.0.0-alpha.0` and emits a plausible-looking package instead of erroring.

  **This is the single most dangerous failure mode in this phase.** It is the exact silent-wrong-
  answer class this repo has spent five phases killing. D-03's guard is written specifically to
  catch it.

### The REPO-04 pack guard — reshape (mandatory, not optional)

- **D-03: Reshape the REPO-04 pack guard to do ALL THREE checks. "Both" was chosen deliberately.**

  **The collision, stated plainly:** the guard at `.github/workflows/ci.yml` (currently ~lines
  486-514, `net48-smoke` job) XML-parses `<Version>` out of `DbfTools/DbfTools.csproj` and asserts
  the produced artifact is named `DbfTools.<that>.nupkg`. **D-01 deletes that element.** The guard
  as written cannot survive ANY tag-driven versioning scheme — this reshape is a fixed cost of
  doing PKG-06 at all, not a consequence of choosing MinVer specifically. Do not treat it as
  optional cleanup.

  The reshaped guard asserts:
  1. **Exactly one `.nupkg`** in `artifacts/packguard` (the existing count check — keep it).
  2. **Filename shape:** matches `^DbfTools\.\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?\.nupkg$`, carrying the
     existing **regex-sentinel doctrine** — the pattern must be proven to match a known-violating
     sample and to reject a known-good one, in the same step, before the real scan runs. (Follow the
     `sentinel()` function already in the REPO-02/REPO-03 step verbatim.)
  3. **Explicit rejection of `0.0.0`** / the `0.0.0-alpha.0` shallow-clone fallback — this is the
     D-02 fail-open trap, and a bare shape regex would happily accept it.
  4. **Cross-check against the MinVer CLI:** run MinVer independently in the job, compute the
     expected version, and assert the artifact filename equals it exactly. This is the positive
     control — a regex alone can go vacuous; a value computed by a second, independent path cannot.

  **Why all four and not just the regex:** every other guard in this repo carries a positive
  control ( `$mustRemain`, the TRX counter floors, the regex sentinels). A negative-only or
  shape-only check is exactly the shape that silently rots. The cost is a `dotnet tool install` in
  a REQUIRED check and a slower job — accepted.

### Symbols, SourceLink, determinism (PKG-04, PKG-05)

- **D-04: `DebugType=embedded`. DELETE `IncludeSymbols` and `SymbolPackageFormat=snupkg`.**

  **This is a correction of a live defect, not a preference.** Research CONFIRMED what PKG-05's own
  text called "unconfirmed": **GitHub Packages does not support `.snupkg`.** It *rejects* a pushed
  symbol package (version-conflict-style error) rather than accepting or ignoring it. So today's
  csproj state (`DebugType=portable` + `IncludeSymbols=true` + `SymbolPackageFormat=snupkg`) would
  make the release workflow **fail on every run**, or force a step to be deliberately suppressed —
  and in neither case would symbols ever be reachable by anyone. PKG-05 would be unmet.

  Embedded PDB puts the symbols **inside the `.dll`**, so they ship with the `.nupkg` automatically:
  nothing separate to push, nothing for GitHub Packages to reject, and one fewer failure mode in the
  release pipeline. SourceLink stepping works identically with embedded PDBs — only the artifact
  shape changes. This is Microsoft's own documented workaround for hosts without snupkg support, and
  it is what PKG-05's requirement text already preferred.

  **Note for the planner:** Phase 5's `05-CONTEXT.md` D-05 says *"Phase 6 must use
  `SymbolPackageFormat=snupkg`. A `symbols.nupkg` would break this count guard."* That instruction is
  **superseded** — it was written before GitHub Packages' snupkg behavior was confirmed. Its
  underlying *concern* (a second package file inflating the REPO-04 count) is satisfied even better
  by D-04, which produces no second file at all.

- **D-05: NO `Microsoft.SourceLink.GitHub` PackageReference. SourceLink is already on.**
  SourceLink has been bundled in the .NET SDK since **8.0**, and the trigger is the **SDK doing the
  build, not the project's TFM** — so `DbfTools` (netstandard2.0) built by the .NET 10 SDK gets it
  for free. Adding the package would only be needed to *override* the bundled version. Do not add it;
  `DbfTools` keeps zero dependencies. Set `<PublishRepositoryUrl>true</PublishRepositoryUrl>`
  explicitly (one line) so the nuspec `<repository>` metadata is populated —
  `RepositoryUrl`/`RepositoryType` are already in the csproj. `EmbedUntrackedSources` defaults true
  under SDK 8+.

- **D-06: `ContinuousIntegrationBuild` goes in `Directory.Build.props`, conditioned on
  `GITHUB_ACTIONS` — NOT on the pack invocation.**

  ```xml
  <ContinuousIntegrationBuild Condition="'$(GITHUB_ACTIONS)' == 'true'">true</ContinuousIntegrationBuild>
  ```

  **Why placement is load-bearing:** the property controls path-mapping **baked in at compile time**.
  The REPO-04 pack guard runs `dotnet pack --no-build` — setting it there recompiles nothing and is a
  **no-op that looks satisfied**. It must be live at the real build step
  (`dotnet build DbfTools.sln -c Release --no-restore`). Putting it in `Directory.Build.props` keyed
  off the standard GHA env var means every job's build picks it up uniformly, local dev builds are
  unaffected, and no workflow YAML has to remember to pass a flag on the correct step.

### Licensing & README (PKG-02, PKG-03)

- **D-07: Add a `LICENSE` file (MIT) AND `<PackageLicenseExpression>MIT</PackageLicenseExpression>`
  TOGETHER, in the same change.** MIT is already decided in PROJECT.md § Key Decisions. The Phase 5
  csproj comment deliberately left the expression unset because *"this repo has no LICENSE file, and
  asserting a license the project does not actually carry would be worse than omitting it."* That
  reasoning is respected by adding both at once — never the expression alone. Mechanical; no
  discussion needed.

- **D-08: `README.md` is currently 10 bytes (`# DbfTools`).** It is already wired as
  `PackageReadmeFile` and packed (Phase 5, WR-06). Phase 6 writes the **auth section** into it
  (see D-13). Phase 7 (DOCS-01) then adds usage + migration content **on top**. Phase 6 does not
  write usage docs.

### Pack-smoke rig (COMPAT-04)

- **D-09: The net48 consumer lives as a TRACKED TEMPLATE, materialized at workflow time.**
  Commit `PackSmoke/PackSmoke.csproj.template` plus its `.cs` source. The workflow copies them into a
  temp dir as a real `.csproj` and builds/runs there.

  **The collision this solves:** the pack-smoke consumer **must** reference DbfTools as a
  `PackageReference` — that is the entire point of COMPAT-04. But **REPO-03 is a REQUIRED check** that
  greps every tracked `*.csproj` and fails on exactly that string. A committed real `.csproj` would
  force a permanent, named exception into a required guard — the same class of hole REPO-03 exists to
  close — plus a *new* guard to assert `PackSmoke` never sneaks into `dotnet sln list`. A template
  with a non-`.csproj` extension **never matches REPO-03's pathspec**, so **zero required guards are
  weakened**, while the consumer source stays reviewable as a normal diff and locally reproducible.

  **Rejected:** generating the consumer inline in a YAML heredoc. It dodges the guards but puts the
  assertions inside YAML — unreviewable as a diff, no compiler feedback until the workflow runs, not
  reproducible locally. Directly against this repo's "every control must be inspectable" doctrine.

  **Plan-level gotchas:**
  - The materialize step is an extra moving part. Assert that the **materialized** file is what
    actually restored and ran — a copy step that silently no-ops must not pass.
  - The template must never be added to `DbfTools.sln` or `DbfTools.CI.slnf`.
  - Guard against extension drift: if someone renames it to `.csproj`, REPO-03 catches it. Good.

- **D-10: CACHE ISOLATION IS NON-NEGOTIABLE — this is where the pack-smoke silently goes green
  while proving nothing.**
  - Redirect `NUGET_PACKAGES` to a **fresh temp dir** for the pack-smoke step (not the shared
    global-packages folder). Do not rely on `dotnet nuget locals all --clear` — that is imperative
    and wipes state other steps may want.
  - Give the consumer a `nuget.config` with `<clear/>` **before** adding the throwaway local feed, so
    restore has **structurally nowhere else to fall back to**. Without this, a stale cached
    `DbfTools` of the same version resolves and the test passes having tested nothing — a false green
    on the one check that exists to catch nuspec / `lib/netstandard2.0` defects.

- **D-11: It runs in BOTH the release workflow AND on every PR.** The roadmap text only places it in
  the release workflow; that was overridden deliberately. Release-only means its **first-ever real
  execution sits right next to the irreversible publish**. The PR-side run costs one pack plus one
  net48 build and catches packaging regressions at review time.

  **The PR-side run lands in the existing `net48-smoke` job** — it is windows-latest, already builds
  the full solution, and already has the net48 targeting pack. No new job, so **no new required-check
  context** and no ruleset change.

- **D-12: Shape and fixture — settled, do not re-litigate.**
  - **Shape:** a **net48 console exe that exits non-zero on mismatch**, mirroring the existing
    TOOLS-03 EXE-smoke pattern in `net48-smoke` (specific known-value assertions + positive control;
    never a whole-file byte/hash compare). **Not** a second MSTest project — that would need its own
    TRX-floor anti-false-green gate for essentially one assertion, and would not dodge REPO-03 anyway
    (an MSTest `.csproj` is just as much a `.csproj`).
  - **Fixture:** `DbfToolsTests/smoke.dbf`. **Not** `sample.dbf` — its `'M'` Memo column makes the
    DataTable path deliberately throw `DbfFormatException(UnsupportedFieldType)`. `smoke.dbf` is the
    memo-free fixture built for exactly this. There is no second candidate.
  - It must call `ReadDbf<T>()` and **assert correct field VALUES** — proving reflection-by-name
    mapping survived packaging, not merely that the assembly loaded.

### Release workflow (CI-04, CI-05, CI-06)

- **D-13: `release.yml` triggers on `v*` tags and calls `ci.yml` as a REUSABLE WORKFLOW.**
  Add `on: workflow_call:` to `ci.yml` (widening its triggers — it does **not** rename or reorder any
  job). `release.yml` then does `uses: ./.github/workflows/ci.yml` and adds a `publish` job with
  `needs: [<the ci call>]` and `permissions: packages: write` **scoped to that job only**.

  **Why reusable and not a duplicated standalone release.yml:** a copy would hand-duplicate the SDK
  pin, the TFM literals, the TRX floors (77 / 71), the obfuscation guard, the CPM guard and the
  trim-ban proof — kept in lockstep by **discipline alone**, with nothing enforcing it. Raise a floor
  in `ci.yml`, forget to mirror it, and **release publishes on a weaker suite than the one gating
  master**, undetected. The reusable workflow makes *"the release tests the same way CI tests"* a
  **build-time fact instead of a copy-paste promise** — the same argument this repo already used to
  choose an MSBuild `<Error>` target over an XML comment.

  **Why not a tag trigger bolted onto `ci.yml`:** it makes every future edit to the one file whose job
  ids are matched **verbatim** by `rulesets/master.json` carry un-gate-master risk. Highest-
  consequence mistake class in this repo. Not worth saving a file.

  **Job ids `test` and `net48-smoke` MUST NOT be renamed.** They are required status checks matched
  literally by the ruleset. Renaming one silently un-gates master.

  **Plan-level gotchas:**
  - `secrets: inherit` (or explicit passthrough) must be set on the `uses:` call, or the publish job
    silently lacks what it needs.
  - The reusable call re-emits `test` / `net48-smoke` check runs on the tagged SHA. Harmless, but it
    looks like a duplicate in the Checks UI. Expected; do not "fix" it.
  - The workflow must handle **prerelease tags** (`v1.0.0-rc1`, `0.0.1-packtest`), not just bare
    `v1.0.0` — Phase 7's dry run and D-16 both depend on it.

- **D-14: `needs:` gating is genuinely STRUCTURAL — CI-05 is satisfiable by graph shape.**
  A job with `needs: [x]` inherits a default `if: success()`. If `x` fails, errors, times out, or is
  cancelled, the dependent job is **skipped** — not run, not merely conditioned. It takes a deliberate
  `if: always()` / `if: success() || failure()` override to defeat it. A called reusable workflow's
  status is the AND of all its internal jobs, so `publish: needs: [call-ci]` transitively depends on
  **both** `test` and `net48-smoke` passing. **Do not add any `if:` to the publish job that could
  weaken this.**

- **D-15: PROVE CI-05 RED-FIRST with a throwaway red tag.** Push `v0.0.0-redtest1` (matching the same
  `v*` glob as the real trigger) at a scratch commit with **one test deliberately broken**. Let the
  real tag-triggered workflow run. Assert in the Actions job graph that `publish` shows **SKIPPED** —
  not failed, not run.

  **Because `publish` never executes, NOTHING is ever pushed** — no botched immutable version is
  burned. Delete the tag afterward (`git push origin :refs/tags/v0.0.0-redtest1`).

  **Why not a `workflow_dispatch` dry-run:** it proves a *different* code path. It never exercises the
  `tags: ['v*']` trigger or the `needs:` graph — the two things CI-05 actually rests on. And
  reasoning-about-the-graph-only is, by this repo's own standard, an untested guard.

- **D-16: `dotnet nuget push` mechanics.**
  `dotnet nuget push <path>.nupkg --api-key ${{ secrets.GITHUB_TOKEN }} --source https://nuget.pkg.github.com/jbailey2900/index.json`
  is **sufficient on its own** for same-repo publish. **No `nuget.config` with
  `<packageSourceCredentials>` is needed for PUSH** — that ceremony is a *restore*-side concern
  (D-18). `permissions: packages: write` on the publish job specifically; do not hoist it to the
  workflow.

  Per D-04 no `.snupkg` is produced at all, so the `*.nupkg`-glob-sweeping-a-snupkg hazard is moot.
  (It was never live anyway — the literal substring `.nupkg` does not appear in `.snupkg`.)
  Pack **by explicit project path** (`dotnet pack DbfTools/DbfTools.csproj`), **never** by solution —
  Phase 5, D-06. This is the *containment* half of REPO-04; the solution-pack guard is the *detection*
  half and must keep packing by solution. Both are required; neither substitutes for the other.

- **D-17: NO `gh release create`.** Judged scope creep. The milestone's definition of done is a
  **restorable + runnable package**, not a GitHub Release page. It is orthogonal to "cannot publish a
  failing build" and can be added later at the real `v1.0.0` cut if wanted.

### Private feed auth (AUTH-01, AUTH-02, AUTH-03)

- **D-18: CLASSIC PAT ONLY — verified, not assumed.** As of 2026, GitHub Packages' NuGet registry
  still accepts **only classic PATs**; fine-grained tokens have **no NuGet scope**. Confirmed against
  GitHub's own docs and an open community discussion tracking the gap.

  **The consequence is load-bearing and must be stated in the docs:** a classic PAT **cannot be
  repo-scoped**. The token grants `read:packages` across **every private package the account can
  see**. There is no way to narrow it. This is not a preference to be optimized — it is a constraint
  to be disclosed.

- **D-19: SPLIT PROOF — `curl -u` validity check + a real-feed restore, both in CI, PAT in repo
  secrets.** Store a classic `read:packages` PAT as a repository secret (e.g. `DBFTOOLS_READ_PAT`).

  1. **AUTH-01 — token validity, needs NO published package:**

     > ### ⚠ CORRECTED 2026-07-14 — the endpoint below was WRONG. Do not revert it.
     >
     > **This decision originally specified `https://nuget.pkg.github.com/jbailey2900/index.json`.
     > Phase 6 research live-tested that endpoint against this repo's real private feed and found
     > it accepts ANY Basic Auth header:**
     >
     > | Request | Result |
     > |---|---|
     > | `index.json`, no auth header | 401 |
     > | `index.json`, `-u bogus:alsobogus` | **200 + a full, valid service-index body** |
     > | `query?q=DbfTools`, `-u bogus:alsobogus` | 401 + GitHub Packages auth-error JSON |
     >
     > `index.json` checks only that *some* auth header is **present** — it never validates the
     > credential. A `curl -u` check against it is green with an expired token, a typo'd token, or a
     > token belonging to a different account: **a guard that executes and proves nothing.** That is
     > the exact false-green class this repo has spent five phases eliminating, so the endpoint was
     > repointed. See `06-RESEARCH.md` § "⚠ CONTRADICTIONS WITH CONTEXT.md" for the raw transcript.
     >
     > **AUTH-01, D-19's split-proof structure, and roadmap criterion #3 are all UNCHANGED.** Only
     > the URL moved.

     `curl -u <user>:<token> "https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools"`

     This is the **owner's `SearchQueryService`** endpoint — the one that actually gates on
     credential validity. It returns **200 with a NuGet v3 search body** (`{"totalHits": N,
     "data": [...]}`) on a valid token, and **401 with a GitHub Packages authentication-error JSON
     body** on a bad or unauthorized one. It still needs **no published package**: `q=DbfTools`
     against an empty feed legitimately returns `totalHits: 0`, which is a *valid authenticated
     response*, not a failure. And it is still *"a raw `curl -u` call BEFORE any MSBuild is
     involved"*, satisfying roadmap criterion #3 literally.

     Assert on the 200 **and** on the body parsing as JSON carrying a `totalHits` key — the positive
     control; a 200 with a junk body must not pass. **Prove it red-first:** the same call with a
     deliberately bogus PAT must return 401, or the check is untested.
  2. **AUTH-02 — real-feed restore** on a fresh runner with an empty NuGet cache, using **only** the
     documented `nuget.config` + env-var pattern.

  **Accepted costs, eyes open:** a standing account-wide credential in repo secrets, and a build that
  goes red the day the PAT expires — for a reason that has nothing to do with the code. Both were
  weighed against this repo's *"a control that is not continuously executed is not a control"*
  doctrine, and the doctrine won.

- **D-20: BREAK THE CHICKEN-AND-EGG — Phase 6 publishes a throwaway `0.0.1-packtest` prerelease to
  the REAL private feed.**

  **The problem:** AUTH-02 requires restoring a package from the private feed. Nothing is published to
  that feed until Phase 7 cuts the tag. You cannot restore from an empty feed.

  **The resolution:** Phase 6's own release workflow publishes `0.0.1-packtest`, which proves the
  **entire publish → restore pipeline end-to-end** *before* Phase 7 ever depends on it for the
  irreversible `v1.0.0`. GitHub Packages versions are immutable, so this burns a junk version number
  permanently — but `0.0.1-packtest` is **not** `1.0.0`, so nothing of value is lost. Phase 7 then
  repeats the identical proof against its `v1.0.0-rc1` dry-run tag.

  **Note the ordering dependency:** D-19's real-feed restore check cannot go green until D-20 has
  published. Sequence the plans accordingly — the restore proof must not be landed as a
  permanently-red required check.

- **D-21: The `nuget.config` pattern — `ClearTextPassword` + `%ENV_VAR%`, and the AUTH-03 hazard is
  sharper than the risk register says.**
  - Env-var substitution in `nuget.config` (NuGet 3.4+, all platforms) works **only with the
    `ClearTextPassword` key**, not the encrypted `Password` key:
    ```xml
    <packageSourceCredentials>
      <github>
        <add key="Username" value="jbailey2900" />
        <add key="ClearTextPassword" value="%DBFTOOLS_READ_PAT%" />
      </github>
    </packageSourceCredentials>
    ```
  - The encrypted form (`dotnet nuget add source` **without** `--store-password-in-clear-text`) is
    **DPAPI-encrypted on Windows and NOT SUPPORTED AT ALL on Linux/macOS**. So it does not merely
    "not work in CI" — **it fails silently on any second machine.** State it that way in the docs.
  - **DO NOT add a `nuget.config` to the DbfTools repo root.** The repo restores fine from nuget.org
    with zero config today; adding one risks reordering source resolution for the repo's own restores.
    Keep the documented pattern scoped to the **consumer** (Crossbow) plus a **CI-job-local** config
    for the D-19 restore proof and the D-10 pack-smoke.

- **D-22: AUTH docs go STRAIGHT INTO `README.md`'s auth section — no separate `docs/PACKAGE-AUTH.md`.**
  Phase 6 writes: PAT creation (classic, `read:packages`, and the D-18 cannot-be-repo-scoped
  disclosure), the `curl -u` verification, the `nuget.config` template with `%ENV_VAR%` /
  `ClearTextPassword`, and the two AUTH-03 hazards (**`GITHUB_TOKEN` cannot restore cross-repo**;
  **machine-encrypted credentials are DPAPI/Windows-only and will not work in CI or on a second
  machine**). Phase 7 (DOCS-01) then adds usage + migration **on top**.

  **Why one file:** a separate doc means two files stating overlapping facts, cross-link maintenance,
  and a reader who has to follow a hop just to install the package. README is also what Phase 6's own
  CI job must stay in sync with.

### Claude's Discretion

- Exact `Directory.Packages.props` entry and version pin for MinVer.
- Precise pwsh/bash assertion code for the reshaped REPO-04 guard (D-03), the `curl -u` check (D-19),
  and the pack-smoke (D-09..D-12) — following the established `sentinel()` / `$mustRemain` /
  TRX-floor idioms.
- The exact `PackSmoke` template file layout and the materialize-step mechanics.
- Plan sequencing and wave structure, subject to the D-20 ordering dependency.
- Whether the throwaway local feed for the PR-side pack-smoke is a temp dir + `dotnet nuget add
  source` or a `RestoreSources` override — both satisfy D-10 as long as `<clear/>` and the
  `NUGET_PACKAGES` redirect are honored.
- Exact MIT `LICENSE` file text (standard MIT boilerplate, © Jon Bailey).

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Phase scope & requirements
- `.planning/ROADMAP.md` § "Phase 6: Packaging & Private Feed Auth" — the **six** success criteria
  that define done. Note criterion #2 (pack-smoke, net48, throwaway local feed), #3 (`curl -u`
  BEFORE MSBuild), #5 (a failing test PREVENTS `nuget push`), #6 (pack by explicit project path,
  never solution — and why BOTH halves of REPO-04 are required).
- `.planning/REQUIREMENTS.md` — PKG-01..PKG-06 (lines ~71-76), COMPAT-04 (line ~52),
  CI-04..CI-06 (lines ~83-85), AUTH-01..AUTH-03 (lines ~90-92).
- `.planning/PROJECT.md` § Constraints (private-package auth; reflection-by-name; zero-dependency),
  § Key Decisions (MIT license; SemVer tag-triggered; "milestone ends at a published, proven
  package"), § Out of Scope.
- `.planning/STATE.md` § Known Risks — the GitHub Packages auth entry (classic PAT only;
  `GITHUB_TOKEN` cannot restore cross-repo; machine-encrypted `nuget.config` passwords do not work
  in CI). **D-18 and D-21 CONFIRM and SHARPEN this — it is not stale.**

### Files this phase modifies (all verified live, 2026-07-14)
- `DbfTools/DbfTools.csproj` — remove `<Version>1.0.0</Version>` (D-01); `DebugType` portable →
  **embedded**, remove `IncludeSymbols` + `SymbolPackageFormat` (D-04); add
  `PackageLicenseExpression` (D-07) and `PublishRepositoryUrl` (D-05); add the MinVer
  `PackageReference` with `PrivateAssets="all"` (D-01).
- `Directory.Packages.props` — MinVer `PackageVersion` entry (CPM is enforced by CI; **never** an
  inline `Version=`).
- `Directory.Build.props` — `ContinuousIntegrationBuild` conditioned on `GITHUB_ACTIONS` (D-06).
- `LICENSE` — **NEW**, MIT (D-07).
- `README.md` — **currently 10 bytes**; Phase 6 adds the auth section (D-08, D-22).
- `.github/workflows/ci.yml` — add `on: workflow_call:` (D-13); **reshape the REPO-04 pack guard**
  (D-03); add `fetch-depth: 0` to checkouts (D-02); add the PR-side pack-smoke step to `net48-smoke`
  (D-11).
- `.github/workflows/release.yml` — **NEW**, tag-triggered, calls `ci.yml`, publish job (D-13..D-17).
- `PackSmoke/PackSmoke.csproj.template` + its `.cs` — **NEW** (D-09).

### CI — read before touching (BOTH job ids are REQUIRED status checks)
- `.github/workflows/ci.yml` — the `test` job (ubuntu; TRX floor **77**; the CONS-02 obfuscation
  guard; the REPO-02/REPO-03 CPM guard with its `sentinel()` bidirectional regex proof) and the
  `net48-smoke` job (windows; the CONS-03 `$mustRemain` assertion; the TOOLS-03 EXE smoke; the
  **REPO-04 pack guard that D-03 must reshape**; the FolderProfile publish; TRX floor **71**; the
  fail-closed trim-ban proof which **MUST STAY LAST** — it destroys `bin/` output).
- `rulesets/master.json` — required check contexts are the literal job ids `test` and `net48-smoke`.
  **Renaming a job silently un-gates master.**
- `DbfTools.CI.slnf` — hardcodes `DbfTools\DbfTools.csproj` and `DbfToolsTests\DbfToolsTests.csproj`.
  `PackSmoke` must NOT be added to it, nor to `DbfTools.sln`.

### Prior phase context (patterns and superseded instructions)
- `.planning/phases/05-repo-restructure-console-tool-modernization/05-CONTEXT.md` —
  **D-06** (release packs by explicit project path — still binding), **D-05** (the pack guard; its
  snupkg instruction is **SUPERSEDED by D-04**), **D-12** (the EXE-smoke assertion shape that D-12
  here mirrors), and the `code_context` note that *"Phase 6 replaces the hardcoded AssemblyVersion
  with tag-driven versioning"* — that is D-01.
- `.planning/phases/04-consolidation-de-obfuscation/04-CONTEXT.md` — the **red-first guard doctrine**
  that D-03 and D-15 both replicate.

### ⚠ STALE — do not trust
- `.planning/codebase/*.md` (STRUCTURE.md, ARCHITECTURE.md, STACK.md, …) — all written **2026-07-13,
  before Phase 4**. They still describe `DbfToolsNet/`, `DbfTools` as net8.0, and `Options.cs` in the
  library. **All false.** Read the live `.csproj` files instead.

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- **The `sentinel()` function** in `ci.yml`'s REPO-02/REPO-03 step — proves a regex matches a
  known-violating sample AND rejects a known-good one, in the same step, before the real scan. D-03's
  reshaped pack guard must reuse this exact idiom.
- **The `$mustRemain` assertion** (`net48-smoke`, CONS-03) — the positive-control pattern: assert what
  MUST be present, not merely that the forbidden thing is absent.
- **The TOOLS-03 EXE smoke step** (`net48-smoke`) — the template for D-12's pack-smoke consumer:
  a real process, specific known-value assertions, a positive control, explicit `$LASTEXITCODE`
  checks (pwsh does NOT fail a step on a non-zero native exit by default), and **never** a whole-file
  byte/hash compare.
- **`DbfToolsTests/smoke.dbf`** — the memo-free synthetic fixture. `DbfToolsTests/SmokeFixtureTests.cs`
  is the tamper-evident source of truth for its exact contents and known cell values (e.g.
  `Anchor Bay Trading`, columns `CUST_NO`/`NAME`/`BALANCE`/`OPENED`/`ACTIVE`, 2 live rows + 1
  delete-flagged). D-12's consumer asserts against these.
- **`.gitignore`** refuses the whole DBF file family with exactly two negations (`sample.dbf`,
  `smoke.dbf`). Do not add a third fixture without understanding that.

### Established Patterns
- **Guards must be proven RED before being trusted GREEN.** D-03 and D-15 both honor this. A guard
  landed already-green is, by this repo's own standard, untested.
- **Comments are not controls.** Phase 5 chose an MSBuild `<Error>` target over an XML comment; D-13
  chooses a reusable workflow over a hand-synced copy, for the identical reason.
- **Anti-false-green everywhere.** Every check carries a positive control. A green check that executed
  nothing is treated as a failure. D-10's cache isolation is this principle applied to restore.
- **`DbfTools` has ZERO package dependencies** and must keep it that way — every dep becomes a
  transitive dep net48 Crossbow must resolve from the private feed. **MinVer's `PrivateAssets="all"`
  keeps this true** (D-01); SourceLink needs no package at all (D-05).

### Integration Points
- `Directory.Build.props` / `Directory.Packages.props` sit at the repo ROOT and are picked up by all
  four projects via MSBuild's upward walk — D-06's `ContinuousIntegrationBuild` needs no csproj edit
  to take effect.
- The `net48-smoke` job is the ONLY Windows job and already builds the full solution with the net48
  targeting pack available — which is why D-11's PR-side pack-smoke lands there and needs **no new
  job and no ruleset change**.
- `release.yml` consuming `ci.yml` via `workflow_call` is the ONLY structural link between the two
  workflows. It widens `ci.yml`'s triggers without renaming or reordering a single job.

</code_context>

<specifics>
## Specific Ideas

- The reshaped REPO-04 guard does **all four** checks (count, filename-shape regex with bidirectional
  sentinel, explicit `0.0.0` rejection, MinVer-CLI cross-check) — "Both" was chosen over either
  single approach, deliberately.
- The CI-05 red-first proof uses a **throwaway `v0.0.0-redtest1` tag** and asserts `publish` is
  **SKIPPED** — nothing is pushed, so no immutable version is burned.
- Phase 6 publishes **`0.0.1-packtest`** to the real feed to break the AUTH-02 chicken-and-egg.
- The pack-smoke consumer asserts **field VALUES** via `ReadDbf<T>()`, not merely that the assembly
  loaded — reflection-by-name mapping is what must be proven to survive packaging.

</specifics>

<deferred>
## Deferred Ideas

- **A GitHub Release page (`gh release create`)** — judged scope creep (D-17). The definition of done
  is a restorable+runnable package, not a Release object. Could be added at the real `v1.0.0` cut.
- **Refresh `.planning/codebase/*.md`** — all seven maps are pre-Phase-4 and factually wrong. Carried
  forward from Phase 5's deferred list, still not this phase's job.
- **Publishing to nuget.org / Azure Artifacts alongside GitHub Packages** — would make `.snupkg`
  symbol packages viable again (D-04's constraint is specific to GitHub Packages). Out of scope: the
  package stays private.
- **Rotating / narrowing the classic PAT** — D-18 establishes that a classic PAT cannot be
  repo-scoped. If GitHub ever ships fine-grained PAT support for the NuGet registry, revisit the
  standing credential in repo secrets.
- **Crossbow's own `nuget.config` + PAT setup** — different repo, explicitly out of this milestone.
  Phase 6 ships the *documented pattern*; Phase 7's DOCS-02 migration notes carry it across.

</deferred>

---

*Phase: 6-Packaging & Private Feed Auth*
*Context gathered: 2026-07-14*
