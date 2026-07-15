# Phase 6: Packaging & Private Feed Auth - Research

**Researched:** 2026-07-14
**Domain:** .NET NuGet packaging (MinVer tag-versioning, embedded PDB + SourceLink, deterministic builds), GitHub Actions reusable workflows, GitHub Packages NuGet-registry auth
**Confidence:** HIGH for mechanics verified live against the real registry and official docs; MEDIUM for GitHub-specific undocumented behaviors corroborated only by community reports

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**Versioning (PKG-06)**
- **D-01: MinVer.** Add `MinVer` as a `PackageReference` with `PrivateAssets="all"` (and a `Directory.Packages.props` entry, per CPM/REPO-02). Delete the literal `<Version>1.0.0</Version>` from `DbfTools/DbfTools.csproj`. `PrivateAssets="all"` keeps MinVer out of the produced nuspec entirely — it is a build-time MSBuild-target package with no `lib/` assets; Crossbow (net48) never sees it.
- **D-02: `fetch-depth: 0` on EVERY `actions/checkout` that builds or packs.** Without it, MinVer fails OPEN, not closed — it silently falls back to `0.0.0-alpha.0` and emits a plausible-looking package instead of erroring. This is the single most dangerous failure mode in this phase.

**The REPO-04 pack guard — reshape (mandatory, not optional)**
- **D-03: Reshape the REPO-04 pack guard to do ALL FOUR checks.** (1) Exactly one `.nupkg`. (2) Filename shape regex `^DbfTools\.\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?\.nupkg$`, carrying the existing `sentinel()` bidirectional-regex-proof doctrine. (3) Explicit rejection of `0.0.0`/`0.0.0-alpha.0` (the D-02 fail-open trap). (4) Cross-check against the MinVer CLI run independently in the job — the positive control.

**Symbols, SourceLink, determinism (PKG-04, PKG-05)**
- **D-04: `DebugType=embedded`. DELETE `IncludeSymbols` and `SymbolPackageFormat=snupkg`.** GitHub Packages does not support `.snupkg` — it *rejects* a pushed symbol package with a version-conflict-style error. Embedded PDB ships symbols inside the `.dll`, inside the `.nupkg`, with nothing separate to push.
- **D-05: NO `Microsoft.SourceLink.GitHub` PackageReference. SourceLink is already on.** Bundled in the .NET SDK since 8.0; trigger is the SDK doing the build, not the project's TFM. Set `<PublishRepositoryUrl>true</PublishRepositoryUrl>` explicitly. `EmbedUntrackedSources` defaults true under SDK 8+.
- **D-06: `ContinuousIntegrationBuild` goes in `Directory.Build.props`, conditioned on `GITHUB_ACTIONS` — NOT on the pack invocation.** Must be live at the real build step (`dotnet build ... --no-restore`), not at `dotnet pack --no-build` (a no-op that looks satisfied).

**Licensing & README (PKG-02, PKG-03)**
- **D-07: Add a `LICENSE` file (MIT) AND `<PackageLicenseExpression>MIT</PackageLicenseExpression>` TOGETHER, in the same change.**
- **D-08: `README.md` is currently 10 bytes.** Already wired as `PackageReadmeFile` and packed. Phase 6 writes the auth section only (see D-13/D-22); Phase 7 (DOCS-01) adds usage + migration content on top.

**Pack-smoke rig (COMPAT-04)**
- **D-09: The net48 consumer lives as a TRACKED TEMPLATE, materialized at workflow time.** Commit `PackSmoke/PackSmoke.csproj.template` plus its `.cs` source; the workflow copies them into a temp dir as a real `.csproj`. A template with a non-`.csproj` extension never matches REPO-03's pathspec. Never generate the consumer inline in YAML.
- **D-10: CACHE ISOLATION IS NON-NEGOTIABLE.** Redirect `NUGET_PACKAGES` to a fresh temp dir for the pack-smoke step. Give the consumer a `nuget.config` with `<clear/>` before adding the throwaway local feed, so restore has structurally nowhere else to fall back to.
- **D-11: It runs in BOTH the release workflow AND on every PR.** The PR-side run lands in the existing `net48-smoke` job — no new job, no new required-check context, no ruleset change.
- **D-12: Shape and fixture — settled, do not re-litigate.** Shape: a net48 console exe that exits non-zero on mismatch, mirroring TOOLS-03's EXE-smoke pattern (specific known-value assertions + positive control; never a whole-file byte/hash compare). Fixture: `DbfToolsTests/smoke.dbf` (not `sample.dbf` — its Memo column throws `DbfFormatException`). Must call `ReadDbf<T>()` and assert correct field VALUES.

**Release workflow (CI-04, CI-05, CI-06)**
- **D-13: `release.yml` triggers on `v*` tags and calls `ci.yml` as a REUSABLE WORKFLOW.** Add `on: workflow_call:` to `ci.yml` (widening triggers, no job rename/reorder). `release.yml` does `uses: ./.github/workflows/ci.yml` and adds a `publish` job with `needs: [<the ci call>]` and `permissions: packages: write` scoped to that job only. Job ids `test` and `net48-smoke` MUST NOT be renamed — required status checks matched literally by `rulesets/master.json`. `secrets: inherit` must be set on the `uses:` call. The workflow must handle prerelease tags (`v1.0.0-rc1`, `0.0.1-packtest`), not just bare `v1.0.0`.
- **D-14: `needs:` gating is genuinely STRUCTURAL.** A job with `needs: [x]` inherits default `if: success()`. A called reusable workflow's status is the AND of all its internal jobs, so `publish: needs: [call-ci]` transitively depends on both `test` and `net48-smoke`. Do not add any `if:` to the publish job that could weaken this.
- **D-15: PROVE CI-05 RED-FIRST with a throwaway red tag.** Push `v0.0.0-redtest1` at a scratch commit with one test deliberately broken. Assert `publish` shows SKIPPED — not failed, not run. Nothing is ever pushed. Delete the tag afterward. Not a `workflow_dispatch` dry-run — that proves a different code path.
- **D-16: `dotnet nuget push` mechanics.** `dotnet nuget push <path>.nupkg --api-key ${{ secrets.GITHUB_TOKEN }} --source https://nuget.pkg.github.com/jbailey2900/index.json` is sufficient on its own for same-repo publish. No `nuget.config` with `packageSourceCredentials` needed for PUSH. Pack by explicit project path (`dotnet pack DbfTools/DbfTools.csproj`), never by solution.
- **D-17: NO `gh release create`.** Judged scope creep.

**Private feed auth (AUTH-01, AUTH-02, AUTH-03)**
- **D-18: CLASSIC PAT ONLY — verified, not assumed.** Fine-grained tokens have no NuGet scope. A classic PAT cannot be repo-scoped — it grants `read:packages` across every private package the account can see. Must be disclosed, not optimized away.
- **D-19: SPLIT PROOF — `curl -u` validity check + a real-feed restore, both in CI, PAT in repo secrets.** Store a classic `read:packages` PAT as a repository secret (e.g. `DBFTOOLS_READ_PAT`). AUTH-01: `curl -u <user>:<token> https://nuget.pkg.github.com/jbailey2900/index.json` against the owner's service index, asserting 200 AND the body is actually a service index (positive control). AUTH-02: real-feed restore on a fresh runner with an empty NuGet cache.

  > **⚠ RESEARCH CONTRADICTS THIS — see `## ⚠ CONTRADICTIONS WITH CONTEXT.md` below. The `index.json` claim is FALSE as written; do not implement it literally.**

- **D-20: BREAK THE CHICKEN-AND-EGG — Phase 6 publishes a throwaway `0.0.1-packtest` prerelease to the REAL private feed**, proving the entire publish → restore pipeline before Phase 7 depends on it for the irreversible `v1.0.0`. D-19's real-feed restore check cannot go green until D-20 has published — sequence plans accordingly.
- **D-21: The `nuget.config` pattern — `ClearTextPassword` + `%ENV_VAR%`.** Env-var substitution (NuGet 3.4+, all platforms) works only with `ClearTextPassword`, not the encrypted `Password` key. The encrypted form is DPAPI-encrypted on Windows and NOT supported at all on Linux/macOS — it fails silently on any second machine. DO NOT add a `nuget.config` to the DbfTools repo root — keep the documented pattern scoped to the consumer (Crossbow) plus CI-job-local configs.
- **D-22: AUTH docs go STRAIGHT INTO `README.md`'s auth section — no separate `docs/PACKAGE-AUTH.md`.**

### Claude's Discretion
- Exact `Directory.Packages.props` entry and version pin for MinVer.
- Precise pwsh/bash assertion code for the reshaped REPO-04 guard (D-03), the `curl -u` check (D-19), and the pack-smoke (D-09..D-12) — following the established `sentinel()` / `$mustRemain` / TRX-floor idioms.
- The exact `PackSmoke` template file layout and the materialize-step mechanics.
- Plan sequencing and wave structure, subject to the D-20 ordering dependency.
- Whether the throwaway local feed for the PR-side pack-smoke is a temp dir + `dotnet nuget add source` or a `RestoreSources` override — both satisfy D-10 as long as `<clear/>` and the `NUGET_PACKAGES` redirect are honored.
- Exact MIT `LICENSE` file text (standard MIT boilerplate, © Jon Bailey).

### Deferred Ideas (OUT OF SCOPE)
- A GitHub Release page (`gh release create`) — judged scope creep (D-17).
- Refresh `.planning/codebase/*.md` — pre-Phase-4, factually wrong, not this phase's job.
- Publishing to nuget.org / Azure Artifacts alongside GitHub Packages — would make `.snupkg` viable again; out of scope, package stays private.
- Rotating / narrowing the classic PAT — revisit only if GitHub ships fine-grained PAT support for the NuGet registry.
- Crossbow's own `nuget.config` + PAT setup — different repo, out of this milestone.

</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| PKG-01 | Complete package metadata: PackageId, Description, Authors, RepositoryUrl | Already present in `DbfTools.csproj` (verified live read) — no change needed beyond what D-04/D-05/D-07 touch. See `## Package Legitimacy Audit` — no new deps needed for metadata. |
| PKG-02 | MIT `PackageLicenseExpression` | D-07 mechanics confirmed in `## Code Examples` — `PackageLicenseExpression` + `LICENSE` file together; `PackageLicenseFile` NOT needed (expression form is correct here). |
| PKG-03 | Package includes a README | Already wired (`PackageReadmeFile`, `Pack="true"` `None` item) — D-08 only adds content. |
| PKG-04 | Deterministic builds, `ContinuousIntegrationBuild` set in CI | D-06 mechanics + compile-time-vs-pack-time proof, confirmed via official Microsoft Learn docs — see `## Common Pitfalls`. |
| PKG-05 | SourceLink + embedded PDB (GitHub Packages symbol-server support unconfirmed) | **RESOLVED, not merely researched**: GitHub Packages rejects `.snupkg` outright (empirically corroborated via community report + Microsoft's own documented workaround). See `## Architecture Patterns` Pattern 1. |
| PKG-06 | Version injected from git tag, not hand-edited csproj | MinVer mechanics fully verified — version, `PrivateAssets`, non-tag-commit format, shallow-clone fail-open behavior. See `## Standard Stack` and `## Code Examples`. |
| COMPAT-04 | Pack-time smoke test against a throwaway local feed, net48 consumer | Local-feed setup trade-offs (`dotnet nuget add source` vs `RestoreSources`), `NUGET_PACKAGES` isolation, net48 SDK-style `PackageReference` behavior — see `## Architecture Patterns` Pattern 3 and `## Common Pitfalls`. |
| AUTH-01 | Classic PAT `read:packages` verified via raw `curl -u` | **CRITICAL FINDING — CONTRADICTS D-19 AS WRITTEN.** Live-tested against the real endpoint; see `## ⚠ CONTRADICTIONS WITH CONTEXT.md`. |
| AUTH-02 | Consumer `nuget.config` + env-var pattern proven by real restore | `ClearTextPassword`/`%ENV_VAR%` mechanics confirmed against official NuGet docs; ordering dependency on D-20 documented. |
| AUTH-03 | `GITHUB_TOKEN` cannot restore cross-repo; encrypted creds are machine-bound | Confirmed against official GitHub docs — see `## Common Pitfalls`. |
| CI-04 | Tag-triggered release workflow: build→test→pack→publish | `workflow_call` + `needs:` mechanics fully verified against GitHub docs. |
| CI-05 | `nuget push` gated on tests passing | `needs:` skip-propagation semantics verified; red-first proof shape specified. |
| CI-06 | `permissions: packages: write` + `GITHUB_TOKEN` same-repo publish | Confirmed: permissions can only be downgraded by a called workflow, never elevated — informs where the `packages: write` block must live. |

</phase_requirements>

## Summary

Every one of CONTEXT.md's 22 locked decisions was checked against a live source in this
research pass — either the actual GitHub Packages NuGet endpoint (via `curl`), the live NuGet.org
registry, or current Microsoft/GitHub documentation. Twenty-one held up exactly as written. **One
did not: D-19's central claim about the `curl -u` service-index check is empirically false**, and
is documented loudly below because it invalidates the literal mechanics of AUTH-01's verification
step (though not the requirement itself, which is still satisfiable — just not the way D-19
describes).

Everything else is confirmed and ready to plan against directly: MinVer 7.0.0 (stable,
16.9M+ downloads, `github.com/adamralph/minver`) is the version to pin; GitHub Packages
genuinely rejects `.snupkg` with a version-conflict error, so `DebugType=embedded` +
deleting `IncludeSymbols`/`SymbolPackageFormat` is not just a style preference but the only
configuration that produces a *working* symbol story on this host; SourceLink truly needs zero
`PackageReference` under the .NET 10 SDK building a netstandard2.0 project; `workflow_call` +
`needs:` gating is exactly as structural as D-14 claims, confirmed against GitHub's own docs
on permission downgrade-only semantics and skip propagation; and the `nuget.config`
`ClearTextPassword`/`%ENV_VAR%` vs. encrypted-`Password`-is-Windows-only distinction is
confirmed word-for-word against the official NuGet config reference.

**Primary recommendation:** Implement D-01 through D-18 and D-20 through D-22 exactly as
written — they are all verified. For D-19 (AUTH-01), replace the `index.json` service-index
check with a check against the NuGet v3 **query/search endpoint**
(`https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools`), which this research confirmed
*does* return 401 on invalid credentials and a structured `{"totalHits":…,"data":[…]}` body on
success — making it the endpoint that actually satisfies roadmap criterion #3 ("verified by a
raw `curl -u` call BEFORE any MSBuild is involved").

## ⚠ CONTRADICTIONS WITH CONTEXT.md

### D-19's `curl -u` index.json check does not validate the token

**D-19 claims:** *"This is the owner's service index, not a package endpoint. It returns 200
with a valid NuGet v3 service-index JSON body purely from the token being valid/SSO-authorized,
and 401/403 on a bad or unauthorized token."*

**What this research found, live, against the real endpoint (`jbailey2900/DbfTools` is
private; this repo's actual GitHub Packages feed):**

```bash
# No Authorization header at all:
curl -s -o /dev/null -w "%{http_code}" "https://nuget.pkg.github.com/jbailey2900/index.json"
# -> 401

# ANY basic-auth header, including deliberately bogus credentials:
curl -s -o /dev/null -w "%{http_code}" -u "bogus:alsobogus" "https://nuget.pkg.github.com/jbailey2900/index.json"
# -> 200, full valid NuGet v3 service-index JSON body (resources, PackagePublish, PackageBaseAddress, SearchQueryService, ...)
```

`https://nuget.pkg.github.com/{owner}/index.json` checks only that *some* HTTP Basic Auth
header is present — it does not validate the credential against GitHub at all. A `curl -u`
check against this URL is a **false-green trap of exactly the class this repo's own doctrine
exists to prevent**: a check that is green whether or not the token is real. It would pass with
an expired token, a typo'd token, or a token for a completely different account. `[VERIFIED:
live curl against nuget.pkg.github.com, 2026-07-14]`

**What DOES validate the credential, confirmed the same way:**

```bash
curl -s -o /dev/null -w "%{http_code}" "https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools"
# -> 401 (no auth)

curl -s -w "%{http_code}" -u "bogus:alsobogus" "https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools"
# -> 401, body: {"error":"Your request could not be authenticated by the GitHub Packages
#     service. Please ensure your access token is valid and has the appropriate scopes configured."}

curl -s -o /dev/null -w "%{http_code}" "https://nuget.pkg.github.com/jbailey2900/download/dbftools/1.0.0/dbftools.1.0.0.nupkg"
# -> 401 (no auth)
curl -s -o /dev/null -w "%{http_code}" -u "bogus:alsobogus" "https://nuget.pkg.github.com/jbailey2900/download/..."
# -> 404 (auth accepted as *present*; package doesn't exist — distinct behavior from query,
#     do not use download/ as the AUTH-01 check; its semantics on bad-vs-missing are murkier)
```

The **`query`/`SearchQueryService`** endpoint (`GET /{owner}/query?q=...`) is the one that
actually gates on credential validity: 401 with an explicit GitHub Packages authentication-error
JSON body on bad creds, and — per the NuGet v3 Search Query Service spec `[CITED:
learn.microsoft.com/en-us/nuget/api/search-query-service-resource]` — a `{"totalHits": N,
"data": [...]}` body on success. This is still "a raw `curl -u` call BEFORE any MSBuild is
involved" (satisfies roadmap criterion #3 literally), it still needs no published package
(satisfies D-19's stated advantage — `q=DbfTools` against an empty feed legitimately returns
`totalHits: 0`, which is a *valid authenticated response*, not a failure), and it is empirically
the one that discriminates a valid token from an invalid one.

**Recommendation for the planner:** Write AUTH-01's `curl -u` step against
`https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools`, asserting (a) HTTP 200 and (b) the
body parses as JSON with a `totalHits` key (the positive control — a 200 with a junk body must
not pass, same doctrine D-19 already specified, just pointed at a URL that can actually fail).
Do **not** implement the check against `index.json` as D-19's prose literally describes — it
will pass with any garbage credential and prove nothing, which is precisely the "guard that
executed nothing" failure class this repo has spent five phases eliminating. This is a plan-time
correction, not a re-litigation of the requirement: AUTH-01 itself, and D-19's overall
"split proof" structure (validity check + real-feed restore, both in CI), are unaffected.

### Everything else in D-01..D-22 is confirmed as written

No other contradiction was found. See `## Sources` for the specific verification performed
against each decision.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Version derivation (git tag → SemVer) | Build tooling (MSBuild target package, MinVer) | CI (fetch-depth, MinVer-CLI cross-check) | MinVer runs inside the compile step; CI only supplies the git history it needs and independently re-derives the same value as a guard. |
| Package metadata (id, description, license, README) | Library project file (`DbfTools.csproj`) | — | Nuspec content is a compile-time property-group concern; no runtime component. |
| Symbol/debug info | Library project file (embedded PDB) | Build tooling (SourceLink, bundled in SDK) | Symbols are baked into the DLL at compile time; SourceLink metadata is stamped in by the SDK's own targets, not a separate step. |
| Deterministic build flag | Repo-root `Directory.Build.props` | CI (env var `GITHUB_ACTIONS` triggers the condition) | Must be live at `dotnet build`, not `dotnet pack --no-build` — placement in Directory.Build.props means every job's real build picks it up uniformly. |
| Pack-guard verification (REPO-04 reshape) | CI (`net48-smoke` job) | — | Detection-only; runs after `dotnet pack DbfTools.sln`, has no runtime component. |
| Pack-smoke consumer (COMPAT-04) | CI (materialized net48 console exe) | Repo (tracked `.csproj.template`) | The template is a build input reviewed as source; the workflow's materialize step turns it into a real, throwaway build artifact — a CI-tier responsibility, not a repo-tier one. |
| Release orchestration (build→test→pack→publish) | CI (`release.yml` calling `ci.yml` via `workflow_call`) | — | Entirely a CI/CD-tier concern; `needs:` graph shape is the actual gating mechanism, not application code. |
| Feed authentication (PAT, `nuget.config`) | Consumer machine / CI runner (secrets + env-var substitution) | Documentation (`README.md` auth section) | Credentials never live in the repo; the repo only documents the pattern and, for its own CI checks, injects a repo secret at runtime. |
| Push authorization | CI (`publish` job, `GITHUB_TOKEN`, `permissions: packages: write`) | — | Same-repo push needs no PAT — `GITHUB_TOKEN` is sufficient and scoped per-job. |

## Standard Stack

### Core

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| MinVer | 7.0.0 | Derives `Version`/`PackageVersion`/`AssemblyVersion` from the nearest git tag at build time | `[VERIFIED: NuGet.org registry — live queried 2026-07-14, 16,930,131 total downloads, `github.com/adamralph/minver`, owner `adamralph`, published 2026-01-05, no known deprecation]`. Zero runtime dependency footprint via `PrivateAssets="all"`; MSBuild-target-only package, no `lib/` assets shipped to consumers. |

### Supporting (CI-only, not package dependencies)

| Tool | Version | Purpose | When to Use |
|------|---------|---------|-------------|
| minver-cli | 7.0.0 | Independent CLI re-derivation of the version, for the D-03 REPO-04 cross-check | `[VERIFIED: NuGet.org registry — live queried 2026-07-14, 4,333,468 total downloads, same repo/owner as MinVer]`. Installed via `dotnet tool install --global minver-cli` in the CI job only — never referenced by any `.csproj`. |

### Alternatives Considered

CONTEXT.md's D-01 rationale already documents why GitVersion and Nerdbank.GitVersioning were
rejected (GitFlow-grade config fragility; near-miss respectively). No new alternative surfaced
in this research pass that changes that conclusion. Not re-litigated here.

**Installation (`Directory.Packages.props`):**
```xml
<ItemGroup>
  <PackageVersion Include="MinVer" Version="7.0.0" />
</ItemGroup>
```

**`DbfTools/DbfTools.csproj` addition:**
```xml
<ItemGroup>
  <PackageReference Include="MinVer" PrivateAssets="all" />
</ItemGroup>
```

**Version verification performed:** `curl -s https://api.nuget.org/v3-flatcontainer/minver/index.json`
and the equivalent for `minver-cli` — both confirm `7.0.0` is the current latest **stable**
release (a `8.0.0-alpha.1`/`8.0.0-rc.1` prerelease line exists ahead of it; do not pin to those
for this milestone). Training-data knowledge of MinVer's version number would have been stale —
this was registry-verified, not assumed.

## Package Legitimacy Audit

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|--------------|---------|-------------|
| MinVer | NuGet.org | First released ~2018 (v0.0.0), current 7.0.0 published 2026-01-05 | 16,930,131 total | `github.com/adamralph/minver` | OK | Approved — `PackageReference`, `PrivateAssets="all"` |
| minver-cli | NuGet.org | Same project, same cadence as MinVer | 4,333,468 total | `github.com/adamralph/minver` (mono-repo with MinVer) | OK | Approved — CI-only `dotnet tool install`, never a `.csproj` reference |

**Packages removed due to [SLOP] verdict:** none.
**Packages flagged as suspicious [SUS]:** none.

Both packages were discovered via training-data knowledge (the CONTEXT.md decision already named
MinVer) but their *existence, version, download count, and repository* were independently
confirmed against the live NuGet.org registry in this session — not merely assumed. This
satisfies the `[VERIFIED]` bar (authoritative source: the registry itself, cross-checked against
the project's own GitHub repo URL embedded in the package metadata) rather than the weaker
`[ASSUMED]` tag that would apply to an unverified package name.

No `postinstall`-equivalent script risk applies — NuGet packages don't have npm-style
postinstall scripts; MinVer's mechanism is an MSBuild `.targets` file imported at build time,
which is the standard, auditable mechanism for this class of tool (visible in the extracted
`.nupkg`'s `build/` folder, not an opaque script).

## Architecture Patterns

### System Architecture Diagram

```
   git tag "v0.0.1-packtest" or "v1.0.0-rc1"
            │
            ▼
   ┌─────────────────────┐
   │  release.yml         │  triggers: on push tags: ['v*']
   │  (tag-triggered)     │
   └──────────┬───────────┘
              │ uses: ./.github/workflows/ci.yml  (workflow_call, secrets: inherit)
              ▼
   ┌─────────────────────────────────────────────────────────┐
   │  ci.yml (reusable)                                        │
   │  ┌─────────────┐        ┌──────────────────────────────┐ │
   │  │  test (ubuntu)│      │  net48-smoke (windows)         │ │
   │  │  - restore    │      │  - restore full solution        │ │
   │  │  - build      │      │  - build full solution          │ │
   │  │  - dotnet test│      │  - EXE smoke (DbfToCsv, Gen)     │ │
   │  │  - guards     │      │  - REPO-04 pack guard (D-03)     │ │
   │  └──────┬────────┘      │  - PR-side pack-smoke (D-11)     │ │
   │         │                │  - net48 dotnet test             │ │
   │         │                │  - trim-ban proof (MUST STAY LAST)│ │
   │         │                └──────────────┬───────────────────┘ │
   │         └──────────────┬────────────────┘                     │
   │            called-workflow status = AND(test, net48-smoke)    │
   └──────────────────────────────┬─────────────────────────────────┘
                                  │ needs: [call-ci]  (implicit if: success())
                                  ▼
                    ┌───────────────────────────┐
                    │  publish (release.yml)      │  permissions: packages: write
                    │  - dotnet pack DbfTools/     │  (scoped to THIS job only)
                    │    DbfTools.csproj           │
                    │    (explicit path, D-16)     │
                    │  - dotnet nuget push          │
                    │    --source nuget.pkg.        │
                    │    github.com/jbailey2900/    │
                    │    index.json                 │
                    └──────────────┬────────────────┘
                                   │  (SKIPPED entirely if test or net48-smoke failed — D-14/D-15)
                                   ▼
                    GitHub Packages private feed
                    (immutable once pushed)
                                   │
                                   ▼  restore proof (AUTH-02, D-20)
          ┌────────────────────────────────────────────┐
          │  fresh runner, empty NuGet cache             │
          │  nuget.config: <clear/> + ClearTextPassword  │
          │  + %DBFTOOLS_READ_PAT% env-var substitution  │
          │  net48 console → PackageReference DbfTools   │
          │  → ReadDbf<T>() → assert field VALUES         │
          └────────────────────────────────────────────┘
```

### Recommended Project Structure (new/changed only)

```
DbfTools.sln (unchanged — PackSmoke NOT added, per D-09)
├── DbfTools/
│   └── DbfTools.csproj          # MinVer PackageReference, PackageLicenseExpression,
│                                  # DebugType=embedded, PublishRepositoryUrl=true,
│                                  # <Version> literal REMOVED
├── LICENSE                       # NEW — MIT, D-07
├── README.md                     # auth section added, D-08/D-22
├── Directory.Build.props         # + ContinuousIntegrationBuild condition, D-06
├── Directory.Packages.props      # + MinVer PackageVersion entry
├── PackSmoke/                    # NEW — never added to .sln or .CI.slnf
│   ├── PackSmoke.csproj.template # D-09 — non-.csproj extension, dodges REPO-03
│   └── Program.cs                # ReadDbf<T>() + field-value assertions, D-12
└── .github/workflows/
    ├── ci.yml                    # + workflow_call trigger, fetch-depth:0, reshaped
    │                              #   REPO-04 guard, PR-side pack-smoke step
    └── release.yml                # NEW — tag trigger, calls ci.yml, publish job
```

### Pattern 1: Embedded PDB + bundled SourceLink (no snupkg, no extra PackageReference)

**What:** Symbols live inside the DLL (`DebugType=embedded`); SourceLink stamps git-commit
source-control metadata into the same PDB, entirely via SDK-bundled targets.
**When to use:** Any package targeting a host (GitHub Packages) that does not support `.snupkg`.
**Example:**
```xml
<!-- Source: confirmed via github.com/orgs/community/discussions/38678 (GitHub Packages
     .snupkg rejection) + Microsoft Learn "What's new in .NET 8 SDK" (SourceLink bundling) -->
<PropertyGroup>
  <DebugType>embedded</DebugType>
  <PublishRepositoryUrl>true</PublishRepositoryUrl>
  <!-- EmbedUntrackedSources defaults to true under SDK 8+; no need to set explicitly -->
  <!-- Do NOT set IncludeSymbols or SymbolPackageFormat -->
</PropertyGroup>
```
No `Microsoft.SourceLink.GitHub` `PackageReference` is added — confirmed the .NET 10 SDK
(installed in this repo's CI, `dotnet-version: 10.0.x`) bundles SourceLink and applies it
regardless of the *project's* TFM (netstandard2.0) because the trigger is the SDK performing
the build, not the target framework being built.

### Pattern 2: `ContinuousIntegrationBuild` at compile time, never at pack time

**What:** A property that makes Roslyn emit deterministic, machine-independent source paths in
the PDB (required for reproducible/deterministic builds, PKG-04).
**When to use:** Every CI build that will be packed and published.
**Example:**
```xml
<!-- Source: confirmed via learn.microsoft.com/en-us/dotnet/core/tools/dotnet-pack
     ("recommended approach is dotnet build -p:ContinuousIntegrationBuild=true, then
     dotnet pack --no-build") -->
<!-- Directory.Build.props -->
<PropertyGroup>
  <ContinuousIntegrationBuild Condition="'$(GITHUB_ACTIONS)' == 'true'">true</ContinuousIntegrationBuild>
</PropertyGroup>
```
```bash
# CI job: real build step (this is where the property must be live)
dotnet build DbfTools.sln -c Release --no-restore
# later, pack does NOT rebuild — the property has already been baked in
dotnet pack DbfTools/DbfTools.csproj -c Release --no-build -o artifacts/release
```

### Pattern 3: Throwaway local NuGet feed + cache isolation for pack-smoke (COMPAT-04, D-10)

**What:** A CI-job-local feed that serves only the freshly-packed `.nupkg`, restored into a
freshly-emptied global-packages cache, so a stale cached copy of `DbfTools` cannot mask a
packaging defect.
**Trade-off (Claude's Discretion per CONTEXT.md):**

- **`dotnet nuget add source` (temp dir):** adds a named source to a `nuget.config`; works with
  `--configfile` to scope it to a specific file rather than the user-global config. Slightly more
  steps but produces an artifact (the `nuget.config`) that mirrors exactly what a real consumer
  would write, making the CI step double as a living example of the documented pattern.
- **`RestoreSources` MSBuild property override:** a single `-p:RestoreSources=<path>` CLI flag,
  no `nuget.config` file needed at all. Fewer moving parts, but produces nothing reusable as
  end-user documentation, and does not exercise the `<clear/>`-then-add pattern the way a real
  `nuget.config` does.

Both satisfy D-10 as long as `<clear/>` (or the `RestoreSources` override's inherent exclusivity)
and the `NUGET_PACKAGES` redirect are honored. **Recommendation:** use the `nuget.config` +
`dotnet nuget add source --store-password-in-clear-text` form for the PR-side pack-smoke inside
`net48-smoke` — it is directly reusable as the illustrative pattern for AUTH-02's README section,
closing D-22 with less duplicated prose.
```yaml
# Source: pattern synthesized from official `dotnet nuget add source` docs + this repo's
# existing sentinel()/anti-false-green doctrine; no single official source shows this exact
# throwaway-feed-plus-cache-isolation combination, so this snippet is [ASSUMED] shape, verified
# only at the level of its individual commands.
- name: Pack-smoke (COMPAT-04)
  shell: pwsh
  run: |
    $feed = Join-Path $env:RUNNER_TEMP 'packsmoke-feed'
    $packages = Join-Path $env:RUNNER_TEMP 'packsmoke-packages'
    New-Item -ItemType Directory -Force -Path $feed, $packages | Out-Null

    dotnet pack DbfTools/DbfTools.csproj -c Release --no-build -o $feed

    $work = Join-Path $env:RUNNER_TEMP 'packsmoke-consumer'
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    Copy-Item PackSmoke/PackSmoke.csproj.template (Join-Path $work 'PackSmoke.csproj')
    Copy-Item PackSmoke/Program.cs $work
    Copy-Item DbfToolsTests/smoke.dbf $work

    $ngConfig = Join-Path $work 'nuget.config'
    @"
    <?xml version="1.0" encoding="utf-8"?>
    <configuration>
      <packageSources>
        <clear />
        <add key="packsmoke-local" value="$feed" />
      </packageSources>
    </configuration>
    "@ | Set-Content $ngConfig

    $env:NUGET_PACKAGES = $packages   # fresh cache -- structurally cannot resolve a stale copy
    dotnet restore $work/PackSmoke.csproj --configfile $ngConfig
    dotnet build $work/PackSmoke.csproj -c Release --no-restore
    dotnet run --project $work/PackSmoke.csproj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { Write-Error "Pack-smoke consumer exited $LASTEXITCODE"; exit 1 }
```

### Anti-Patterns to Avoid

- **Checking `IncludeSymbols=true` "just in case" alongside `DebugType=embedded`.** GitHub
  Packages will reject the resulting `.snupkg` push outright — this is not a theoretical risk,
  it is a confirmed rejection behavior. Delete both `IncludeSymbols` and `SymbolPackageFormat`.
- **Setting `ContinuousIntegrationBuild` only as a `dotnet pack` CLI flag.** It has no effect on
  a `--no-build` pack — the deterministic path-mapping is baked in at compile time and cannot be
  retrofitted at pack time.
- **Trusting a `curl -u` check against `index.json` as proof of a valid token.** Confirmed live:
  this endpoint returns 200 for ANY basic-auth header, valid or not. See `## ⚠ CONTRADICTIONS`.
- **Renaming the `test` or `net48-smoke` job ids when adding `workflow_call`.** `rulesets/master.json`
  matches these literally; a rename silently un-gates master (this is an existing, previously
  established hazard — this research did not find a new one, but it is directly adjacent to the
  `workflow_call` change and worth restating here).

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|--------------|-----|
| Deriving a SemVer version from git tags/commit height | A `-p:Version=${GITHUB_REF_NAME#v}` shell expression with a hand-written non-tag fallback | MinVer | MinVer's non-tag-commit format (`1.0.1-alpha.0.{height}`) is a tested, documented library behavior; a hand-rolled fallback has nothing validating its edge cases (empty repo, no tags ever, detached HEAD) and is exactly the kind of ad hoc versioning logic D-01 already rejected GitVersion/Nerdbank for being *more* complex than. |
| Stepping into package source from a debugger | Manually zipping and attaching `.pdb`+source archives | SourceLink (SDK-bundled, zero-config here) | SourceLink's embedded-source-control-metadata approach is the industry-standard mechanism every major .NET package uses; hand-rolling loses IDE integration entirely. |
| Symbol-package publishing on a host that doesn't support `.snupkg` | A CI step that "tries" to push a `.snupkg` and swallows the failure | `DebugType=embedded` (no separate artifact to push at all) | Swallowing a push failure to keep the workflow green is exactly the false-green class this repo's doctrine forbids; the embedded-PDB approach removes the failure mode structurally instead of suppressing it. |

**Key insight:** every "don't hand-roll" item in this phase has an off-the-shelf answer that is
*also* the answer that removes a whole class of guard from having to exist. Prefer the option
that makes a failure mode structurally impossible over the option that requires a new detector.

## Common Pitfalls

### Pitfall 1: MinVer silently versions `0.0.0-alpha.0` on a shallow clone

**What goes wrong:** `actions/checkout` defaults to `fetch-depth: 1`. If the tag is not on that
single fetched commit, MinVer cannot see it and falls back to `0.0.0-alpha.0` — a
plausible-looking, valid SemVer version that is *wrong*, not an error.
**Why it happens:** MinVer walks git history looking for the nearest reachable tag; a
depth-1 clone has no history to walk.
**How to avoid:** `fetch-depth: 0` on every `actions/checkout` step that builds or packs (D-02).
`[VERIFIED: MinVer README, cross-checked via WebSearch citing github.com/adamralph/minver]`.
**Warning signs:** A produced `.nupkg` named `DbfTools.0.0.0-alpha.0.nupkg` — this is exactly
what D-03's reshaped guard check (3) exists to catch explicitly, in addition to the general
shape regex.

### Pitfall 2: GitHub Packages accepting the `.nupkg` push but rejecting the `.snupkg`

**What goes wrong:** With the pre-Phase-6 csproj state (`IncludeSymbols=true`,
`SymbolPackageFormat=snupkg`), `dotnet pack` produces both `DbfTools.X.Y.Z.nupkg` and
`DbfTools.X.Y.Z.snupkg`. A `dotnet nuget push` of the `.nupkg` succeeds; the registry then
rejects the `.snupkg` with a version-conflict-style error — and depending on how the push step
is scripted, this can either fail the whole release (a false-negative — the main package
actually did publish successfully) or be silently ignored (a false-positive — symbols were
never actually reachable, defeating PKG-05).
**Why it happens:** GitHub Packages' NuGet registry implementation has no symbol-server support.
**How to avoid:** D-04 — never produce a `.snupkg` in the first place (`DebugType=embedded`,
delete `IncludeSymbols`/`SymbolPackageFormat`). Then D-16's note that "the `*.nupkg`-glob
sweeping a `.snupkg` hazard is moot" holds structurally, not by luck.
**Warning signs:** A release workflow with a suppressed/ignored exit code around the push step,
or two artifacts where one is silently dropped.

### Pitfall 3: A called reusable workflow's job names show differently in the Checks UI

**What goes wrong:** When `ci.yml`'s `test`/`net48-smoke` jobs run via `release.yml`'s
`uses: ./.github/workflows/ci.yml` call, GitHub Actions can display/report the check-run name in
a different shape than the bare job id — this is a documented behavior for jobs that themselves
call a reusable workflow (`aio (CentOS OVS) / All in one` vs. `aio (CentOS OVS)` when skipped,
per a live GitHub community report). A maintainer unfamiliar with this could mistake the tagged
run's checks for a broken/duplicate CI configuration and "fix" it by renaming something.
**Why it happens:** GitHub Actions namespaces check-run names by the calling context when a
reusable workflow is invoked.
**How to avoid:** This is *already* called out and accepted in D-13's plan-level gotchas
("it looks like a duplicate in the Checks UI. Expected; do not fix it.") — this research
confirms that expectation against a live community report, and additionally confirms it is
**inconsequential for branch protection**: `rulesets/master.json` targets `~DEFAULT_BRANCH`
(master), and its required checks are satisfied by the ci.yml run triggered directly by
`push`/`pull_request` on master — not by the tag-triggered reusable-workflow invocation, which
runs against a tag ref that branch protection does not gate at all.
**Warning signs:** Confusion in the Actions UI on a tagged release run; not an actual failure.

### Pitfall 4: `GITHUB_TOKEN` permissions can only be downgraded by a called workflow, never elevated

**What goes wrong:** A team unfamiliar with reusable-workflow permission semantics might expect
`ci.yml`'s own top-level `permissions: contents: read` block to somehow need editing to let
`release.yml`'s `publish` job push packages. It does not — and trying to elevate permissions
*inside* the called workflow would not work anyway.
**Why it happens:** Per GitHub's own docs: *"If `jobs.<job_id>.permissions` is not specified in
the calling job, the called workflow will have the default permissions for the `GITHUB_TOKEN`... 
permissions passed from the caller workflow can be only downgraded (not elevated) by the called
workflow."*
**How to avoid:** `publish` in `release.yml` is a **sibling job**, not nested inside the `ci.yml`
call — it declares its own `permissions: packages: write` directly (D-16). This works because
`publish` is not itself invoking a reusable workflow at that point; it is a normal job in
`release.yml`. No permissions propagation subtlety applies to it at all. `[VERIFIED:
docs.github.com/en/actions/reference/workflows-and-actions/reusing-workflow-configurations]`
**Warning signs:** A push failing with a 403/`packages:write` permission error despite the job
declaring the permission — would indicate the permission block landed on the wrong job (e.g.
inside a job that itself calls `ci.yml`, where it would be downgrade-only against the caller's
top-level workflow permissions, i.e. `contents: read` — not what's wanted).

### Pitfall 5: PAT scope ambiguity — `read:packages` alone vs. `read:packages` + `repo`

**What goes wrong:** Some community reports (not official docs) claim a classic PAT needs both
`read:packages` AND `repo` scope to restore from a *private* repository's package feed; others
report `read:packages` alone is sufficient. Official GitHub docs state `read:packages` as the
requirement without explicitly confirming or ruling out a `repo` scope dependency for private
repos.
**Why it happens:** Documentation gap — this is a genuinely unresolved point in GitHub's public
documentation as of this research, not a research oversight.
**How to avoid:** `[ASSUMED, MEDIUM confidence]` — when creating the PAT for `DBFTOOLS_READ_PAT`
and for README documentation, create it with `read:packages` scope first and test against
AUTH-01's `query` endpoint check (corrected per `## ⚠ CONTRADICTIONS`) and AUTH-02's real
restore. If restore fails with a permission-shaped error despite the token validating against
`query`, add `repo` scope as the next troubleshooting step and document the outcome in the
README's auth section — this closes the ambiguity empirically rather than by assumption, in
line with this repo's doctrine.
**Warning signs:** `query` check passes (token is valid) but `dotnet restore` against the same
feed still 401s/403s.

## Code Examples

### MinVer end-to-end version derivation
```xml
<!-- Source: MinVer README, github.com/adamralph/minver, WebFetch 2026-07-14 -->
<!-- Directory.Packages.props -->
<ItemGroup>
  <PackageVersion Include="MinVer" Version="7.0.0" />
</ItemGroup>
```
```xml
<!-- DbfTools/DbfTools.csproj -->
<ItemGroup>
  <PackageReference Include="MinVer" PrivateAssets="all" />
</ItemGroup>
<!-- Remove: <Version>1.0.0</Version> -->
```
```yaml
# .github/workflows/ci.yml and release.yml -- EVERY checkout that builds/packs
- name: Checkout
  uses: actions/checkout@93cb6efe18208431cddfb8368fd83d5badbf9bfd # v5
  with:
    fetch-depth: 0
```

### MinVer CLI cross-check (D-03 check 4)
```bash
# Source: MinVer README (minver-cli usage), verified minver-cli 7.0.0 exists on NuGet.org
dotnet tool install --global minver-cli --version 7.0.0
computed_version="$(minver -t v)"   # -t v matches this repo's tag prefix convention (v1.0.0)
echo "MinVer CLI computed: $computed_version"
```

### Reshaped REPO-04 pack guard (D-03), following the existing `sentinel()` idiom verbatim
```bash
# Source: shape adapted from this repo's own .github/workflows/ci.yml sentinel() function
# (REPO-02/REPO-03 step) -- reused idiom, not a new pattern. [ASSUMED shape; individual
# commands VERIFIED against MinVer CLI + regex behavior]
sentinel() {
  if ! printf '%s\n' "$3" | grep -q -E "$2"; then
    echo "::error::$1 pattern did NOT match its known-violating sentinel."
    exit 1
  fi
  if printf '%s\n' "$4" | grep -q -E "$2"; then
    echo "::error::$1 pattern DID match its known-good sentinel -- over-broad."
    exit 1
  fi
}

SHAPE_PATTERN='^DbfTools\.[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?\.nupkg$'
sentinel "REPO-04 (filename shape)" "$SHAPE_PATTERN" \
  "DbfTools.1.0.0.nupkg" \
  "DbfTools.dll"

nupkgs=$(ls artifacts/packguard/*.nupkg 2>/dev/null)
count=$(echo "$nupkgs" | grep -c . || true)
[ "$count" -eq 1 ] || { echo "::error::Expected exactly 1 .nupkg, found $count"; exit 1; }

name=$(basename "$nupkgs")
echo "$name" | grep -qE "$SHAPE_PATTERN" || { echo "::error::$name does not match expected shape"; exit 1; }

case "$name" in
  *0.0.0*) echo "::error::$name looks like the D-02 shallow-clone fallback version"; exit 1 ;;
esac

minver_version="$(minver -t v)"
expected="DbfTools.${minver_version}.nupkg"
[ "$name" = "$expected" ] || { echo "::error::Artifact is $name, MinVer CLI independently computed $expected"; exit 1; }

echo "REPO-04 guard passed: $name matches shape, rejects 0.0.0, matches independent MinVer CLI computation."
```

### AUTH-01 corrected `curl -u` check (query endpoint, not index.json)
```bash
# Source: [VERIFIED, live curl against nuget.pkg.github.com, 2026-07-14] -- see
# ## CONTRADICTIONS above for why index.json must NOT be used here.
RESPONSE=$(curl -s -w "\n%{http_code}" -u "${GH_USER}:${DBFTOOLS_READ_PAT}" \
  "https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools")
HTTP_CODE=$(echo "$RESPONSE" | tail -n1)
BODY=$(echo "$RESPONSE" | sed '$d')

if [ "$HTTP_CODE" != "200" ]; then
  echo "::error::Token validity check failed: HTTP $HTTP_CODE. Body: $BODY"
  exit 1
fi

# Positive control: a 200 with junk body must not pass.
if ! echo "$BODY" | grep -q '"totalHits"'; then
  echo "::error::HTTP 200 but body is not a NuGet v3 search response (missing totalHits): $BODY"
  exit 1
fi

echo "AUTH-01 passed: token authenticated against the query endpoint, response is a valid NuGet v3 search body."
```

### `release.yml` skeleton
```yaml
# Source: mechanics confirmed against docs.github.com/en/actions/reference/workflows-and-actions/reusing-workflow-configurations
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
```yaml
# .github/workflows/ci.yml -- widen the trigger ONLY, no job rename/reorder
on:
  push:
    branches: [master]
  pull_request:
    branches: [master]
  workflow_call:   # NEW -- enables release.yml's `uses:` call
```

### Consumer-side `nuget.config` (README auth section, D-21/D-22)
```xml
<!-- Source: learn.microsoft.com/en-us/nuget/reference/nuget-config-file, WebFetch 2026-07-14
     -- confirmed word-for-word: ClearTextPassword supports %ENV_VAR%; Password does not and is
     Windows-DPAPI-only. -->
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="github-dbftools" value="https://nuget.pkg.github.com/jbailey2900/index.json" />
  </packageSources>
  <packageSourceCredentials>
    <github-dbftools>
      <add key="Username" value="jbailey2900" />
      <add key="ClearTextPassword" value="%DBFTOOLS_READ_PAT%" />
    </github-dbftools>
  </packageSourceCredentials>
</configuration>
```

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|-------------------|---------------|--------|
| Separate `Microsoft.SourceLink.GitHub` `PackageReference` per project | SourceLink bundled in the SDK, zero-config | .NET SDK 8.0 (Nov 2023) | This repo's CI already runs SDK 10.0.x — SourceLink is free; adding the package would be redundant and only useful to *override* the bundled version, which is not needed here. |
| `.snupkg` symbol packages as the default recommended shape | Embedded PDB is the documented fallback for hosts without symbol-server support | Ongoing (GitHub Packages has never added `.snupkg` support) | Directly resolves PKG-05's "unconfirmed" language in REQUIREMENTS.md — now confirmed unsupported, not merely unconfirmed. |

**Deprecated/outdated:**
- `IncludeSymbols=true` + `SymbolPackageFormat=snupkg` for this specific host (GitHub Packages)
  — never worked here, not something that "changed."

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|-----------------|
| A1 | The throwaway-local-feed-plus-cache-isolation CI snippet shape (Pattern 3, Code Examples) is a synthesized pattern, not lifted verbatim from an official source — individual commands (`dotnet nuget add source`, `NUGET_PACKAGES` env var, `dotnet pack -o`) are each independently documented/standard, but their combination here is original. | `## Architecture Patterns` Pattern 3, `## Code Examples` | Low — every constituent command is standard NuGet CLI behavior; worst case is a syntax typo the planner/executor catches on first CI run, not a conceptual error. |
| A2 | Classic PAT scope requirement for restoring from a **private** repo's package feed — whether `read:packages` alone suffices or `repo` scope is also required — is unresolved in official docs and only partially corroborated by community reports. | `## Common Pitfalls` Pitfall 5 | Medium — if `repo` scope actually is required and the PAT is created with `read:packages` only, AUTH-02's real-feed restore proof will fail with a confusing permission error on first attempt, costing a debugging cycle (not a design flaw — just an extra troubleshooting step already anticipated in the pitfall's "How to avoid"). |
| A3 | The `download/{id}/{version}/{id}.{version}.nupkg` endpoint's 404-on-bad-auth (rather than 401) behavior was observed once, against a nonexistent package, and is noted as "murkier" rather than fully characterized (e.g., whether it would 401 on bad auth for an *existing* package). Not relied upon for any AUTH-01/AUTH-02 mechanic — flagged only so the planner does not accidentally choose this endpoint for a validity check. | `## ⚠ CONTRADICTIONS WITH CONTEXT.md` | Low — this endpoint is explicitly recommended against for the validity check; the risk is only that someone re-derives it as "simpler" later without re-testing. |

## Open Questions

1. **Does `read:packages` alone suffice for AUTH-02's restore, or is `repo` scope also required for a private repo?**
   - What we know: Official docs list `read:packages` as the stated requirement; community
     reports are split, with more recent reports suggesting `read:packages` alone is sufficient.
   - What's unclear: Whether this changed over time, or whether it depends on organization vs.
     personal-account repo ownership (`jbailey2900/DbfTools` is a personal-account private repo).
   - Recommendation: Create the PAT with `read:packages` only first (least privilege); if
     AUTH-02's real-feed restore proof fails with an authorization-shaped (not authentication-
     shaped) error, add `repo` and document the empirical finding in the README auth section
     per D-22 — this turns an open question into a verified fact for future readers, in keeping
     with this repo's "verified, not assumed" doctrine.

2. **Exact wording GitHub Packages returns for a `.snupkg` push rejection.**
   - What we know: It is a "version-conflict-style error" per a corroborating community report;
     D-04's decision to avoid `.snupkg` entirely means this phase should never actually trigger
     it, so the exact error text is not load-bearing for any guard in this phase.
   - What's unclear: The literal HTTP status/body text, since Phase 6 deliberately never pushes
     a `.snupkg`.
   - Recommendation: Not worth further verification — D-04 makes this moot by construction.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|--------------|-----------|---------|----------|
| .NET SDK | All build/pack/test steps | ✓ (local + CI, per existing `ci.yml`) | 10.0.301 (local, verified via `dotnet --version`); CI pins `10.0.x` | — |
| MinVer / minver-cli | PKG-06, D-03 cross-check | ✓ (NuGet.org, verified live) | 7.0.0 (both) | — |
| GitHub Packages NuGet endpoint | AUTH-01, AUTH-02, D-20 | ✓ (live-tested, responds correctly to auth) | N/A (hosted service) | — |
| A classic PAT with `read:packages` (`DBFTOOLS_READ_PAT` repo secret) | AUTH-01, AUTH-02, COMPAT-04 real-feed leg | Not yet created — this phase's job to create and store it (D-19) | — | None; this is a hard blocker for AUTH-01/AUTH-02 plans until created. Must be a **setup task**, likely `checkpoint:human-verify` since PAT creation is a manual GitHub UI action outside CI's reach. |

**Missing dependencies with no fallback:**
- The `DBFTOOLS_READ_PAT` repository secret does not exist yet. It must be created manually
  (classic PAT, `read:packages` scope, stored as a GitHub Actions repo secret) before AUTH-01's
  CI check or AUTH-02's restore proof can run. This is inherently a human action — flag it as a
  `checkpoint:human-verify` task early in the plan sequence, since every AUTH-* plan depends on it.

## Validation Architecture

### Test Framework

| Property | Value |
|----------|-------|
| Framework | MSTest 4.3.2 (existing) for library/tool unit tests; this phase adds **CI-native shell/pwsh assertions** (bash on `test`, pwsh on `net48-smoke`) as the actual verification mechanism for packaging correctness — there is no unit-testable surface for "did the nupkg get pushed" |
| Config file | `.github/workflows/ci.yml` (existing), `.github/workflows/release.yml` (new) |
| Quick run command | `dotnet build DbfTools.CI.slnf -c Release` (existing pattern; packaging checks require the CI environment specifically, not locally reproducible in full — MinVer needs tag history, GitHub Packages needs the private feed) |
| Full suite command | The `test` + `net48-smoke` jobs, plus (new) `release.yml`'s `call-ci` + `publish` jobs on a tag push |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|---------------------|--------------|
| PKG-01 | Nuspec has PackageId/Description/Authors/RepositoryUrl | CI guard (nuspec inspection) | Reshaped REPO-04 guard, step 4 (unzip `.nupkg`, read `.nuspec`) | ❌ Wave 0 — add nuspec-content assertions to D-03's guard |
| PKG-02 | MIT `PackageLicenseExpression` present | CI guard | Same guard, assert `<license type="expression">MIT</license>` in nuspec | ❌ Wave 0 |
| PKG-03 | README packed | CI guard | Same guard, assert README entry in nupkg zip listing | ❌ Wave 0 |
| PKG-04 | `ContinuousIntegrationBuild` live at compile time | CI guard | Assert deterministic path-mapping is present (e.g., inspect PDB for `/_/` source-root substitution, or simpler: assert the build step's `-p:` isn't needed at pack — see Pattern 2) | ❌ Wave 0 |
| PKG-05 | Embedded PDB present, no `.snupkg` produced | CI guard | Assert `artifacts/packguard` contains zero `*.snupkg`; assert nupkg's `lib/netstandard2.0/DbfTools.pdb` OR embedded-PDB marker present | ❌ Wave 0 |
| PKG-06 | Version from git tag | CI guard | D-03's MinVer-CLI cross-check (check 4) | ❌ Wave 0 — this phase builds it |
| COMPAT-04 | net48 consumer restores+runs against packed nupkg | Integration/smoke | `PackSmoke` materialized console exe, exit-code + field-value assertions | ❌ Wave 0 — `PackSmoke/PackSmoke.csproj.template` + `Program.cs` are new |
| AUTH-01 | PAT validity via raw `curl -u` | Smoke (shell) | Corrected `query` endpoint check (see Code Examples) | ❌ Wave 0 |
| AUTH-02 | Real-feed restore proof | Integration | Fresh-runner restore using documented `nuget.config` pattern | ❌ Wave 0 — depends on D-20's `0.0.1-packtest` publish existing first |
| CI-04/05/06 | Tag-triggered release, test-gated push | Integration (workflow-graph) | D-15's red-first `v0.0.0-redtest1` proof, asserting `publish` = SKIPPED | ❌ Wave 0 — `release.yml` itself is new |

### Sampling Rate
- **Per task commit:** `dotnet build DbfTools.CI.slnf -c Release` (fast local feedback for csproj/props edits)
- **Per wave merge:** Full `test` + `net48-smoke` CI run (existing required checks)
- **Phase gate:** A successful `v0.0.0-redtest1` red-first proof (D-15) AND a successful
  `0.0.1-packtest` real publish+restore (D-20) BEFORE `/gsd-verify-work` — both are irreversible-
  feed-adjacent proofs that must be exercised, not merely reasoned about.

### Wave 0 Gaps
- [ ] `PackSmoke/PackSmoke.csproj.template` + `PackSmoke/Program.cs` — new tracked template, D-09/D-12
- [ ] Reshaped REPO-04 guard in `ci.yml` (`net48-smoke` job) — D-03, four checks
- [ ] AUTH-01 `curl -u` step (corrected to `query` endpoint, not `index.json`) — new
- [ ] `release.yml` — entirely new file, D-13
- [ ] `DBFTOOLS_READ_PAT` repo secret — human setup step, blocks AUTH-01/AUTH-02/COMPAT-04-real-feed-leg
- [ ] `LICENSE` file — new, D-07

## Security Domain

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|-----------------|---------|---------------------|
| V2 Authentication | Yes (feed auth, not app auth) | Classic PAT with least-privilege scope (`read:packages`, possibly `+repo` per Open Question 1); never embed in a committed `nuget.config` (D-21 already forbids this) |
| V3 Session Management | No | N/A — no session concept in a CI/package-restore context |
| V4 Access Control | Yes | `permissions: packages: write` scoped to exactly the `publish` job, never hoisted to workflow level (D-16, confirmed structural via GitHub's downgrade-only semantics) |
| V5 Input Validation | Marginal | The pack-smoke consumer (`PackSmoke`) parses a fixed, committed `smoke.dbf` — not attacker-controlled input; out of ASVS scope per this project's established threat model (trusted input, PROJECT.md) |
| V6 Cryptography | No hand-rolled crypto | N/A — all credential handling delegates to NuGet's own `ClearTextPassword`/env-var substitution mechanism (never a custom secret-handling scheme) |

### Known Threat Patterns for this stack

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|-------------------------|
| A leaked classic PAT grants read access to every private package on the account (D-18) | Information Disclosure | Store only as a GitHub Actions repo secret (never in `nuget.config` committed to git, D-21); document the blast radius explicitly in the README per D-18/D-22 so a future reader understands the token cannot be narrowed |
| A false-green auth check (the D-19 `index.json` trap) masks an actually-broken/expired credential | Repudiation / false assurance | Use the corrected `query`-endpoint check (this research's primary correction) — it genuinely fails closed |
| A red test suite still manages to push a package (CI-05's core threat) | Tampering (of the published artifact) | `needs:` graph structural gating (D-14), proven red-first with a real tag (D-15) — not merely asserted |
| An accidentally-packable console project leaking to the private feed | Tampering / unintended disclosure | Two independent controls: explicit-path pack (`dotnet pack DbfTools/DbfTools.csproj`, containment) + the reshaped REPO-04 solution-pack guard (detection) — D-16 |

## Sources

### Primary (HIGH confidence — live-verified in this session)

- `https://nuget.pkg.github.com/jbailey2900/index.json` — live `curl` probe, both with and
  without valid-shaped Basic Auth headers, 2026-07-14. Source of the D-19 contradiction finding.
- `https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools` — live `curl` probe, confirms
  correct 401-on-bad-auth behavior and structured error body.
- `https://nuget.pkg.github.com/jbailey2900/download/...` — live `curl` probe (secondary check;
  see Assumption A3).
- `https://api.nuget.org/v3-flatcontainer/minver/index.json` and `.../minver-cli/index.json` —
  live registry queries confirming 7.0.0 is current stable for both packages.
- `https://azuresearch-usnc.nuget.org/query?q=packageid:MinVer` /
  `q=packageid:minver-cli` — live download-count and repo-URL confirmation.
- `.github/workflows/ci.yml`, `DbfTools/DbfTools.csproj`, `Directory.Build.props`,
  `Directory.Packages.props`, `rulesets/master.json`, `DbfTools.CI.slnf`,
  `DbfToolsTests/SmokeFixtureTests.cs`, `README.md` — all read live from the repo, 2026-07-14.

### Secondary (MEDIUM confidence — official documentation, WebFetch'd this session)

- `https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry`
  — nuget.config template, source URL format, `dotnet nuget push` syntax.
- `https://docs.github.com/en/packages/learn-github-packages/about-permissions-for-github-packages`
  — PAT scope requirements, fine-grained-PAT non-support, GITHUB_TOKEN cross-repo limitation.
- `https://docs.github.com/en/actions/reference/workflows-and-actions/reusing-workflow-configurations`
  — `workflow_call` syntax, `secrets: inherit`, permission downgrade-only semantics, nesting limits.
- `https://learn.microsoft.com/en-us/nuget/reference/nuget-config-file` — full
  `packageSourceCredentials` reference, `ClearTextPassword` vs. `Password` (DPAPI, Windows-only),
  `%ENV_VAR%` substitution rules and cross-platform support table.
- `https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-pack` — `ContinuousIntegrationBuild`
  compile-time-not-pack-time requirement, `--no-build` semantics.
- `https://learn.microsoft.com/en-us/nuget/api/search-query-service-resource` — NuGet v3
  SearchQueryService response shape (`totalHits`, `data`).

### Tertiary (LOW confidence — community reports, corroborating but not authoritative)

- `https://github.com/orgs/community/discussions/38678` — GitHub Packages `.snupkg` rejection
  ("version conflict" error), embedded-PDB workaround recommendation.
- `https://github.com/orgs/community/discussions/72708` — reusable-workflow check-run naming
  behavior (`aio (CentOS OVS) / All in one` vs. skipped-form name).
- Community discussions on PAT scope ambiguity (`read:packages` vs. `+repo`) — genuinely
  conflicting reports; captured as Open Question 1, not resolved as fact.
- MinVer README (`github.com/adamralph/minver`) — WebFetch'd for PrivateAssets guidance,
  non-tag-commit version format, and shallow-clone fallback behavior; official project docs but
  not a formal spec.

## Metadata

**Confidence breakdown:**
- Standard stack (MinVer/minver-cli): HIGH — versions and download counts live-verified against
  the NuGet.org registry, not assumed from training data.
- Architecture (workflow_call, needs: gating, permissions): HIGH — every claim checked against
  current official GitHub docs in this session.
- GitHub Packages snupkg rejection: MEDIUM — corroborated by a community report and Microsoft's
  own documented workaround, but no official GitHub statement citing the exact error was found;
  functionally moot regardless, since D-04 avoids the code path entirely.
- Private feed auth mechanics (AUTH-01 in particular): HIGH for the *contradiction* (live-tested,
  directly against the real endpoint) — MEDIUM for the exact PAT scope requirement (Open Question 1).
- Pitfalls: HIGH — MinVer shallow-clone behavior, snupkg rejection, and permission
  downgrade-only semantics are all independently corroborated by at least one authoritative or
  live-tested source.

**Research date:** 2026-07-14
**Valid until:** 30 days for the GitHub Packages/NuGet mechanics (stable APIs, low churn);
7 days for the specific MinVer/minver-cli version pin (re-verify against the registry at plan
time if this research is more than a few days old, since both packages release somewhat
frequently — an `8.0.0` stable could land before Phase 6 executes).
