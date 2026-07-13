# Stack Research

**Domain:** Hardening + packaging a legacy .NET DBF-parsing class library for NuGet distribution via GitHub Packages, consumed from .NET Framework 4.8
**Researched:** 2026-07-13
**Confidence:** MEDIUM-HIGH (cross-verified against nuget.org, docs.github.com, learn.microsoft.com, and multiple independent community sources; a few items — GitHub Packages case-sensitivity quirks, net48 credential-provider edge cases — are LOW confidence and flagged)

## Recommended Stack

### Core Technologies

| Technology | Version | Purpose | Why Recommended |
|------------|---------|---------|-----------------|
| `netstandard2.0` (single TFM) | N/A (spec, not a package) | Library target framework | Confirmed by PROJECT.md decision. Serves net48 and modern .NET from one source with zero `#if` forking — this is the whole reason the `DbfTools`/`DbfToolsNet` duplication existed. Do **not** multi-target (`net8.0;netstandard2.0`) — PROJECT.md explicitly defers this; one TFM keeps CI and packaging simple for v1.0.0. |
| SDK-style csproj (`Microsoft.NET.Sdk`) | current VS2022/.NET 8 SDK tooling | Project file format | Both `DbfTools` (already SDK-style) and the deleted `DbfToolsNet` (legacy) confirm the target; SDK-style is required for `netstandard2.0` + modern packaging (`dotnet pack`, `PackageReference`, implicit `Compile` globs). |
| C# `LangVersion` = `latest` (or explicit `10.0`/`11.0`, not left default) | current | Compiler language version | **Critical, not optional.** `netstandard2.0`'s *default* `LangVersion` is **C# 7.3** — `<Nullable>` will hard-fail to compile with `error CS8370: Feature 'nullable reference types' is not available in C# 7.3` unless `LangVersion` is raised. Set explicitly; do not rely on TFM defaults. Confidence: MEDIUM (cross-checked across Microsoft Learn compiler-options docs and multiple StackOverflow/community posts, consistent). |
| `<Nullable>enable</Nullable>` | — | Nullable reference types | Standard on any actively-maintained library in 2025-2026, including netstandard2.0 ones (the BCL annotates its own netstandard2.0-facing surface). Combine with `LangVersion` fix above. The parser's public API surface (properties on generic `T`, `DbfHeader`/`FieldDescriptor` fields) benefits from explicit nullability, especially around the reflection-based mapping where a missing/null property lookup is a real failure mode worth surfacing at compile time. |
| `Deterministic` = `true`, `ContinuousIntegrationBuild` = `true` | — | Reproducible builds | `Deterministic` is on by default for SDK-style projects in modern SDKs but pin it explicitly for clarity. `ContinuousIntegrationBuild` should be set `true` **only when running in CI** — canonical pattern is `<ContinuousIntegrationBuild Condition="'$(GITHUB_ACTIONS)' == 'true'">true</ContinuousIntegrationBuild>` so local dev builds aren't affected (it changes embedded paths to be CI-portable, which matters for SourceLink). Confidence: MEDIUM. |
| `ImplicitUsings` | N/A for netstandard2.0 in practice | — | `ImplicitUsings` works on any SDK-style project regardless of TFM, but its benefit is small on netstandard2.0 because you'll still need explicit `using System.Data;`, `using System.Runtime.InteropServices;`, `using System.Reflection;` for the parser's actual surface. Enable it for hygiene, don't expect it to remove much. Not independently verified beyond general MSBuild docs; treat as LOW-priority cosmetic choice. |

### NuGet Packaging Properties

| Property | Value/Pattern | Purpose | Why |
|---|---|---|---|
| `PackageId` | `DbfTools` | Package identifier | Matches PROJECT.md decision — package id and namespace both `DbfTools`. |
| `Version` | driven by git tag (e.g. `v1.0.0` → `1.0.0`) | SemVer version | Do not hardcode in csproj; pass via `-p:Version=$TAG` (strip leading `v`) from the release workflow so the tag is the single source of truth. |
| `Authors` | `Jon Bailey` (or org) | Metadata | Minimal viable metadata per NuGet docs. |
| `Description` | one paragraph on what the library does | Metadata | Shown on package listing (even for a private feed, GitHub Packages renders it). |
| `RepositoryUrl` | `https://github.com/jbailey2900/DbfTools` + `RepositoryType=git` | Source linkage | Required for SourceLink to resolve, and for the package UI to link back to source. |
| `PackageLicenseExpression` | SPDX id, e.g. `MIT` (pick one — currently undecided) | License declaration | `PackageLicenseExpression` is the modern approach (SPDX string); do **not** use the deprecated `PackageLicenseUrl`. If keeping the repo fully private/proprietary with no OSS license, omit and instead set `PackageRequireLicenseAcceptance=false` with a private-use description — but pick one explicitly rather than leaving it blank. |
| `PackageReadmeFile` | `README.md` | Render README on package page | Requires companion `<ItemGroup><None Include="README.md" Pack="true" PackagePath="\"/></ItemGroup>`. Low effort, meaningfully improves the private feed's usability for future-you. |
| `GeneratePackageOnBuild` | `false` (leave default) | — | Keep pack an explicit CI step (`dotnet pack`), not implicit on every local build — avoids accidental local `.nupkg` noise. |

### SourceLink & Symbols

| Technology | Version | Purpose | Why Recommended |
|------------|---------|---------|-----------------|
| `Microsoft.SourceLink.GitHub` | latest (currently in the 8.x line; pull latest at implementation time — check nuget.org, don't hardcode) | Source-linked debugging | `PackageReference` with `PrivateAssets="All"`. Set `PublishRepositoryUrl=true`, `EmbedUntrackedSources=true`. Lets a consumer (Crossbow, or you six months from now) step into DbfTools source from the debugger without a local checkout. Requires the CI runner to build from an actual `.git` checkout (works fine with `actions/checkout`, which is the default) — building from a directory with no `.git` folder breaks it. Confidence: MEDIUM. |
| `IncludeSymbols=true`, `SymbolPackageFormat=snupkg` | — | Separate debug symbols package | Produces `DbfTools.1.0.0.snupkg` alongside the `.nupkg`. **Caveat verified during research: GitHub Packages' NuGet registry does not host a symbol server the way nuget.org does** — snupkg publishing to GitHub Packages is of limited practical value today since there's no `symbols.pkg.github.com` for consumers to point at. Recommendation: still produce the snupkg (cheap, future-proofs a possible move to nuget.org later) but don't treat "working symbol server debugging" as guaranteed for this private-GitHub-Packages setup — verify by testing once CI is live rather than assuming. Confidence: MEDIUM (docs describe general snupkg mechanics with high confidence; the GitHub-Packages-specific symbol-server gap is inferred/LOW — flag as an open question rather than a hard blocker). |
| `DebugType=portable` | — | PDB format | Default in modern SDKs; portable PDBs are required for SourceLink/snupkg to work at all. No action needed unless something upstream (e.g. leftover Reactor config) forces `full`. |

### Supporting Libraries

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| `PolySharp` | 1.16.0 (verify latest at implementation time on nuget.org) | Polyfills for modern C# language attribute types (e.g. `[MemberNotNullWhen]`, init-only setters plumbing, nullable attribute types) on netstandard2.0/net48 | **Only if** you actually hit a missing-type compile error after setting `LangVersion=latest` + `Nullable=enable` — e.g. `IsExternalInit`, `RequiredMemberAttribute`, or nullable attribute types like `[NotNullWhen]` are BCL types missing pre-.NET 5 and need a compile-time-only polyfill. Source-generator-only, `PrivateAssets="All"`, adds **no runtime dependency** — safe for a netstandard2.0 library that must stay lean for a net48 consumer. Not strictly required for this project's likely surface (a DBF parser doesn't need records/init-only much) — treat as "have in your back pocket," not a mandatory addition. |
| `coverlet.collector` | 10.0.1 (current on nuget.org as of this research; existing repo pins 3.2.0 — bump it) | Code coverage during `dotnet test` | Add to the test project; invoke via `dotnet test --collect:"XPlat Code Coverage"`. Cross-platform, works fine in CI on `ubuntu-latest`. |
| `MSTest.TestFramework` + `MSTest.TestAdapter` (or `MSTest.Sdk` metapackage) | 4.3.0 (current; existing repo pins 2.2.10 — two major generations behind) | Test framework | See "Test Stack" discussion below — recommendation is to **stay on MSTest but upgrade to v3/4.x**, not migrate to xUnit, given this is a hardening milestone not a rewrite. |
| `Microsoft.NET.Test.Sdk` | latest 17.x | Test host/runner infrastructure | Standard companion package for any MSTest/xUnit/NUnit project; bump alongside MSTest. |

## Test Stack Decision

**Question:** Is MSTest 2.2.10 current? What should this project use?

**Answer:** No — 2.2.10 is stale. The current MSTest generation is **v3/v4** (`MSTest.TestFramework`/`MSTest.TestAdapter` at **4.3.0** as of 2026-07-08, confirmed directly against nuget.org — HIGH confidence, first-party registry data). MSTest v3 is a real modernization: source-generator-based discovery, faster test discovery, a consolidated `MSTest.Sdk` project-SDK option that eliminates most test-project boilerplate.

**Recommendation for this project: upgrade to current MSTest (4.x), do not migrate to xUnit or NUnit.**

Rationale:
- This is a **hardening milestone on an existing test project**, not a greenfield choice. The existing `DbfToolsTests` project is already MSTest; migrating frameworks adds churn with zero functional benefit toward the stated goals (real fixtures, bounds checks, reflection-mapping correctness).
- Community consensus (cross-checked across three independent 2026 comparison sources) is that xUnit is the default for **new** projects, but MSTest v3/v4 "is a legitimate choice, not a fallback" for teams already invested in it — this project fits that description exactly.
- MSTest v3/4 removes the specific pain that would otherwise justify switching (slow discovery, no parallel-by-default) — the gap that used to favor xUnit has closed.

**What NOT to do:** Don't stay on MSTest 2.2.10. It predates the v3 rewrite, lacks the `MSTest.Sdk` ergonomics, and is far enough behind that transitive dependency resolution against a modern `Microsoft.NET.Test.Sdk` can get awkward.

## The netstandard2.0 + DataTable Question — Definitive Answer

**Yes, `System.Data.DataTable` is fully available in `netstandard2.0`.** This is confirmed with HIGH confidence: `DataTable`, `DataColumn`, `DataRow`, and the core ADO.NET in-memory data types were part of the original `netstandard2.0` surface area (they had been dropped from the earlier `netstandard1.x` line and were explicitly restored for 2.0, which is one of the reasons 2.0 became the practical baseline for "port anything from .NET Framework"). The `DtDbfReader` DataTable code path requires **no replacement or shimming** — it will compile and run unchanged under `netstandard2.0`.

The only historically-reported gaps are narrow ADO.NET edge cases unrelated to this project's usage (e.g., `DataTable` as a SQL Server table-valued-parameter argument, some `DbDataReader.GetSchemaTable()` override quirks). Since DbfTools only *constructs and populates* `DataTable`/`DataColumn`/`DataRow` locally and hands it back to the caller — it never marshals a `DataTable` into a database call — none of the known gaps apply.

## GitHub Actions CI/CD Shape

### Build/test workflow (every push/PR)
Standard shape, runs on **`ubuntu-latest`**:
1. `actions/checkout@v6`
2. `actions/setup-dotnet@v5` (pin a `dotnet-version`, e.g. the SDK matching net8.0/net10.0 console apps — the netstandard2.0 library itself just needs *a* modern SDK, since the SDK version and the TFM you compile *for* are independent)
3. `dotnet restore`
4. `dotnet build --configuration Release --no-restore`
5. `dotnet test --configuration Release --no-build --collect:"XPlat Code Coverage"`

**`ubuntu-latest` is sufficient — Windows is not required to build or test the `netstandard2.0` library.** Confirmed (MEDIUM confidence, cross-checked across a dedicated blog post plus GitHub Actions/setup-dotnet issue history): the dotnet SDK cross-compiles `netstandard2.0` output on Linux fine; nothing in this project's parser touches Windows-only APIs (`System.Runtime.InteropServices.Marshal` is fully cross-platform in netstandard2.0/modern .NET). Windows would only become necessary if you added a job that *runs* the net48 `DbfToCsv`/consumer executable itself (net48 apps still require Windows to execute, though not to compile the netstandard2.0 dependency).

### Release workflow (tag push, e.g. `v1.0.0`)
Trigger: `on: push: tags: ['v*.*.*']`. Steps, in order:
1. checkout, setup-dotnet (same as above)
2. `dotnet restore`
3. `dotnet build -c Release --no-restore -p:Version=${{ steps.version.outputs.version }}` (strip leading `v` from `github.ref_name` into a `version` step output)
4. `dotnet test -c Release --no-build`
5. `dotnet pack -c Release --no-build -o artifacts -p:Version=...`
6. `dotnet nuget push "artifacts/*.nupkg" --api-key ${{ secrets.GITHUB_TOKEN }} --source "https://nuget.pkg.github.com/jbailey2900/index.json"`

Job-level permissions **must** include:
```yaml
permissions:
  contents: read
  packages: write
```
Without `packages: write`, the push step fails with an authorization error even though the token exists — this is the single most common failure mode reported across multiple sources (MEDIUM confidence, consistent across GitHub Docs + community discussions).

**Do NOT reach for NuGet.org "Trusted Publishing" (OIDC-based, `id-token: write`)** — that mechanism is specific to publishing to **nuget.org** and does not apply to GitHub Packages. For GitHub Packages, the `GITHUB_TOKEN` + `packages: write` pattern above is the correct and current mechanism. (This distinction is easy to conflate in search results from 2026 because Trusted Publishing is a hot topic this year — verify you're reading GitHub-Packages-specific guidance, not nuget.org guidance.)

**Action versions:** `actions/checkout@v6`, `actions/setup-dotnet@v5` are current majors as of this research (MEDIUM confidence — verify against the Marketplace pages at implementation time since Actions majors bump periodically; low cost to re-check, high cost if pinned to a stale major with a known CVE).

## Consuming the Private GitHub Packages Feed (Crossbow's side) — Concrete and Complete

This is the part most likely to break in practice; treat it as load-bearing, not boilerplate.

**Step 1 — PAT.** Create a **classic** Personal Access Token (GitHub Packages does **not** support fine-grained PATs for package operations as of this research) with the `read:packages` scope. `write:packages` is not needed on the consumer side. Confidence: MEDIUM-HIGH, consistent across GitHub's own docs and multiple third-party walkthroughs.

**Step 2 — `nuget.config` in the Crossbow repo root:**
```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="github" value="https://nuget.pkg.github.com/jbailey2900/index.json" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceCredentials>
    <github>
      <add key="Username" value="jbailey2900" />
      <add key="ClearTextPassword" value="%GITHUB_PACKAGES_PAT%" />
    </github>
  </packageSourceCredentials>
</configuration>
```
Using `%GITHUB_PACKAGES_PAT%` (an environment-variable placeholder) instead of a literal token is the standard way to avoid committing a secret to source control — set that env var per-machine (dev box) and as a CI secret. Do **not** commit a literal `ClearTextPassword` to the repo.

**Step 3 — net48-specific consideration.** Crossbow is a .NET Framework 4.8 app. Two sub-cases:
- If Crossbow's `.csproj` already uses **`PackageReference`** (recommended, and likely already true if it's a reasonably modern net48 project) — the `nuget.config` above works identically to any SDK-style project; `nuget.exe`/MSBuild restore and the `dotnet` CLI both honor the same `nuget.config` schema and the same `packageSourceCredentials` mechanism (GitHub Packages only supports basic-auth-style PAT credentials, not a pluggable credential-provider model like Azure Artifacts' `artifacts-credprovider`) — so there's no separate story needed for net48 vs. modern SDK projects. Confidence: MEDIUM (GitHub's own docs only document the `dotnet` CLI path explicitly; the NuGet.exe/MSBuild path for classic `nuget.config` credentials is inferred from general NuGet credential-provider docs, not GitHub-Packages-specific docs — **verify this concretely once Crossbow actually restores against the private feed**, since this is the single highest-risk unverified claim in this research).
- If Crossbow (or any other net48 project you touch) still uses **`packages.config`** instead of `PackageReference`: strongly prefer migrating it to `PackageReference` first. `packages.config` on net48 consuming a `netstandard2.0` package is documented to cause real pain — transitive dependencies from the netstandard2.0 dependency graph don't reliably flow through, and you may need to hand-add `<AssetTargetFallback>net48</AssetTargetFallback>` plus manual binding redirects (`<Auto-generate binding redirects>` in Project Properties, or manual `app.config` `<bindingRedirect>` entries) if any transitive facade assembly version mismatch surfaces (this was a known netstandard2.0-era pain point with `System.Net.Http` and similar BCL facade packages). This is a **known, real risk** — confirmed via `dotnet/standard` and `dotnet/docs` GitHub issues discussing exactly this net48+netstandard2.0+binding-redirect interaction (MEDIUM confidence: the issues are real and describe genuine historical pain, though your case — a small, dependency-light DBF parser library — is much less likely to hit `System.Net.Http`-style version churn since DbfTools itself has no dependencies beyond the BCL).

**Step 4 — cross-repo GITHUB_TOKEN limitation (important, project-specific risk).** If/when Crossbow gets its **own** CI pipeline (separate repo, separate workflow) that needs to `dotnet restore` against the private DbfTools package feed: **`secrets.GITHUB_TOKEN` in Crossbow's workflow cannot authenticate to a package published under the DbfTools repo** — `GITHUB_TOKEN` is scoped to the repository the workflow runs in, and does not get automatic read access to other private repos' packages, even within the same account/org. Confirmed with MEDIUM-HIGH confidence (directly stated in GitHub's own "About permissions for GitHub Packages" docs, corroborated by community discussion). **Crossbow's CI will need its own PAT secret** (a `read:packages`-scoped classic PAT, stored as a repo secret, e.g. `DBFTOOLS_PACKAGES_PAT`) — plan for this now rather than discovering it when Crossbow's CI is built.

**Step 5 — package name casing.** GitHub Packages NuGet feeds are documented to be case-sensitive/normalize-lowercase around the account/package path in some configurations. This specific claim could not be independently confirmed in this research pass (LOW confidence — flag, don't act on it) beyond general GitHub Packages immutability docs (package **versions** are immutable — you cannot delete-and-republish the same version number once pushed; if you botch a `v1.0.0` push, you must ship `v1.0.1`, not re-push `v1.0.0`). Treat immutability as HIGH confidence (directly documented) and the casing quirk as an open question to verify empirically on first publish.

## Reflection-Based Mapping: What NOT to Use (Trimming/AOT)

This directly matters because the repo already has `PublishTrimmed=true` configured for `DbfToCsv`'s publish profile, and the parser maps DBF columns to properties **by name via `PropertyInfo.SetValue`**.

**Finding (HIGH confidence — directly from Microsoft Learn trimming docs, consistent across all sources checked):** the .NET trimmer (ILLink) cannot statically follow reflection that resolves types/members from a runtime string. Any type `T` passed into `DbfReader.ReadDbf<T>()` and then walked with `typeof(T).GetProperties()` / `PropertyInfo.SetValue` is exactly the pattern the trimmer cannot see through — **without explicit annotation, a trimmed build can silently remove a property that reflection needs at runtime**, producing failures that don't show up until the trimmed binary runs against real data.

**Recommendations, in priority order:**
1. **The `DbfTools` library itself should never be trimmed** — it's a `netstandard2.0` class library, not a self-contained published executable, so `PublishTrimmed` doesn't apply to it directly. This risk is really about **consumers** of the library.
2. **`DbfToCsv`'s existing `PublishTrimmed=true` + `PublishSingleFile=true` publish profile is a latent landmine** for exactly this reason, *if* `DbfToCsv` ever calls `ReadDbf<T>()` with a user-supplied POCO type whose properties only exist for reflection's sake (as opposed to the `DataTable` path, which doesn't use property reflection at all and is trim-safe). Action for the modernization phase: either (a) turn off `PublishTrimmed` for `DbfToCsv`, since the win is mostly file-size and this is a low-volume internal tool, or (b) if trimming is kept, add `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]` annotations on the generic type parameter of `ReadDbf<T>()` so the trimmer preserves properties on any `T` flowed into it. Given the "hardening, no new features" framing of this milestone, **(a) turn it off** is the pragmatic default — don't spend milestone budget retrofitting trim-safety annotations for marginal executable-size gains on an internal tool.
3. **Reactor obfuscation removal (already decided) and trimming avoidance are the same category of risk** — both rename/remove symbols the reflection layer depends on by name. This research reinforces that decision; treat "nothing renames or removes public property names on mapped POCOs" as a standing constraint across build, packaging, *and* any future consumer publish profiles, not just the obfuscation removal already scoped.
4. **Marshal.PtrToStructure**: the generic overloads `PtrToStructure<T>(IntPtr)` / `PtrToStructure<T>(IntPtr, T)` (available since .NET Framework 4.5.1, and present throughout netstandard2.0 and modern .NET) are fully available for the existing struct-marshalling code — no migration concern here; if the codebase still uses the non-generic `PtrToStructure(IntPtr, Type)` overload anywhere, that's an easy, low-risk modernization (swap to the generic form) but not a compatibility blocker either way.

## Alternatives Considered

| Recommended | Alternative | When to Use Alternative |
|-------------|-------------|--------------------------|
| Single `netstandard2.0` TFM | Multi-target `net8.0;netstandard2.0` | If a *future* milestone needs .NET-8-only APIs (e.g. `Span<T>`-heavy perf work, source generators shipped alongside the library) for consumers that aren't net48-bound. PROJECT.md already defers this — don't do it now. |
| MSTest v3/4.x | xUnit v3 | If this were a greenfield test project, or if the team's default shifts project-wide to xUnit — but mid-hardening-milestone framework migration is churn without payoff here. |
| `dotnet nuget push` + `GITHUB_TOKEN`/PAT to GitHub Packages | NuGet.org public feed + Trusted Publishing (OIDC) | Only relevant if/when the package ever goes public (explicitly out of scope this milestone per PROJECT.md). |
| snupkg + SourceLink, "best effort" | Skip SourceLink/symbols entirely | If you never plan to attach a debugger to Crossbow across the package boundary. Given this is a solo-maintained, tightly-coupled pair of repos, SourceLink is cheap and worth adding, but is *not* load-bearing for shipping v1.0.0 — treat it as nice-to-have, don't let the symbol-server gap on GitHub Packages block the release. |

## What NOT to Use

| Avoid | Why | Use Instead |
|-------|-----|--------------|
| .NET Reactor obfuscation | Already decided against in PROJECT.md; also directly conflicts with reflection-by-name property mapping (renames/encrypts symbols the parser depends on at runtime) and makes CI builds unreproducible. | No obfuscation — private package, self-consumed, gains nothing from it. |
| `PackageLicenseUrl` | Deprecated NuGet metadata property; nuget.org and tooling have moved to SPDX expressions. | `PackageLicenseExpression` |
| MSTest 2.2.10 | Pre-v3 generation; missing modernized discovery/source-generator model that current MSTest.Sdk provides. | MSTest.TestFramework/TestAdapter 4.x (or `MSTest.Sdk`) |
| `ArrayList` (existing code smell, out of scope for *this* research file but load-bearing for the test-stack decision) | Already flagged in ARCHITECTURE.md as an anti-pattern; unrelated to packaging but will surface in test assertions once typed. | `List<FieldDescriptor>` (already decided in PROJECT.md Active requirements) |
| `PublishTrimmed=true` left as-is on `DbfToCsv` without review | Silently unsafe combined with `ReadDbf<T>()`'s reflection-based property mapping (see above). | Turn off trimming for this internal tool, or add `DynamicallyAccessedMembers` annotations if trimming is kept. |
| Committing a literal PAT/`ClearTextPassword` into `nuget.config` | Secret leakage into git history (permanent, per this project's own "No PII in git" constraint applied by analogy to secrets). | Environment-variable interpolation (`%VAR%`) in `nuget.config`, PAT stored as a GitHub Actions secret / local user env var. |
| Assuming GitHub Packages behaves like nuget.org for Trusted Publishing/OIDC | They're different systems; OIDC Trusted Publishing is nuget.org-specific. | `GITHUB_TOKEN` (same-repo) or classic PAT (cross-repo) + `packages: write` permission for GitHub Packages. |

## Stack Patterns by Variant

**If Crossbow's CI is built in the same milestone or soon after:**
- Provision a `read:packages` classic PAT as a Crossbow repo secret immediately (don't wait to discover the `GITHUB_TOKEN` cross-repo limitation the hard way during a failed CI run).

**If the package might ever go public:**
- Keep the SourceLink/snupkg setup as-is now (no rework needed later) — the only thing that would change is the push destination (nuget.org) and its auth model (Trusted Publishing/OIDC becomes viable then, isn't now).

**If real Aloha DBF fixtures are needed for CI-side validation beyond synthetic byte fixtures:**
- Per PROJECT.md, these stay local-only and skip-when-absent — no stack implication here beyond ensuring the CI test filter/trait excludes them by default (a standard MSTest `[TestCategory]`/conditional-skip pattern, not a new dependency).

## Version Compatibility

| Package A | Compatible With | Notes |
|-----------|------------------|-------|
| `netstandard2.0` library | .NET Framework 4.6.1+ (project declares net48) | net48 fully supports consuming netstandard2.0 packages; the known friction is packages.config + binding redirects, not raw incompatibility (see consumption section above). |
| `Microsoft.SourceLink.GitHub` | requires actual `.git` metadata at build time | `actions/checkout@v6` provides this by default (full or shallow clone both work); do not build from an exported/zipped source tree without `.git`. |
| `MSTest.TestFramework`/`TestAdapter` 4.x | `Microsoft.NET.Test.Sdk` 17.x, `coverlet.collector` 10.x | Bump all three together; existing repo pins are far behind (MSTest 2.2.10, Test.Sdk 17.5.0, coverlet 3.2.0) and should move as a set to avoid partial-upgrade version conflicts. |
| `dotnet nuget push` to GitHub Packages | requires `packages: write` job permission, and a same-repo `GITHUB_TOKEN` *or* a cross-repo classic PAT | Missing permission is the most commonly reported failure mode; verify this explicitly in the first CI run rather than assuming default permissions suffice. |

## Sources

- Microsoft Learn — MSBuild properties for Microsoft.NET.Sdk (`learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props`) — LangVersion/Nullable/Deterministic/ContinuousIntegrationBuild — MEDIUM (websearch-cross-verified)
- Microsoft Learn — C# compiler options language rules — LangVersion default per TFM — MEDIUM
- dotnet/sourcelink GitHub repo + docs — SourceLink/snupkg mechanics, EmbedUntrackedSources, non-git build caveats — MEDIUM
- NuGet docs (learn.microsoft.com/en-us/nuget) — Create a NuGet package using MSBuild, package metadata properties, PackageReadmeFile — MEDIUM
- docs.github.com — Working with the NuGet registry (GitHub Packages) — nuget.config format, `dotnet nuget push`, PAT scopes, `GITHUB_TOKEN` same-repo-only limitation — MEDIUM-HIGH (official GitHub docs, directly fetched)
- docs.github.com — About permissions for GitHub Packages — cross-repo `GITHUB_TOKEN` limitation — MEDIUM-HIGH
- docs.github.com — Deleting and restoring a package — version immutability — HIGH (directly stated)
- nuget.org package pages (MSTest.TestFramework 4.3.0, coverlet.collector 10.0.1, PolySharp 1.16.0) — current version numbers — HIGH (first-party registry, authoritative for "current version" claims)
- GitHub Marketplace / README — `actions/checkout`, `actions/setup-dotnet` current major versions (v6, v5) — MEDIUM (verify again at implementation time; Actions majors bump)
- dotnet/standard, dotnet/docs, dotnet/runtime GitHub issues — netstandard2.0 + net48 + binding-redirect/System.Net.Http interaction, DataTable reintroduction into netstandard2.0 — MEDIUM (real, documented issues, but specific to edge cases your usage may not hit)
- Microsoft Learn — Trimming options / Prepare .NET libraries for trimming / Understanding trim analysis — `PublishTrimmed` + reflection + `DynamicallyAccessedMembers` interaction — HIGH (official docs, consistent across all pages checked)
- Microsoft Learn — `Marshal.PtrToStructure` API docs — generic overload availability since .NET Framework 4.5.1 — MEDIUM
- Community comparison articles (codingdroplets, qaskills, browserstack, headspin — cross-checked, 3+ independent 2026-dated sources agreeing) — xUnit vs MSTest vs NUnit 2026 positioning — MEDIUM
- andrewlock.net — "Publishing NuGet packages from GitHub Actions with Trusted Publishing" — confirms Trusted Publishing/OIDC is nuget.org-specific, not GitHub-Packages — MEDIUM

---
*Stack research for: legacy .NET DBF library → NuGet packaging/CI hardening*
*Researched: 2026-07-13*
