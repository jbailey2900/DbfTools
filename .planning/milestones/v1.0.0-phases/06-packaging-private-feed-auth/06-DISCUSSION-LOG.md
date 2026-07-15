# Phase 6: Packaging & Private Feed Auth - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-07-14
**Phase:** 6-Packaging & Private Feed Auth
**Areas discussed:** Version & symbols, Pack-smoke rig, Release workflow, Auth proof & docs
**Mode:** Advisor (research-backed comparison tables; 4 parallel research agents)

---

## Version & symbols (PKG-04, PKG-05, PKG-06)

Three sub-decisions came back **confirmed, not forked** — research converted them from open
questions into facts, so no question was asked:

- **`.snupkg` is not supported by GitHub Packages** (it *rejects* the push, rather than
  ignoring it). Today's `DebugType=portable` + `IncludeSymbols` + `SymbolPackageFormat=snupkg`
  would fail the release workflow on every run. → `DebugType=embedded`, which is what PKG-05's
  own text already preferred. **This supersedes Phase 5's 05-CONTEXT D-05 snupkg instruction.**
- **SourceLink needs no PackageReference** — bundled in the .NET SDK since 8.0, keyed off the
  SDK doing the build (not the TFM), so netstandard2.0 built by the .NET 10 SDK gets it free.
  `DbfTools` keeps zero dependencies.
- **`ContinuousIntegrationBuild` must ride the real compile step**, not `dotnet pack --no-build`
  (where it recompiles nothing and is a no-op that *looks* satisfied). → `Directory.Build.props`,
  conditioned on `GITHUB_ACTIONS`.

**Fixed cost surfaced, not a differentiator:** the REPO-04 pack guard XML-parses `<Version>` out
of `DbfTools.csproj`. *Every* tag-driven scheme computes the version at build time, so the guard
must be reshaped no matter which mechanism is chosen.

### Q1 — Version injection mechanism

| Option | Description | Selected |
|--------|-------------|----------|
| MinVer | PackageReference, `PrivateAssets=all` (non-transitive — Crossbow never sees it). Version from nearest git tag; deterministic height-based prerelease on non-tag commits. Needs `fetch-depth: 0`. | ✓ |
| Workflow `-p:Version` override | Zero dependencies. `-p:Version=${GITHUB_REF_NAME#v}` on `dotnet pack`. Cost: the non-tag/PR version is a hand-written expression nothing validates. | |
| Nerdbank.GitVersioning | Same non-transitive guarantee + an `nbgv get-version` CLI the guard could call. Cost: a `version.json` config surface this repo doesn't need. | |
| GitVersion | *Researched and dropped before presentation* — GitFlow-grade config, most CI-fragile of the three, for a one-package one-branch repo. | |

**User's choice:** MinVer
**Notes:** The deciding factor was the **non-tag case**. PR/branch builds aren't on a tag and the
REPO-04 guard runs on every PR, so the fallback version is the common case, not a corner. MinVer
backs it with library logic; the shell-expression option would have required hand-writing and
separately proving it. The `fetch-depth: 0` trap was flagged as the phase's most dangerous
failure mode: MinVer **fails OPEN**, silently emitting `0.0.0-alpha.0` rather than erroring.

### Q2 — How to reshape the REPO-04 pack guard

| Option | Description | Selected |
|--------|-------------|----------|
| Regex + reject 0.0.0 | Filename-shape regex with the existing bidirectional sentinel doctrine, plus explicit rejection of the shallow-clone fallback. No new tooling in a required check. | |
| Cross-check vs MinVer CLI | Guard runs MinVer independently and asserts the artifact filename equals the computed version. Strongest positive control; adds a tool install to a required check. | |
| Both | All of the above. | ✓ |

**User's choice:** Both
**Notes:** Consistent with how every other guard in this repo carries a positive control. A regex
alone can go vacuous; a value computed by an independent second path cannot. Accepted costs: a
`dotnet tool install` inside a REQUIRED check, and a slower job.

---

## Pack-smoke rig (COMPAT-04)

Settled by research, no question asked:
- **Fixture: `smoke.dbf`.** `sample.dbf`'s `'M'` Memo column makes the DataTable path deliberately
  throw. No second candidate exists.
- **Shape: a net48 console exe** exiting non-zero on mismatch — mirrors the proven TOOLS-03 EXE-smoke
  pattern. An MSTest project would need its own TRX-floor gate for one assertion, and wouldn't dodge
  the REPO-03 collision anyway.
- **Cache isolation is non-negotiable:** redirect `NUGET_PACKAGES` to a fresh temp dir + a
  `nuget.config` with `<clear/>` before the local feed. Otherwise a stale cached `DbfTools` resolves
  and the test passes having tested nothing.

**The collision:** the consumer *must* use a `PackageReference` to DbfTools — and REPO-03, a
**required** check, greps every tracked `*.csproj` and fails on exactly that.

### Q1 — Where the consumer lives

| Option | Description | Selected |
|--------|-------------|----------|
| Tracked template | `PackSmoke.csproj.template` + `.cs`, materialized into a real project at workflow time. Never matches REPO-03's `*.csproj` pathspec, so no required guard is weakened. Still reviewable and locally reproducible. | ✓ |
| Committed real project + guard exception | Best IDE/compiler ergonomics. Cost: a permanent named exception inside a REQUIRED guard, plus a new assertion that PackSmoke never enters the solution. | |
| Generated inline in the workflow | Zero guard contact. Cost: assertions become YAML-embedded C# — unreviewable, no compiler feedback, not locally reproducible. | |

**User's choice:** Tracked template
**Notes:** Chose not to leave a standing exception in a required guard that future contributors
would have to rediscover and re-justify.

### Q2 — When it runs

| Option | Description | Selected |
|--------|-------------|----------|
| Release + every PR | Also runs on PRs against a locally-packed nupkg. Costs one pack + one net48 build; catches packaging regressions at review time. | ✓ |
| Release workflow only | Exactly what the roadmap says. Leaner. Cost: its first-ever real execution sits next to the irreversible publish. | |

**User's choice:** Release + every PR
**Notes:** Deliberately overrides the roadmap text. The PR-side run lands in the existing
`net48-smoke` job (windows, already builds the full solution, already has net48) — so **no new job
and no ruleset change**.

---

## Release workflow (CI-04, CI-05, CI-06)

Settled by research, no question asked: `dotnet nuget push --api-key ${{ secrets.GITHUB_TOKEN }}
--source https://nuget.pkg.github.com/jbailey2900/index.json` suffices for same-repo publish (no
`nuget.config` credential ceremony — that's restore-side). `permissions: packages: write` scoped to
the publish job only. `gh release create` judged **scope creep** and dropped.

### Q1 — Workflow structure

| Option | Description | Selected |
|--------|-------------|----------|
| `release.yml` calls `ci.yml` (reusable workflow) | Add `on: workflow_call` to ci.yml; release.yml calls it, then a publish job with `needs:`. Release and CI run identical steps **by construction** — drift structurally impossible. Job ids untouched. | ✓ |
| Standalone `release.yml` (duplicated steps) | Never touches ci.yml. Cost: SDK pin, TFM literals, TRX floors and every guard hand-copied, with nothing detecting drift — release could publish on a weaker suite than the one gating master. | |
| Tag trigger inside `ci.yml` | One file. Cost: every future edit to the ruleset-matched file risks silently un-gating master. | |

**User's choice:** `release.yml` calls `ci.yml`
**Notes:** Same argument the repo already used to pick an MSBuild `<Error>` target over an XML
comment — make it a build-time fact, not a copy-paste promise.

### Q2 — Proving CI-05 red-first

| Option | Description | Selected |
|--------|-------------|----------|
| Throwaway red tag | Push `v0.0.0-redtest1` at a scratch commit with one test broken; assert `publish` shows **SKIPPED**. Nothing is pushed, so no immutable version is burned. Delete the tag after. | ✓ |
| `workflow_dispatch` dry-run input | Proves a *different* code path — never exercises the `tags: ['v*']` trigger or the `needs:` graph. | |
| Reason about the job graph only | Cheapest; by this repo's doctrine, an untested guard. | |

**User's choice:** Throwaway red tag
**Notes:** Research confirmed `needs:` gating is genuinely structural — a job with `needs: [x]` and
no `if:` override inherits `if: success()` and is **skipped**, not run, when `x` is red. It takes a
deliberate `if: always()` to defeat it.

---

## Auth proof & docs (AUTH-01, AUTH-02, AUTH-03)

Research **verified rather than repeated** the risk register's fine-grained-PAT claim: as of 2026,
GitHub Packages' NuGet registry still accepts **classic PATs only**. Consequence: a classic PAT
**cannot be repo-scoped** — it grants `read:packages` across every private package the account can
see. Also sharpened AUTH-03: env-var substitution in `nuget.config` works **only** with
`ClearTextPassword`; the encrypted `Password` form is DPAPI/Windows-only and **unsupported on
Linux/macOS**, so it fails silently on any second machine, not just in CI.

### Q1 — How AUTH-02 is proven

| Option | Description | Selected |
|--------|-------------|----------|
| Split proof: `curl` in CI + PAT secret | Classic PAT in repo secrets. `curl -u` validity check every run (needs no published package) + a real-feed restore on a fresh runner with an empty cache. Continuously proven. | ✓ |
| Local-feed proof in CI + one-time real-feed proof by author | No PAT in secrets. Cost: the real-feed half is a manual proof that rots. | |
| Author-local proof only | Zero secrets, zero CI. Contradicts the repo's "not continuously executed = not a control" doctrine. | |

**User's choice:** Split proof
**Notes:** Accepted costs, eyes open — a standing account-wide credential in repo secrets, and a
build that goes red the day the PAT expires for reasons unrelated to code. The doctrine won.
Key finding: `curl -u .../index.json` hits the **owner's service index**, which exists regardless of
whether any package has been published — so AUTH-01 has **no chicken-and-egg** at all.

### Q2 — Breaking the AUTH-02 chicken-and-egg

| Option | Description | Selected |
|--------|-------------|----------|
| Phase 6 publishes a throwaway prerelease | Publish `0.0.1-packtest` to the real feed, proving the whole publish→restore pipeline before Phase 7 depends on it for v1.0.0. Burns a junk immutable version. | ✓ |
| Defer the real-feed restore proof to Phase 7 | Leaner. Cost: the release+restore path is first exercised on the tag right before the irreversible one. | |

**User's choice:** Phase 6 publishes `0.0.1-packtest`
**Notes:** `0.0.1-packtest` is not `1.0.0`, so nothing of value is burned. Creates an **ordering
dependency**: the real-feed restore check cannot go green until the publish has happened — it must
not be landed as a permanently-red required check.

### Q3 — Where the auth docs live

| Option | Description | Selected |
|--------|-------------|----------|
| Straight into README's auth section | Phase 6 writes PAT creation, the curl proof, the nuget.config template, and both AUTH-03 hazards into README.md. Phase 7 adds usage/migration on top. | ✓ |
| Separate `docs/PACKAGE-AUTH.md` | Cleaner phase-ownership boundary. Cost: two files with overlapping facts, cross-link maintenance, and a reader who must follow a hop to install. | |

**User's choice:** README auth section
**Notes:** README is currently 10 bytes (`# DbfTools`) and is already wired as `PackageReadmeFile`.
It is also what Phase 6's own CI job must stay in sync with.

---

## Claude's Discretion

- MinVer's CPM version pin in `Directory.Packages.props`.
- Precise assertion code for the reshaped REPO-04 guard, the `curl -u` check, and the pack-smoke —
  following the established `sentinel()` / `$mustRemain` / TRX-floor idioms.
- The `PackSmoke` template layout and materialize-step mechanics.
- Plan sequencing and wave structure (subject to the `0.0.1-packtest` ordering dependency).
- Local-feed mechanism for the PR-side pack-smoke (`dotnet nuget add source` vs `RestoreSources`).
- MIT `LICENSE` boilerplate text.

## Deferred Ideas

- A GitHub Release page (`gh release create`) — scope creep; possible at the real v1.0.0 cut.
- Refreshing `.planning/codebase/*.md` — still pre-Phase-4 and factually wrong.
- Publishing to nuget.org / Azure Artifacts alongside GitHub Packages (would make `.snupkg` viable
  again) — out of scope; the package stays private.
- Rotating/narrowing the classic PAT if GitHub ever ships fine-grained PAT support for NuGet.
- Crossbow's own `nuget.config` + PAT setup — different repo, out of this milestone.
