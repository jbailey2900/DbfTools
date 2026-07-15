# Roadmap: DbfTools

**Milestone:** v1.0.0 — Hardening & Packaging
**Core Value:** Crossbow can build from a clean checkout on a fresh machine with no manual DLL steps.
**Granularity:** standard
**Created:** 2026-07-13

**Milestone boundary:** Ends when v1.0.0 is published to GitHub Packages and proven restorable
AND runnable from a .NET Framework 4.8 consumer. The Crossbow cutover itself happens in the
Crossbow repo and is a separate effort — it is NOT in this roadmap.

---

## Sequencing Rationale

This roadmap's ordering is not a preference — it is a chain of hard gates. All four research
passes converged on the same sequence independently:

1. **Tests first, always.** The parser is a byte-level binary reader with zero meaningful
   coverage (one test asserting `IsNotNull` and `Count > 0`). Every downstream change — the
   `ArrayList` swap, the exception contract, bounds checks, the netstandard2.0 retarget — is
   changing a binary parser blind without a regression oracle. Nothing can safely precede Phase 1.

2. **"Compiling is not proof."** netstandard2.0 builds clean against net48 and can still fail at
   runtime (facade assemblies, binding redirects). A net48 process must actually EXECUTE against
   the library.

3. **HARD GATE — Phase 3 before Phase 4.** `DbfToolsNet` is the working fallback. It must NOT be
   deleted until the net48 smoke test is green in CI. Deleting it on the strength of a successful
   build leaves the downstream consumer broken with no escape hatch.

4. **GitHub Packages versions are IMMUTABLE.** A botched `v1.0.0` can never be re-pushed under
   that number. A prerelease-tag dry run MUST precede the real tag (Phase 7).

---

## Phases

- [x] **Phase 1: Characterization Test Harness** - Build the regression oracle: synthetic byte-level DBF fixtures asserting every field value (completed 2026-07-13)
- [x] **Phase 2: API Hardening** - Fix the parser contract: List<T>, propagating exceptions, bounds checks, dependency removal (completed 2026-07-13)
- [x] **Phase 3: netstandard2.0 Retarget + net48 Runtime Proof (HARD GATE)** - Prove a net48 process loads and executes the library, in CI (completed 2026-07-14)
- [x] **Phase 4: Consolidation & De-Obfuscation** - Delete DbfToolsNet and both .nrproj files — gated on Phase 3 green (completed 2026-07-14)
- [x] **Phase 5: Repo Restructure & Console Tool Modernization** - One packable project, centralized build config, tools on consistent TFMs (completed 2026-07-14)
- [x] **Phase 6: Packaging & Private Feed Auth** - Produce a correct .nupkg, prove it installs from the private feed, wire the release workflow (completed 2026-07-15)
- [x] **Phase 7: Release v1.0.0** - Prerelease dry run, then the irreversible tag; prove restore + execute from net48 (completed 2026-07-15)

---

## Phase Details

### Phase 1: Characterization Test Harness

**Goal**: The parser has a trustworthy regression oracle — every DBF field type, the DataTable path, deleted-record skipping, and edge cases are asserted BY VALUE, so any subsequent behavior change fails a test instead of silently corrupting data.
**Depends on**: Nothing (first phase — everything else depends on this)
**Requirements**: TEST-01, TEST-02, TEST-03, TEST-04, TEST-05, TEST-06, TEST-07, TEST-08, TEST-09, TEST-10, TEST-11
**Success Criteria** (what must be TRUE):

  1. A test constructs a DBF file in memory byte-by-byte via `DbfFileBuilder` (caller-specified header, field descriptors, records), feeds it to `ReadDbf<T>()`, and asserts the exact expected value of every field of every record — for all of N, C, D, F, L, T.
  2. Deliberately corrupting one byte of a record offset or the record stride in a fixture causes a test to FAIL (proving the fixtures use heterogeneous, non-sentinel data and are not offset-blind).
  3. A fixture containing a record flagged deleted (`*` / 0x2A) reads back with that record absent, and the `ReadDbf()` → `DataTable` path returns the expected column types and cell values for the same fixture.
  4. `dotnet test` passes on a machine that has no `d:\sample.dbf`, resolving the committed `DbfToolsTests/sample.dbf` relative to the test assembly.
  5. The real-Aloha integration tests are excluded from a CI-style run by category filter (not `Assert.Inconclusive`), the run is green, and `git status` on a clean clone shows no POS data tracked.

**Plans**: 8/8 plans complete

Plans:
**Wave 1**

- [x] 01-01-PLAN.md — Test infra + builder bootstrap: MSTest 4.3.2 upgrade, `DbfFileBuilder`, hand-authored golden `byte[]` oracle (TEST-01, TEST-09) [wave 1]

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 01-02-PLAN.md — Assembly-relative `sample.dbf`, remove the untestable Memo property from `Sample` (TEST-08) [wave 2]
- [x] 01-03-PLAN.md — Per-field-type value assertions (N,C,D,F,L) + byte-flip offset-sensitivity proof (TEST-02, TEST-03) [wave 2]
- [x] 01-04-PLAN.md — Deleted-record skipping + the `DataTable` path's column types and cell values (TEST-04, TEST-05) [wave 2]
- [x] 01-05-PLAN.md — `DbfFieldReader` min/max statistics + edge cases (TEST-06, TEST-07) [wave 2]
- [x] 01-06-PLAN.md — Env-gated, category-filtered real-Aloha integration tests + PII guard (TEST-10, TEST-11) [wave 2]
- [x] 01-07-PLAN.md — Pin current buggy behavior in a `KnownDefects` category — BEFORE any fix (D-01, D-02, D-05) [wave 2]

**Wave 3** *(blocked on Wave 2 completion)*

- [x] 01-08-PLAN.md — Fix Defect A ('T' case) + Defect B (unmapped-column cursor), then re-assert all six field types (D-05) [wave 3]

### Phase 2: API Hardening

**Goal**: The library's public contract is honest — callers can distinguish a parse failure from an empty table, bad offsets throw instead of reading garbage, and no CLI-parsing dependency ships in the package. Breaking changes are free here; this is the one window before v1.0.0.
**Depends on**: Phase 1 (the fixtures are the regression net for every change in this phase)
**Requirements**: API-01, API-02, API-03, API-04, API-05, API-06, API-07, API-08
**Success Criteria** (what must be TRUE):

  1. Every Phase 1 fixture test still passes by value after the refactor — `DbfFieldReader.ReadDbf()` now returns `List<FieldDescriptor>` and no `ArrayList` remains in the library.
  2. Reading a truncated or offset-corrupt DBF file throws `DbfFormatException` (a caller can `catch` it), while reading a valid file with zero records returns an empty list without throwing — a test asserts both, distinctly.
  3. `ReadDbf<T>()` given an unreadable file propagates the error to the caller instead of printing to console and returning an empty list.
  4. The library builds with `<Nullable>enable</Nullable>` and zero nullable warnings; `CommandLineParser` and `Options.cs` no longer appear anywhere in the library project.
  5. Every public type and member carries XML doc comments (documenting what throws and what does not); anything not intended for consumers is `internal`.

**Plans**: 5/5 plans complete

Plans:
**Wave 1**

- [x] 02-01-PLAN.md — `DbfFormatException` + `DbfFormatReason` + `[InternalsVisibleTo]`; shed `CommandLineParser`/`Options.cs` from the library and give `DbfToCsv` its own (API-03, API-05, API-06) [wave 1]

**Wave 2** *(blocked on Wave 1)*

- [x] 02-02-PLAN.md — Delete `DtDbfReader`'s first-record type-inference sniff (D-10) + the row-fill parse bug (D-11); rename `ReadDbf` → `ReadDataTable`; rewrite Pin 3. **Must precede the bounds checks** (API-02, API-04) [wave 2]

**Wave 3** *(blocked on Wave 2)*

- [x] 02-03-PLAN.md — `ArrayList` → `List<FieldDescriptor>` + the one class-generator signature ripple (API-01) [wave 3]

**Wave 4** *(blocked on Wave 3)*

- [x] 02-04-PLAN.md — Bounds checks, exception propagation, no partial results, Pin 4 throw; rewrite 4 test files + new `DbfFormatExceptionTests` (API-02, API-03, API-04) [wave 4]

**Wave 5** *(blocked on Wave 4)*

- [x] 02-05-PLAN.md — Zero nullable warnings, `internal` surface + XML docs (API-06, API-07, API-08) [wave 5]

### Phase 3: netstandard2.0 Retarget + net48 Runtime Proof (HARD GATE)

**Goal**: Prove — not assume — that the retargeted library actually LOADS and EXECUTES inside a .NET Framework 4.8 process, and make that proof a permanent, blocking CI gate. This phase is the precondition for deleting the fallback.
**Depends on**: Phase 2 (retarget a library whose API is already final, so a failure is unambiguously about targeting)
**Requirements**: COMPAT-01, COMPAT-02, COMPAT-03, COMPAT-05, CI-01, CI-02, CI-03
**Success Criteria** (what must be TRUE):

  1. `src`-side `DbfTools` targets `netstandard2.0` and builds clean.
  2. A **net48** test project references the library and EXECUTES real parse operations against it — running the Phase 1 synthetic fixtures under the .NET Framework CLR and asserting the same field values. It is green. (This is the difference between "it compiled" and "it works".)
  3. The `DtDbfReader` → `System.Data.DataTable` path is exercised and asserted from that net48 test project, confirming `DataTable` works under netstandard2.0 in a Framework host.
  4. A GitHub Actions workflow runs build+test on push and PR: library tests on `ubuntu-latest`, and the net48 smoke test on `windows-latest` as a REQUIRED, blocking job. A red net48 job blocks the merge.
  5. `DbfToolsNet` is present and unmodified — `git diff` against the phase's base commit shows zero changes under `DbfToolsNet/`. The fallback survives this phase intact.

**Plans**: 3/4 plans executed

Plans:
**Wave 1**

- [x] 03-01-PLAN.md — Retarget `DbfTools` to `netstandard2.0`; verify (don't assume) whether `DataTable` needs an explicit reference (COMPAT-01, COMPAT-05) [wave 1]

**Wave 2** *(blocked on Wave 1)*

- [x] 03-02-PLAN.md — Multi-target `DbfToolsTests` to `net8.0;net48`; all four D-02 blockers; execute the net48 runtime proof with a hard N>0 floor (COMPAT-02, COMPAT-05) [wave 2]

**Wave 3** *(blocked on Wave 2)*

- [x] 03-03-PLAN.md — First CI workflow: `test` (ubuntu, `DbfTools.CI.slnf`) + `net48-smoke` (windows, TRX-asserted); land on master and let both checks report (CI-01, CI-02, CI-03) [wave 3]

**Wave 4** *(blocked on Wave 3)*

- [x] 03-04-PLAN.md — Commit `rulesets/master.json`, flip `branching_strategy` to phase-branch (D-08), amend criterion #5 (D-09), then APPLY the ruleset — the blocking gate (COMPAT-03, CI-03) [wave 4]

### Phase 4: Consolidation & De-Obfuscation

**Goal**: One library, one namespace, one source of truth for the parser — and no obfuscation anywhere in the build. This phase is UNBLOCKED ONLY by a green net48 smoke test from Phase 3.
**Depends on**: Phase 3 — **HARD GATE**. `DbfToolsNet` MUST NOT be deleted until COMPAT-02 and COMPAT-03 are green. A successful build is not sufficient authority to remove the fallback.
**Requirements**: CONS-01, CONS-02, CONS-03, CONS-04
**Success Criteria** (what must be TRUE):

  1. The `DbfToolsNet` directory, project, and namespace no longer exist anywhere in the repo; the net48 smoke test (now the only net48 consumer) is still green against the consolidated `DbfTools` library.
  2. A **fresh clone into a scratch directory** builds the solution with zero warnings about missing or dangling projects — `dotnet sln list` does not mention `DbfToolsNet`, and no orphaned `bin`/`obj` remnants are picked up.
  3. `DbfTools.nrproj` and `DbfToolsNet/DbfToolsNet.nrproj` are removed from git tracking; a repo-wide search for "Reactor", "nrproj", and "_Secure" returns nothing in any build path.
  4. Exactly one namespace (`DbfTools`) and one package id (`DbfTools`) exist; all Phase 1 fixture tests still pass by value after the rename (proving the reflection-by-name column mapping survived the consolidation).
     > ⚠️ *"after the rename" is a false premise* — the library's namespace is **already** `DbfTools` (confirmed in `04-CONTEXT.md`). There is no rename to perform. CONS-04 is satisfied **by the deletion itself** and is a *verification* task. Package id is not set anywhere yet — that is Phase 6.

**Plans**: 3/3 plans complete

Plans:
**Wave 1**

- [x] 04-01-PLAN.md — Land the recurrence guard (`test` job) + sln-absence assertion (`net48-smoke` job) BEFORE deleting anything; observe CI go RED on the real still-present files (D-06)

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 04-02-PLAN.md — Delete `DbfToolsNet/` + both `.nrproj` + the solution entry; escape-hatch commit body; watch the guard flip GREEN

**Wave 3** *(blocked on Wave 2 completion)*

- [x] 04-03-PLAN.md — Purge the 7 stale facts from `.claude/CLAUDE.md`; record the deletion in PROJECT.md Key Decisions; discharge CONS-04 by evidence

### Phase 5: Repo Restructure & Console Tool Modernization

**Goal**: The repo's shape makes the packaging boundary obvious and mistake-proof — exactly one project can ever be packed, versions are centrally pinned, and the console tools build against the consolidated library on consistent TFMs with the trimming landmine defused.
**Depends on**: Phase 4 (never move a project you are about to delete; never conflate a rename diff with a behavior diff)
**Requirements**: REPO-01, REPO-02, REPO-03, REPO-04, TOOLS-01, TOOLS-02, TOOLS-03
**Success Criteria** (what must be TRUE):

  1. `dotnet pack` on the solution produces exactly ONE `.nupkg` (the library); the console apps and test projects are non-packable, and CI packs by explicit project path rather than by solution.
  2. `Directory.Build.props` and `Directory.Packages.props` exist at the repo root; no `.csproj` in the repo carries an inline `PackageReference` version, and the MSTest/coverlet version drift across projects is gone.
  3. `DbfToCsv` and `Dbf2ClassGenerator` build on a single consistent TFM via `ProjectReference` to the library (never `PackageReference` in-repo), and each is run end-to-end against a real DBF file producing correct output.
  4. `PublishTrimmed` is `false` for `DbfToCsv` in `FolderProfile.pubxml`, with the reflection-mapping hazard documented in the file so it is not silently reintroduced.
  5. Every test from Phases 1–3 (including the net48 smoke test in CI) is still green from the new paths.

**Plans**: 5/5 plans complete

Plans:
**Wave 1**

- [x] 05-01-PLAN.md — Land the REPO-04 solution-pack guard in CI, RED-first against the real three-nupkg state

**Wave 2** *(blocked on Wave 1 completion)*

- [x] 05-02-PLAN.md — Directory.Build.props + Directory.Packages.props (CPM) + default-deny IsPackable; turns the pack guard GREEN

**Wave 3** *(blocked on Wave 2 completion)*

- [x] 05-03-PLAN.md — Converge both console tools on net10.0 and absorb the forced test-project/CI ripple
- [x] 05-04-PLAN.md — Fail-closed BanPublishTrimmed guard (RED-first) + FolderProfile.pubxml cleanup

**Wave 4** *(blocked on Wave 3 completion)*

- [x] 05-05-PLAN.md — End-to-end EXE smoke for both tools + memo-free fixture + REPO-02/REPO-03 CI guards

### Phase 6: Packaging & Private Feed Auth

**Goal**: The artifact Crossbow will actually restore is correct and reachable — a fully-metadata'd, MIT-licensed, deterministic, source-linked `.nupkg`, proven to install from the private GitHub Packages feed by a token that actually works, with a release pipeline that cannot publish a failing build.
**Depends on**: Phase 5 (needs final project paths and the single-packable-project boundary)
**Requirements**: PKG-01, PKG-02, PKG-03, PKG-04, PKG-05, PKG-06, COMPAT-04, AUTH-01, AUTH-02, AUTH-03, CI-04, CI-05, CI-06
**Success Criteria** (what must be TRUE):

  1. The packed `.nupkg` inspected by hand contains complete metadata (PackageId, Description, Authors, RepositoryUrl), an MIT `PackageLicenseExpression`, a README, XML docs, and embedded debug symbols with SourceLink — and its version came from a git tag, not from a hand-edited `.csproj`.
  2. **Pack-smoke test:** the release workflow publishes the freshly-built `.nupkg` to a throwaway local feed and a **net48** consumer restores it as a `PackageReference` and EXECUTES `ReadDbf<T>()` against it, asserting correct field values. This catches nuspec/`lib/netstandard2.0` defects that a `ProjectReference` test structurally cannot see.
  3. A classic PAT with `read:packages` is verified against the private feed by a raw `curl -u` call BEFORE any MSBuild is involved — isolating "is the token valid" from "is nuget.config wrong".
  4. A throwaway consumer project on a clean NuGet cache restores the package using only the documented `nuget.config` + env-var pattern — proving restore works somewhere other than the author's machine.
  5. The release workflow is tag-triggered, runs build → test → pack → publish with `permissions: packages: write`, and a deliberately failing test PREVENTS `nuget push` from running. Documentation states plainly that `GITHUB_TOKEN` cannot restore cross-repo and that machine-encrypted `nuget.config` credentials will not work in CI.
  6. The release workflow packs **by explicit project path** (`dotnet pack DbfTools/DbfTools.csproj`), never by solution, so a project that accidentally becomes packable can never be pushed to the feed. This is the *containment* half of REPO-04, inherited from Phase 5 — which owns the *detection* half (the `net48-smoke` guard packs the whole solution and asserts exactly one `.nupkg` falls out, and MUST keep packing by solution to stay able to catch that regression). Both controls are required; neither substitutes for the other.

**Plans**: 8/8 plans complete

Plans:
**Wave 1**

- [x] 06-01-PLAN.md — Reshape the REPO-04 pack guard into the full package-correctness guard (count/shape-sentinel/0.0.0-rejection/MinVer-CLI cross-check/nuspec/embedded-PDB//_/-determinism) + `fetch-depth: 0`; land it RED-FIRST (PKG-01..PKG-06) [wave 1]
- [x] 06-02-PLAN.md — **HUMAN SETUP**: create the classic `read:packages` PAT, prove it valid against `query?q=DbfTools` (and prove the check falsifiable with bogus creds), store as `DBFTOOLS_READ_PAT` (AUTH-01, AUTH-02) [wave 1]

**Wave 2** *(blocked on Wave 1)*

- [x] 06-03-PLAN.md — MinVer seed tag + tag-driven versioning, MIT LICENSE + `PackageLicenseExpression`, `DebugType=embedded` (no snupkg), `PublishRepositoryUrl`, `ContinuousIntegrationBuild`; flips the 06-01 guard GREEN (PKG-01..PKG-06) [wave 2]

**Wave 3** *(blocked on Wave 2)*

- [x] 06-04-PLAN.md — `PackSmoke` net48 consumer (tracked `.csproj.template` + `Program.cs`) + the PR-side, cache-isolated pack-smoke step; RED-first proof (COMPAT-04) [wave 3]

**Wave 4** *(blocked on Wave 3)*

- [x] 06-05-PLAN.md — `ci.yml` `workflow_call:` + new `release.yml` (`call-ci` → gated `publish`, job-scoped `packages: write`, pack by project path); PROVE CI-05 red-first with `v0.0.0-redtest1` → `publish` SKIPPED (CI-04, CI-05, CI-06) [wave 4]

**Wave 5** *(blocked on Wave 4)*

- [x] 06-06-PLAN.md — Publish the throwaway `0.0.1-packtest` prerelease to the REAL private feed via the release workflow; breaks the AUTH-02 chicken-and-egg (CI-04, AUTH-02) [wave 5]

**Wave 6** *(blocked on Wave 5)*

- [x] 06-07-PLAN.md — AUTH-01 `curl -u` validity check (with a permanent bogus-credential 401 negative control) + AUTH-02 real-feed restore→build→run on a clean cache (AUTH-01, AUTH-02, COMPAT-04) [wave 6]

**Wave 7** *(blocked on Wave 6)*

- [x] 06-08-PLAN.md — README private-feed auth section: classic-PAT disclosure, `ClearTextPassword` + `%ENV_VAR%` template, and both AUTH-03 silent-failure hazards (AUTH-03, PKG-03) [wave 7]

### Phase 7: Release v1.0.0

**Goal**: v1.0.0 exists on GitHub Packages and is PROVEN restorable and runnable from a clean net48 consumer — the milestone's definition of done. The irreversible tag is only cut after a full dry run has exercised the entire pipeline.
**Depends on**: Phase 6
**Requirements**: CI-07, REL-01, REL-02, DOCS-01, DOCS-02
**Success Criteria** (what must be TRUE):

  1. A prerelease tag (e.g. `v1.0.0-rc1`) has driven the full pipeline end-to-end — build, test, pack, pack-smoke-test, publish — and the resulting prerelease package was actually restored and executed by a net48 consumer. The dry run happened BEFORE the bare `v1.0.0` tag, because GitHub Packages versions are immutable and a botched v1.0.0 can never be re-pushed.
  2. `DbfTools 1.0.0` is listed on the GitHub Packages feed for this repo.
  3. **Definition of done:** on a clean environment with an empty NuGet cache and no local DbfTools DLL anywhere, a net48 console project adds `<PackageReference Include="DbfTools" Version="1.0.0" />`, restores from the private feed using the documented PAT setup, builds, RUNS, and prints correct parsed field values from a real DBF file.
  4. The README explains what the library is, the exact install + PAT/`nuget.config` auth steps, and basic usage — and a person following it on a fresh machine succeeds without asking a question.
  5. A migration note documents every breaking change from the previous unversioned library (namespace `DbfToolsNet` → `DbfTools`, `ArrayList` → `List<FieldDescriptor>`, exceptions now propagate), sufficient for the Crossbow cutover to be executed from the document alone.

**Plans**: 4/4 plans complete

Plans:
**Wave 1**

- [x] 07-01-PLAN.md — Standalone `MIGRATION.md`: breaking changes (namespace, ArrayList→List, exception propagation) + Defect A/B correctness corrections, before/after snippets (DOCS-02) [wave 1]
- [x] 07-02-PLAN.md — README intro + `## Usage` API tour (ReadDbf&lt;T&gt;, ReadDataTable, trim divergence, error contract), internal DbfFieldReader handled honestly (DOCS-01) [wave 1]

**Wave 2** *(blocked on Wave 1 — docs must merge to master before tagging)*

- [x] 07-03-PLAN.md — GO-NO-GO checklist + `v1.0.0-rc1` dry-run drive on master HEAD + prerelease-aware feed check + manual net48 walkthrough (CI-07, REL-02) [wave 2] *(manual walkthrough waived — human-accepted CI-only override)*

**Wave 3** *(blocked on Wave 2 — go/no-go all-TRUE gate)*

- [x] 07-04-PLAN.md — Irreversible `v1.0.0` tag on master HEAD (gated) + feed verify + throwaway-prerelease cleanup (REL-01, REL-02) [wave 3]

---

## Progress

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. Characterization Test Harness | 8/8 | Complete    | 2026-07-13 |
| 2. API Hardening | 5/5 | Complete    | 2026-07-13 |
| 3. netstandard2.0 Retarget + net48 Runtime Proof | 4/4 | Complete    | 2026-07-14 |
| 4. Consolidation & De-Obfuscation | 3/3 | Complete    | 2026-07-14 |
| 5. Repo Restructure & Console Tool Modernization | 5/5 | Complete    | 2026-07-14 |
| 6. Packaging & Private Feed Auth | 8/8 | Complete    | 2026-07-15 |
| 7. Release v1.0.0 | 4/4 | Complete    | 2026-07-15 |

---

## Requirement Coverage

**55 v1 requirements → 7 phases. Every requirement mapped to exactly one phase. No orphans.**

| Phase | Requirements | Count |
|-------|--------------|-------|
| 1 | TEST-01..TEST-11 | 11 |
| 2 | API-01..API-08 | 8 |
| 3 | COMPAT-01, COMPAT-02, COMPAT-03, COMPAT-05, CI-01, CI-02, CI-03 | 7 |
| 4 | CONS-01..CONS-04 | 4 |
| 5 | REPO-01..REPO-04, TOOLS-01..TOOLS-03 | 7 |
| 6 | PKG-01..PKG-06, COMPAT-04, AUTH-01..AUTH-03, CI-04, CI-05, CI-06 | 13 |
| 7 | CI-07, REL-01, REL-02, DOCS-01, DOCS-02 | 5 |
| **Total** | | **55** |

---

## Out of Scope (this milestone)

- **The Crossbow cutover** — different repo, separate effort. This roadmap ends at a published,
  proven-restorable, proven-runnable package.

- New DBF parsing features, fuzz testing, resource-limit guards, encoding/codepage support,
  multi-targeting `net8.0`, making the package public.

---
*Roadmap created: 2026-07-13*
