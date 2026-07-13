# Project Research Summary

**Project:** DbfTools — Hardening & Packaging a Legacy .NET DBF-Parsing Library
**Domain:** .NET library consolidation, netstandard2.0 retargeting, private NuGet packaging
**Researched:** 2026-07-13
**Confidence:** MEDIUM-HIGH

---

## Executive Summary

This is a **brownfield hardening milestone** for a working but unverified .NET DBF binary parser. The goal is to consolidate two identical codebase copies into a single `netstandard2.0` library, remove obfuscation, add comprehensive synthetic test fixtures covering all field types, fix exception-swallowing and bounds-checking bugs, and ship as a versioned NuGet package on GitHub Packages.

**Key insight:** sequencing is the entire deliverable. All researchers independently converged on identical ordering: characterization tests first (zero meaningful coverage today), then breaking API fixes, then netstandard2.0 retarget + mandatory net48 smoke test, then delete DbfToolsNet. Compiling to netstandard2.0 is NOT proof it works under net48 — facade assembly and binding-redirect mismatches are real, undocumented failure modes.

**#1 external risk:** Crossbow's project format. If it uses legacy `packages.config` instead of SDK-style `PackageReference`, netstandard2.0 restore can silently fail at runtime with `FileLoadException` even after successful build.

---

## Key Findings

### Recommended Stack

- Single `netstandard2.0` TFM (SDK-style csproj + LangVersion=latest or 10.0+ required — default is C# 7.3 which rejects Nullable)
- MSTest 4.x (upgrade from 2.2.10), coverlet 10.x
- GitHub Actions: ubuntu-latest for builds, windows-latest for net48 smoke test
- GitHub Packages: classic PAT with read:packages scope (not fine-grained, not cross-repo GITHUB_TOKEN)
- Version model: SemVer, tag-triggered, versions immutable (use prerelease tags for dry-runs)

### Expected Features

**Table stakes:** Synthetic byte-level fixtures (DbfFileBuilder), exception contract + DbfFormatException, bounds checks, List<T> not ArrayList, nullable annotations, XML docs, public API audit, net48 smoke test as CI gate.

**Anti-features (skip):** Obsolete shims, automated changelog, CodeQL, coverage percentage gates, multi-targeting.

### Architecture

Single library (src/DbfTools, netstandard2.0) + supporting projects in same solution. Shared config via Directory.Build.props and Directory.Packages.props. CI packs library project by explicit path, never the solution.

### Critical Pitfalls

1. Crossbow's packages.config format—binding-redirect failures at runtime. Gate: Migrate to PackageReference.
2. Compiling is not proof. Gate: net48 smoke test green before deleting DbfToolsNet.
3. GitHub Packages auth failures. Gate: classic PAT with read:packages, verify with curl.
4. PublishTrimmed + reflection = silent property loss. Gate: confirm false before console modernization.
5. Exception handling changes break Crossbow. Gate: audit and update call sites.

---

## Implications for Roadmap

### Phases (in order)

1. **Characterization Tests** — Regression oracle (currently zero meaningful coverage)
2. **API Hardening** — ArrayList→List<T>, exceptions, bounds checks, CommandLineParser removal, Nullable
3. **netstandard2.0 Retarget + net48 Smoke Test (CRITICAL GATE)** — Prove it works before deleting fallback
4. **Consolidation** — Delete DbfToolsNet + .nrproj
5. **Repo Restructure** — src/tests folders, Directory.Build.props, Directory.Packages.props
6. **CI Workflow** — Build/test (ubuntu + windows), release workflow with pack-smoke-test
7. **GitHub Packages Auth (parallel with phase 6)** — PAT setup for consumers
8. **Pack & Release** — Prerelease tag dry-runs, then v1.0.0
9. **Crossbow Integration** — First gate: inspect .csproj format; needs `/gsd-plan-phase --research-phase`

### Research Flags

- **Phase 9 needs research:** Crossbow's .csproj format (SDK-style vs. legacy packages.config)
- **Phases 1–8 are standard patterns:** Skip research-phase

---

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Stack | MEDIUM-HIGH | Official docs, cross-verified. Symbol-server behavior flagged LOW. |
| Features | HIGH | Clearly reasoned per project scale; MSTest regression verified. |
| Architecture | MEDIUM-HIGH | Standard conventions verified. Crossbow format unverified (external). |
| Pitfalls | MEDIUM-HIGH | P1–P4 HIGH confidence (GitHub issues); P5–P9 MEDIUM (needs empirical validation). |

**Overall:** MEDIUM-HIGH. Sequencing is critical insight; all researchers converged independently.

### Gaps to Address

1. **Crossbow's .csproj format:** External repo not inspected. Before Phase 9: check for SDK-style vs. packages.config.
2. **GitHub Packages symbol-server:** Currently absent; verify empirically once CI is live.
3. **License choice:** Undecided in PROJECT.md. Decide before Phase 8 (immutable once published).
4. **Real Aloha data availability:** For local integration testing? Worth discussing.

---

## Sources

**Primary (HIGH):**
- Microsoft Learn (MSBuild properties, netstandard2.0 semantics)
- GitHub Docs (NuGet registry, Packages permissions, version immutability)
- NuGet docs (package metadata, central package management, credentials)
- dotnet/sourcelink, dotnet/runtime/docs/standard issues (netstandard2.0 + binding redirects)

**Secondary (MEDIUM):**
- Community sources (MSTest positioning, GitHub Packages auth patterns)
- Project-internal code inspection (DbfToolsNet/DbfTools diff, test coverage gaps)

**Tertiary (LOW, needs validation):**
- GitHub Packages symbol-server (documented as unavailable; verify empirically)
- Crossbow .csproj format (external, uninspected; flagged as open question)

---

*Research completed: 2026-07-13*
*Ready for roadmap planning: Yes*
