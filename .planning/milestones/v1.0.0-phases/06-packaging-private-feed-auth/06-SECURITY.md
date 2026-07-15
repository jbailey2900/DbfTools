---
phase: 6
slug: packaging-private-feed-auth
status: verified
# threats_open = count of OPEN threats at or above workflow.security_block_on severity (the blocking gate)
threats_open: 0
asvs_level: 1
created: 2026-07-15
---

# Phase 6 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail.
>
> Scope: packaging `DbfTools` as a versioned NuGet package on GitHub Packages, publishing
> it on tag, and authenticating restore from the private feed. Register consolidated from the
> `<threat_model>` blocks of plans 06-01 through 06-08 (all authored at plan time). ASVS L1
> grep-depth verification; register origin `authored_at_plan_time: true`.

---

## Trust Boundaries

| Boundary | Description | Data Crossing |
|----------|-------------|---------------|
| git history/tags → MinVer / minver-cli | Repository state derives the package version; a shallow clone or lost tags silently degrades it | Version string (integrity-critical) |
| packed `.nupkg` → downstream consumer (Crossbow, net48) | The last checkpoint before an immutable publish; first surface that sees nuspec/`lib/` defects | Shipped library bytes |
| NuGet.org → this build | `MinVer` executes MSBuild targets inside every build of the shippable library | Third-party build code |
| human → GitHub repo secret store | A long-lived classic PAT crosses into CI's reach, readable by every job | `read:packages` credential |
| repo secret `DBFTOOLS_READ_PAT` → CI step env → `curl -u` / `nuget.config` | A standing, account-wide credential crosses into a shell and a config file on every run | PAT (secret) |
| `GITHUB_TOKEN` (`packages: write`) → GitHub Packages registry | Write authority to an immutable feed, scoped per job | Publish credential |
| git tag (any pusher with write access) → irreversible publish | The single highest-consequence boundary in the milestone | Immutable artifact |
| README (shipped in the `.nupkg`) → every consumer | The only control over credential handling on machines this repo will never see | Documentation |

---

## Threat Register

| Threat ID | Category | Component | Severity | Disposition | Mitigation | Status |
|-----------|----------|-----------|----------|-------------|------------|--------|
| T-06-01 | Tampering | Version derivation on a shallow clone | high | mitigate | `fetch-depth: 0` on all checkouts (`ci.yml` ×2, `release.yml:56`) + explicit `0.0.0` rejection sentinel (`ci.yml` REPO-04 check 3) | closed |
| T-06-02 | Repudiation | A vacuous guard reporting green | high | mitigate | Bidirectional `Test-Sentinel` regex proofs + `minver-cli` independent cross-check (`ci.yml:615-723`) | closed |
| T-06-03 | Elevation of Privilege | `minver-cli` runs third-party CLI code in a REQUIRED check | medium | accept | minver-cli 7.0.0 `[VERIFIED]` in RESEARCH.md; pinned exact version, `--tool-path` install, referenced by no `.csproj` (`ci.yml:620-623`) | closed (accepted) |
| T-06-04 | Information Disclosure | CI logs (06-01 scope) | low | accept | Plan handles no credentials; no secrets referenced by its steps | closed (accepted) |
| T-06-05 | Elevation of Privilege | Standing account-wide classic PAT in repo secrets | high | accept | Unavoidable (classic PAT cannot be repo-scoped, D-18). Least privilege applied: `read:packages` only. ACCEPT-and-DISCLOSE — written into README §2 | closed (accepted) |
| T-06-06 | Information Disclosure | Token pasted into a file / shell history / commit | high | mitigate | Token entered only via GitHub secrets UI or `gh secret set` stdin; prohibited from every repo artifact; no tracked `nuget.config` (`git ls-files` empty) | closed |
| T-06-07 | Spoofing | A typo'd/expired token silently "passing" a validity check | high | mitigate | Endpoint is `query?q=DbfTools` (not `index.json`); asserts 200 + `totalHits`; permanent bogus-credential 401 negative control (`ci.yml:90-134`) | closed |
| T-06-08 | Denial of Service | PAT expiry turns required checks red | medium | accept | Weighed against D-19 ("a control not continuously executed is not a control"); expiry recorded at checkpoint | closed (accepted) |
| T-06-09 | Tampering | Supply chain: `MinVer` PackageReference | high | mitigate | `[VERIFIED]` NuGet.org 7.0.0; exact-version pin under CPM; auditable `build/*.targets`, no postinstall equivalent | closed |
| T-06-10 | Tampering | MinVer failing OPEN on a shallow clone → plausible-but-wrong `0.0.0-alpha.0` | high | mitigate | `fetch-depth: 0` + seed tag + `0.0.0` rejection guard; `MinVerMinimumMajorMinor` deliberately unset | closed |
| T-06-11 | Elevation of Privilege | MinVer leaking into the published nuspec as a transitive dep | medium | mitigate | `PrivateAssets="all"` (`DbfTools.csproj:78`); REPO-04 nuspec `<dependencies>` assertion catches regression | closed |
| T-06-12 | Information Disclosure | Absolute build paths / machine names in shipped PDBs | low | mitigate | `ContinuousIntegrationBuild` → `/_/` source-root mapping (`Directory.Build.props:36`), asserted by REPO-04 | closed |
| T-06-13 | Spoofing | A stale cached `DbfTools` satisfying the restore | high | mitigate | `NUGET_PACKAGES` redirected to fresh temp dir + `<clear/>` in consumer `nuget.config` + version positive control (`ci.yml:1004-1041`) | closed |
| T-06-14 | Tampering | Materialize step silently no-op'ing | high | mitigate | `$mustExist` existence assertions on all copied files + content check for the DbfTools `PackageReference` (`ci.yml:991-999`) | closed |
| T-06-15 | Repudiation | Pack-smoke green because only the assembly loaded | high | mitigate | Specific field-VALUE assertions via `ReadDbf<T>()` (`PackSmoke/Program.cs:27-79`) + RED-first proof | closed |
| T-06-16 | Elevation of Privilege | A tracked `PackSmoke.csproj` forcing an exception into REPO-03 | high | mitigate | `.csproj.template` extension never matches REPO-03's `-- '*.csproj'` pathspec; no required guard weakened | closed |
| T-06-17 | Information Disclosure | CI logs (06-04 scope) | low | accept | No credentials handled; local feed is a temp directory | closed (accepted) |
| T-06-18 | Elevation of Privilege | `packages: write` hoisted to workflow level | high | mitigate | `permissions: packages: write` on the `publish` job ONLY; workflow-level stays `contents: read` (`release.yml:7-8,46-48`) | closed |
| T-06-19 | Tampering | A failing build reaching the immutable feed | critical | mitigate | Structural `needs: [call-ci]` with NO `if:` override (`release.yml:35`); proven SKIPPED-on-red | closed |
| T-06-20 | Tampering | A stray packable project pushed to the feed | high | mitigate | Release packs by explicit project path + `net48-smoke` solution-pack guard + pre-push assertion of exactly one `.nupkg`, zero `.snupkg`, no `0.0.0` (`release.yml:78-107`) | closed |
| T-06-21 | Information Disclosure | `GITHUB_TOKEN` on the `dotnet nuget push` command line | medium | mitigate | Routed via `env:`, used only as `--api-key`; no `set -x`, never echoed/written (`release.yml:117-123`) | closed |
| T-06-22 | Denial of Service | Un-gating master by renaming a job while adding `workflow_call` | critical | mitigate | `ci.yml` job-id set is exactly `{test, net48-smoke}` (verified `ci.yml:33,431`) | closed |
| T-06-23 | Tampering | Publishing a wrong/broken artifact to an immutable feed | high | mitigate | `needs: [call-ci]` gate + `release.yml` pre-push assertions; blast radius bounded by throwaway `0.0.1-packtest` version (D-20) | closed |
| T-06-24 | Information Disclosure | PAT leaking via shell history/echo during 06-06 confirmation curl | high | mitigate | PAT read from environment, never a literal argument; never echoed; no `set -x`; nothing written to a file (procedural control, executed 06-06) | closed |
| T-06-25 | Repudiation | Trusting the workflow's own "success" as proof the package exists | medium | mitigate | Two INDEPENDENT out-of-band confirmations (`gh api` package versions; authenticated `query` endpoint), executed 06-06 | closed |
| T-06-26 | Denial of Service | A failed publish leaving 06-07's restore check permanently red | high | mitigate | Wave ordering: 06-06 is a hard `depends_on` prerequisite of 06-07 so restore cannot land before the feed is populated | closed |
| T-06-27 | Spoofing | A validity check green with ANY credential (`index.json`) | critical | mitigate | Endpoint repointed to `query?q=DbfTools`; asserts 200 AND `totalHits`; permanent bogus-credential 401 negative control on every run (`ci.yml:90-134`) | closed |
| T-06-28 | Information Disclosure | PAT leaking into CI logs via `curl -u` echo, `set -x`, or written `nuget.config` | high | mitigate | Secret passed via step `env:` only; no tracing; `nuget.config` carries literal `%DBFTOOLS_READ_PAT%` reference, never the value; only credential-free error body printed | closed |
| T-06-29 | Elevation of Privilege | Widening the PAT to `repo` scope if the feed demands it | high | accept + disclose | Classic PAT cannot be repo-scoped (D-18). ACCEPT-and-DISCLOSE — human checkpoint + README consequence. In practice `read:packages` alone proved sufficient (README §1) | closed (accepted) |
| T-06-30 | Repudiation | A restore silently resolving from a stale cache | high | mitigate | Fresh `NUGET_PACKAGES` dir + `<clear/>` in consumer `nuget.config` + positive control asserting the package landed in the previously-empty cache (`ci.yml:1147-1177`) | closed |
| T-06-31 | Denial of Service | A missing/expired secret turning a required check into a green no-op | high | mitigate | Explicit secret-presence gate: empty → `exit 1`, never a skip (`ci.yml:85-86,1102-1103`) | closed |
| T-06-32 | Tampering | A repo-root `nuget.config` reordering source resolution | medium | mitigate | Prohibited (D-21); `git ls-files nuget.config NuGet.config` returns nothing (verified) | closed |
| T-06-33 | Information Disclosure | A reader copy-pasting a token into a committed `nuget.config` | high | mitigate | README template uses `%DBFTOOLS_READ_PAT%` env-var substitution exclusively; states token never lands in the file; encrypted `Password` key prohibited (README §Verify/§note) | closed |
| T-06-34 | Information Disclosure | A literal or realistic-looking token in the README | high | mitigate | No literal token value appears (verified: no `ghp_*`/`github_pat_*`/40-hex match in README.md) | closed |
| T-06-35 | Spoofing | A consumer "verifying" against `index.json` and trusting a meaningless 200 | high | mitigate | README documents `query?q=DbfTools` + the bogus-credential 401 call, and warns explicitly against `index.json` with the reason (README:36-47) | closed |
| T-06-36 | Elevation of Privilege | An account-wide classic PAT distributed without understanding blast radius | high | accept + disclose | Cannot be mitigated technically (D-18). Disclosure is the control: README §2 states the scope consequence plainly | closed (accepted) |

*Status: open · closed · open — below high threshold (non-blocking)*
*Severity: critical > high > medium > low — only open threats at or above workflow.security_block_on (high) count toward threats_open*
*Disposition: mitigate (implementation required) · accept (documented risk) · transfer (third-party)*

---

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---------|------------|-----------|-------------|------|
| AR-06-01 | T-06-03 | `minver-cli` third-party code in a required check; minver-cli 7.0.0 `[VERIFIED]` (4.3M downloads), exact-version pinned, `--tool-path` install, referenced by no `.csproj` | Jon Bailey | 2026-07-15 |
| AR-06-02 | T-06-04, T-06-17 | CI-log information disclosure for plans that handle no credentials (06-01, 06-04); local feed is a temp directory | Jon Bailey | 2026-07-15 |
| AR-06-03 | T-06-05, T-06-29, T-06-36 | A classic PAT cannot be repo-scoped (D-18) and GitHub Packages' NuGet registry accepts nothing else; least privilege (`read:packages`) applied where possible; blast radius disclosed in README §2 rather than hidden | Jon Bailey | 2026-07-15 |
| AR-06-04 | T-06-08 | PAT expiry can turn required checks red; accepted per D-19 (continuous execution over untested controls); expiry date recorded at checkpoint | Jon Bailey | 2026-07-15 |

---

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open | Run By |
|------------|---------------|--------|------|--------|
| 2026-07-15 | 36 | 36 | 0 | gsd-secure-phase (ASVS L1, grep-depth) |

---

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed
- [x] `status: verified` set in frontmatter

**Approval:** verified 2026-07-15
