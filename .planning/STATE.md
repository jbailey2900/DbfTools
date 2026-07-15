---
gsd_state_version: 1.0
milestone: v1.0.0
milestone_name: "**Goal**: v1.0.0 exists on GitHub Packages and is PROVEN restorable and runnable from a clean net48 consumer — the milestone's definition of done. The irreversible tag is only cut after a full dry run has exercised the entire pipeline."
status: Awaiting next milestone
stopped_at: Completed 07-02-PLAN.md
last_updated: "2026-07-15T20:01:27.159Z"
last_activity: 2026-07-15
last_activity_desc: Milestone v1.0.0 completed and archived
progress:
  total_phases: 7
  completed_phases: 7
  total_plans: 37
  completed_plans: 37
current_phase: 07
current_phase_name: release-v1-0-0
---

# Project State: DbfTools

*Project memory. Updated at phase/plan transitions.*

---

## Project Reference

**Core Value:** Crossbow can build from a clean checkout on a fresh machine with no manual DLL steps.

**Milestone:** v1.0.0 — Hardening & Packaging — ✅ SHIPPED 2026-07-15 (published to GitHub Packages,
proven restorable + runnable from net48). See `.planning/PROJECT.md` (updated 2026-07-15) and
`.planning/milestones/v1.0.0-ROADMAP.md`.

**Current focus:** Planning the next milestone — run `/gsd-new-milestone`. The obvious next candidate
is the Crossbow cutover (separate repo, per MIGRATION.md).

---

## Current Position

Phase: Milestone v1.0.0 complete
Plan: —
Status: Awaiting next milestone
Last activity: 2026-07-15 — Milestone v1.0.0 completed and archived

## Performance Metrics

| Metric | Value |
|--------|-------|
| Phases complete | 1 / 7 |
| Plans complete | 8 |
| v1 requirements | 11 / 34 satisfied (all TEST-01…TEST-11) |

---
| Phase 01 P01 | 8min | - tasks | - files |
| Phase 01 P02 | 8min | 2 tasks | 2 files |
| Phase 01 P03 | 12min | 2 tasks | 2 files |
| Phase 01 P04 | 6min | 2 tasks | 2 files |
| Phase 01 P05 | 12min | 2 tasks | 2 files |
| Phase 01 P06 | 1min | 2 tasks | 2 files |
| Phase 01 P07 | 6min | 3 tasks | 1 files |
| Phase 01 P08 | 4min | 3 tasks | 3 files |
| Phase 02 P01 | 5min | 2 tasks | 7 files |
| Phase 02 P02 | 12min | 2 tasks | 8 files |
| Phase 02 P03 | 7min | 2 tasks | 6 files |
| Phase 02 P04 | 9min | 3 tasks | 9 files |
| Phase 02 P05 | 6min | 2 tasks | 7 files |
| Phase 03 P01 | 5min | 2 tasks | 1 files |
| Phase 03 P02 | 15min | 3 tasks | 2 files |
| Phase 03 P03 | 8min | 3 tasks | 2 files |
| Phase 03 P04 | 8min | 2 tasks | 4 files |
| Phase 04 P01 | 5min | 3 tasks | 1 files |
| Phase 04 P02 | 6min | 3 tasks | 1 files |
| Phase 04 P03 | 12min | 3 tasks | 2 files |
| Phase 05 P01 | 10min | 2 tasks | 1 files |
| Phase 05 P02 | 15min | 3 tasks | 6 files |
| Phase 05 P03 | 6min | 3 tasks | 4 files |
| Phase 05 P04 | 16min | 3 tasks | 4 files |
| Phase 05 P05 | 22min | 3 tasks | 4 files |
| Phase 06 P01 | 55min | 3 tasks | 1 files |
| Phase 06 P03 | 27min | 3 tasks | 5 files |
| Phase 06 P04 | 26min | 3 tasks | 3 files |
| Phase 06 P05 | 21min | 3 tasks | 2 files |
| Phase 06 P07 | 25min | 2 tasks | 1 files |
| Phase 06 P08 | 5min | 2 tasks | 1 files |
**Per-Plan Metrics:**

| Plan | Duration | Tasks | Files |
|------|----------|-------|-------|
| Phase 07 P01 | 8min | 2 tasks | 1 files |
| Phase 07 P02 | 6min | 2 tasks | 1 files |

## Accumulated Context

### Decisions

Carried from PROJECT.md (all Pending until validated by the phase that proves them):

- Consolidate to ONE `netstandard2.0` library; delete `DbfToolsNet` (the two projects are the
  same parser — a file-by-file diff found zero behavioral difference).

- Package id + namespace stays `DbfTools`.
- Drop .NET Reactor obfuscation entirely — it is the root cause of the unreproducible build and
  actively endangers the parser's reflection-by-name property mapping.

- Breaking changes permitted; ship v1.0.0. Author controls both repos.
- Threat model = trusted input, bounds-checked. No fuzzing, no resource-limit guards.
- Synthetic byte-level fixtures are the correctness oracle (real Aloha data can never be committed).
- Real Aloha tables = optional, local, excluded from CI by category filter.
- SemVer, tag-triggered releases. MIT licensed.
- [Phase ?]: MSTest.TestFramework/TestAdapter 4.3.2, Test.Sdk 18.7.0, coverlet.collector 10.0.1 pinned exactly per live NuGet verification (TEST-09).
- [Phase ?]: DbfFileBuilder emits bytes directly with zero dependency on DbfTools parsing code, satisfying the D-03 bootstrap-circularity rule.
- [Phase 01]: Removed Sample.ASD (Memo-typed property) entirely rather than pinning it null or adding an 'M' case - Sample is a test fixture, not a production contract, and the Memo pointer is untestable without a .DBT file that will never exist.
- [Phase ?]: FieldTypeTests fixture uses 7 fields (two N widths, two C widths, one each D/F/L) across 3 records with distinct/non-zero/non-repeating values, per D-04/TEST-03.
- [Phase ?]: OffsetSensitivityTests content-offset mutation targets the field-length descriptor byte (not record data) because fixed-width content only self-corrupts its own field; the descriptor is what shifts an adjacent field's read boundary.
- [Phase ?]: DeletedRecordTests extreme QTY values (999000/1) far outside the live 150-275 range make a failed delete-flag skip visible in DbfFieldReader Min/MaxValues, not just record count.
- [Phase ?]: DataTableReaderTests pins the DataTable path's T (timestamp) value by exact value -- the only reader where T works correctly before plan 08's DbfReader.cs fix.
- [Phase 01]: DbfFieldReaderTests uses two integer 'N' fields so the decimal-field exclusion assertion cannot be satisfied by coincidence.
- [Phase 01]: EdgeCaseTests boundary-numeric fixture places the overflow-triggering record between two normal records to pin the resulting PARTIAL list, not just a trivial empty-result.
- [Phase 01]: Invalid-date fixture built via DbfFileBuilder.Build() + FlipByte over hand-computed byte offsets, since RequireDateTime only accepts a real DateTime and an invalid calendar date cannot be constructed in C#.
- [Phase ?]: Used the DataTable path (DbfReader.ReadDbf(path)) rather than ReadDbf<T>(path) for the integration test, since no POCO matches an arbitrary real Aloha table's schema; cross-checked column count against DbfFieldReader's independent descriptor count.
- [Phase ?]: .gitignore refuses *.dbf/*.dbt/*.cdx/*.fpt/*.idx by default with a single negation for the committed synthetic fixture DbfToolsTests/sample.dbf, per TEST-11/D-09.
- [Phase 01]: Empirically confirmed (not assumed) that DtDbfReader's non-exhaustive 'N' type inference re-adding an already-table-owned DataColumn throws System.ArgumentException, resolving RESEARCH.md's unverified prediction between DuplicateNameException and ArgumentException.
- [Phase 01]: Pin 4's Memo ('M') field is built via DbfFileBuilder's normal 'C' encoder for deterministic bytes, then only the FieldDescriptor's type byte is patched to 'M' post-Build() -- the builder itself never encodes unsupported types, per D-03.
- [Phase 01]: Kept Defect A/B tests in KnownDefectsTests.cs under the KnownDefects category as permanent regression guards after fixing (option a), rather than moving them to FieldTypeTests.cs and dropping the tag.
- [Phase 01]: FieldTypeTests' TSTAMP column placed between ADATE and RATE (not at the end) so a wrong 8-byte T read would visibly corrupt downstream fields, proving exact byte consumption.
- [Phase ?]: DbfFormatException derives from System.Exception, not System.IO.InvalidDataException -- InvalidDataException is sealed on net8.0/net10.0, invalidating CONTEXT.md D-01's literal choice. Functional intent (not-an-IOException) is preserved.
- [Phase ?]: DataTable column typing derives solely from the field descriptor's declared scale byte (field.count), never from sampled record text; the row-fill numeric parse always goes through decimal.Parse first, then converts to the declared type, so the gate and the parse agree on the same value set (D-11).
- [Phase ?]: The shared 'string number;' local the plan called sniff-only was actually reused by the row-fill loop's N and F cases in the same switch (no per-case braces); resolved by declaring it once per field iteration inside the row-fill loop instead of once per method, keeping the column-building loop free of it entirely.
- [Phase ?]: Retyped two local ArrayList variables outside plan 02-03's stated files_modified list (DbfReader.cs ReadDbf<T> and DtDbfReader.cs ReadDataTable) to List<FieldDescriptor>, closing ROADMAP Phase 2 criterion #1 (zero ArrayList in the library) three plans early, since neither plan 04 nor plan 05 touches these locals.
- [Phase ?]: DbfFormatException/DbfFormatReason now thrown at every bounds-check site across all three DBF readers (ReadDbf<T>, ReadDataTable, DbfFieldReader.ReadDbf), which share one honest failure contract: native IO exceptions unwrapped, structural defects reason-tagged, no partial results, no infinite loop.
- [Phase ?]: DBFHeader renamed to DbfHeader (D-13); layout, field order, types, and Pack=1 attribute byte-for-byte unchanged.
- [Phase ?]: Resolved overflow design decision implemented literally: an integer-parse OverflowException propagates unwrapped from ReadDbf<T>, NOT wrapped in DbfFormatException, since the defect is in the caller's model class (too-narrow property type), not the file's bytes.
- [Phase ?]: DbfFieldReader.cs's silent default: read-and-discard arm deliberately left unmodified (D-09) -- this schema/statistics reader has no notion of a declared property, unlike DbfReader.cs's throwing generic-reader arm.
- [Phase ?]: Used FieldDescriptor.address as the DbfFormatException.Offset value when a defect is detected before any record bytes have been read (DataTable column-building loop), since no stream position is available yet at that point.
- [Phase ?]: Column-building switch in DtDbfReader retyped to a switch EXPRESSION with a throwing default arm rather than a statement with a nullable pre-declared local -- closes the nullable warning and the T-02-14 crash it was pointing at with the same change.
- [Phase 03]: COMPAT-05 resolved empirically: DataTable resolves from the netstandard2.0 reference pack unaided; no System.Data.Common reference added since the unaided Release build succeeded with 0 errors/0 warnings.
- [Phase 03]: FieldSpec's init accessors changed to set rather than adding an IsExternalInit shim -- FieldSpec is a private nested class, so this is a zero-API-impact change (D-02c).
- [Phase 03]: coverlet.collector, the Dbf2ClassGenerator ProjectReference, and GeneratorRoundTripTests.cs are all TFM-conditioned/excluded on net48 -- none ship net462/netstandard2.0-compatible assets or targets for that leg (D-02a, D-02d).
- [Phase 03]: MSTest.TestFramework/TestAdapter 4.3.2 and Microsoft.NET.Test.Sdk 18.7.0 left unconditioned and unchanged for the multi-target -- all three already ship net462 assets, verified against the restored package cache (D-03).
- [Phase ?]: Job ids are the literal strings test and net48-smoke with no name: override -- matches rulesets/master.json's required_status_checks verbatim (T-03-08).
- [Phase ?]: Anti-false-green floor set to 40 passed tests (D-04) -- below the local 69-passed net48 baseline, far above zero.
- [Phase ?]: actions/checkout, actions/setup-dotnet, actions/upload-artifact all pinned to full 40-char commit SHAs resolved via gh api at authoring time (T-03-06).
- [Phase ?]: No needs: between test and net48-smoke -- they run independently/in parallel per D-04; needs: reserved for Phase 6's release job.
- [Phase ?]: DbfToolsNet deliberately excluded from both CI jobs' test scope (D-09) -- full-solution build compiles it but no test step targets it.
- [Phase ?]: rulesets/master.json validated as-is (valid JSON, target=branch, enforcement=active, bypass_actors=[], required_status_checks contexts {net48-smoke,test} match .github/workflows/ci.yml job ids exactly) -- no defects found, committed unedited
- [Phase ?]: git.branching_strategy flipped none -> phase (D-08), activating the already-present phase_branch_template -- load-bearing for phases 4-7 once the ruleset is active
- [Phase ?]: ROADMAP criterion #5 amended to D-09 wording (untouched, not merely building); DbfToolsNet/ verified byte-for-byte unchanged since phase base commit 8a3c526 via git diff --exit-code
- [Phase ?]: Task 3 (ruleset apply) deliberately DEFERRED to the orchestrator/user per explicit executor scope override -- COMPAT-03 is NOT yet an enforced fact; ruleset count remains 0
- [Phase 04]: Lifted RESEARCH.md's pre-verified guard/assertion YAML verbatim for both new CI steps rather than re-deriving it
- [Phase 04]: Split the plan's suggested single guard-only commit into two atomic per-task commits (guard step, sln assertion) -- both satisfy the no-deletions-at-HEAD acceptance criterion
- [Phase 04]: Used dotnet sln remove exactly per RESEARCH.md's verified pattern for DbfTools.sln -- confirmed atomic removal of both the DbfToolsNet Project(...) entry and all 4 orphan F42BF8F6 config rows
- [Phase 04]: Removed DbfToolsNet from local disk with rm -rf after git rm -r per D-02 -- gitignored bin/obj/.vs survive git rm and were confirmed fully gone (test ! -e DbfToolsNet)
- [Phase 04]: Deletion commit ae6ec18's body carries the full D-03 escape-hatch record (real parent SHA 6bb8b52, Defect A/B, DO NOT RESTORE THIS citing Phase 3 D-09, md5 7bc45e99994430fe0fdb45cd450e6941 binary hatch, .sln cosmetic note, Crossbow lockstep note) -- no git tag created, D-03's explicit prohibition honored
- [Phase 04]: Both required CI checks (test, net48-smoke) turned GREEN on PR #3's deletion commit, closing the D-06 red-then-green loop against Plan 01's RED evidence
- [Phase ?]: Used the deletion commit's real full SHA (ae6ec1827c423135da2fe6aeccbc325b7a651607) verified live via git rev-parse, not the SHA string in 04-02-SUMMARY.md's prose which does not match any commit
- [Phase ?]: Corrected exactly the 7 enumerated CLAUDE.md lines via scoped Edit calls; verified grep -c DbfToolsNet == 1 post-edit to prove no over-scrub occurred
- [Phase ?]: Added the PROJECT.md deletion-record row as a new table row rather than folding it into an existing row, keeping the D-03 record and D-04 supersession flips independently auditable
- [Phase ?]: Used the RESEARCH.md-drafted pwsh block verbatim for the pack-guard (Get-ChildItem -Filter *.nupkg); Task 1 empirically confirmed it does not over-match the .snupkg against this repo's real pack output.
- [Phase ?]: Hoisted only ImplicitUsings, Nullable, and LangVersion into Directory.Build.props -- all three were identically duplicated or missing-but-consistent across all four projects; TargetFramework(s) deliberately left untouched (net8.0 -> net10.0 ripple belongs to plan 05-03).
- [Phase ?]: IsPackable default-deny implemented as a Condition-guarded property in Directory.Build.props (not a per-project opt-out); DbfTools.csproj opts back in with an explicit IsPackable=true adjacent to IncludeSymbols/SymbolPackageFormat.
- [Phase ?]: coverlet.collector's net8.0 TFM Condition literal left untouched in this plan -- CPM relocates only the Version= attribute; the net8.0->net10.0 ripple is owned by plan 05-03.
- [Phase ?]: [Phase 05-03]: Removed the unused 8.0.x setup-dotnet entry from both CI jobs -- nothing in the solution targets net8.0 after Dbf2ClassGenerator/DbfToolsTests moved to net10.0.
- [Phase ?]: [Phase 05-03]: coverlet.collector 10.0.1 empirically confirmed to restore and collect coverage on net10.0 (75/75 net10.0 leg passed), closing D-09's should-verify item.
- [Phase ?]: [Phase 05-04]: BeforeTargets="Publish;PrepareForPublish" not just "Publish" -- BeforeTargets="Publish" alone let a trimmed exe reach Publish/ before the guard's Error fired (proven via -v:diag target ordering: Publish is the LAST target the publish pipeline runs).
- [Phase ?]: [Phase 05-04]: ProjectReference to DbfTools.csproj carries UndefineProperties="PublishTrimmed" so a CLI -p:PublishTrimmed=true global override doesn't trip the SDK's own NETSDK1124 on the referenced netstandard2.0 library before BanPublishTrimmed runs; effective at build time, not at NuGet's restore-time graph walk (documented residual nuance in 05-04-SUMMARY.md).
- [Phase ?]: [Phase 05-04]: FolderProfile.pubxml had never been tracked by git -- the blanket *.pubxml gitignore rule (written for ASP.NET web-deploy secrets) was silently swallowing it. Added a scoped negation rather than narrowing the blanket rule.
- [Phase ?]: [Phase 05-04]: New /Publish/ gitignore rule placed AFTER the pre-existing lowercase publish/ rule (last-match-wins) so git check-ignore -v reports the explicit rule, not the core.ignorecase-dependent accidental match.
- [Phase ?]: [Phase 05-05]: Used a synthetic DbfToolsTests/smoke.dbf (not sample.dbf) as DbfToCsv's EXE-smoke input -- sample.dbf's ASD Memo column makes ReadDataTable correctly throw DbfFormatException(UnsupportedFieldType).
- [Phase ?]: [Phase 05-05]: REPO-02/REPO-03 CI guard reuses the CONS-02 tri-state git-grep idiom verbatim in shape; proven non-vacuous by observing it fail on two deliberate violations (inline version, DbfTools PackageReference) before trusting it green.
- [Phase 06]: PKG-01..06 marked complete at the RED-first guard plan (06-01), matching Phase 4 04-01's precedent for CONS-02/CONS-03 -- the underlying facts are proven false by design and become genuinely true only after 06-03's fix lands
- [Phase 06]: REPO-04 guard restructured to accumulate-then-report instead of fail-fast-per-check, mirroring the existing TOOLS-02 trim-ban $failed-accumulator doctrine, so one CI run surfaces every independent failure reason (needed for Task 3's red-first evidence requirements)
- [Phase 06]: Retagged MinVer seed v0.0.1-alpha from origin/master's literal tip to the merge-base commit (cf1deea) after discovering the phase branch was not a descendant of that tip -- a tag there would have been invisible to MinVer when building this branch.
- [Phase 06]: Fixed a pre-existing ci.yml TOOLS-02 bug (GitHub Actions pwsh wrapper re-reading LASTEXITCODE from the last intentionally-failing dotnet publish call), unmasked once REPO-04 started passing and no longer halted the job first.
- [Phase ?]: [Phase 06] PackSmoke.csproj.template + Program.cs materialized at CI time restore DbfTools as a real net48 PackageReference from a cache-isolated throwaway feed, asserting exact ReadDbf<T>() field values via smoke.dbf; proven RED-then-GREEN in real CI runs (29421816889 -> 29422077921).
- [Phase ?]: [Phase 06-05]: release.yml calls ci.yml via workflow_call (secrets: inherit); publish job has needs: [call-ci] with deliberately NO if: key -- the entire CI-05 structural gate (D-13, D-14)
- [Phase ?]: [Phase 06-05]: CI-05 proven RED-FIRST with a real v0.0.0-redtest1 tag: call-ci=failure, publish=SKIPPED (observed, not reasoned about), nothing pushed to the feed (404 confirmed no package exists), tag deleted, scratch commit reverted byte-identical
- [Phase 06-07]: Outcome A (self-resolved): AUTH-02 real-feed restore passed on first attempt with read:packages-only PAT; no repo scope widening needed.
- [Phase 06-07]: Empirical README finding (06-08 quotes verbatim): a classic PAT with read:packages alone IS sufficient to restore from a private repository's GitHub Packages NuGet feed -- verified 2026-07-15 against jbailey2900/DbfTools, resolving RESEARCH.md Pitfall 5 in the negative.
- [Phase 06-07]: AUTH-01's curl -u validity check targets query?q=DbfTools (not index.json, which returns 200 for ANY credential) with a permanent bogus-credential 401 negative control on every CI run.
- [Phase 06]: [Phase 06-08]: README nuget.config template lifted verbatim from 06-07's AUTH-02 CI-job-local nuget.config so the README and the CI-proven pattern cannot drift.
- [Phase 06]: [Phase 06-08]: README auth section confirmed to ship inside the .nupkg by locally packing and inspecting the zip contents, not merely asserted from the PackageReadmeFile property.
- [Phase ?]: Quoted the real pre-deletion DbfToolsNet source (git show ae6ec18~1) verbatim for all before/after snippets in MIGRATION.md rather than paraphrasing, per D-02
- [Phase ?]: DbfFieldReader is documented as an internal implementation detail with no usage example, per finding #4 -- making it public is a library source change out of scope this phase.

### Hard Gates (do not violate)

1. **Phase 1 before everything.** The parser has zero meaningful coverage today. Refactoring a
   byte-level binary parser without a regression oracle is changing it blind.

2. **"Compiling is not proof."** netstandard2.0 builds clean against net48 and can still fail at
   runtime (facade assemblies, binding redirects). A net48 process must EXECUTE against it.

3. **Phase 3 gates Phase 4.** `DbfToolsNet` MUST NOT be deleted until the net48 smoke test is
   green in CI. It is the working fallback; a successful build is not authority to remove it.

4. **GitHub Packages versions are IMMUTABLE.** A prerelease-tag dry run MUST precede the real
   `v1.0.0` tag. A botched v1.0.0 can never be re-pushed under that number.

### Known Risks (from research/PITFALLS.md)

- Reflection-by-name column mapping fails SILENTLY (property not found → `continue`). Any rename
  during consolidation can desync it with no compile error. Phase 1 fixtures are the net.

- `PublishTrimmed=true` in `DbfToCsv/FolderProfile.pubxml` is dormant only because DbfToCsv uses
  the non-generic `DataTable` path — one refactor from silent data loss. Defused in Phase 5.

- GitHub Packages auth: classic PAT only (fine-grained PATs do not work); `GITHUB_TOKEN` cannot
  restore cross-repo; machine-encrypted `nuget.config` passwords do not work in CI.

- Removing exception swallowing turns a "quiet empty list" into a crash for consumers that never
  needed a try/catch. Documented as a breaking change in Phase 7 (DOCS-02).

### Todos

- None yet.

### Blockers

-

- Phase 3 Task 3 (apply rulesets/master.json to GitHub, prove direct push rejected) is DEFERRED to the orchestrator/user by explicit design -- COMPAT-03/CI-03 hard-gate enforcement is NOT yet a live fact. Must run BEFORE Phase 4 deletes DbfToolsNet.

### Carry-Forward from Phase 1

- ⚠️ **[Phase 7 / DOCS-02]** Defect B's fix is a **consumer-visible behavior change**. Crossbow
  silently read misaligned garbage for any Aloha column its model does not declare; it now reads
  every declared column correctly. This MUST appear in the migration notes.

- ✓ **[Phase 2 / API-04] Resolved in plan 02-04:** the unsupported-type-byte zero-byte read (Pin 4)
  is fixed. `DbfReader.cs`'s field-type switch now has a throwing `default:` arm; a declared property
  with an undecodable type byte throws `DbfFormatException` (`Reason == UnsupportedFieldType`) instead
  of silently misaligning every subsequent field. Every test in `KnownDefectsTests` now asserts correct
  behavior — the file's former pinned-bug/pinned-fix mix is fully resolved.

- ⚠️ **[Phase 2] Remaining known-defect-shaped items:** the `C`-field `Trim` divergence between the two
  reader paths (`ReadDbf<T>()` trims, `ReadDataTable()` does not) is pinned by design in
  `EdgeCaseTests.PaddedStringFields_*` and is NOT a defect this phase addresses — it is a documented
  behavioral difference between the two readers, not a bug.

- ✓ **Resolved in Phase 1:** the reflection-by-name silent-desync risk now has a regression net.
  It is what caught Defects A and B.

---

## Session Continuity

**Stopped at:** Completed 07-02-PLAN.md
**Resume file:** None

**Last session:** 2026-07-15T17:51:15.232Z

**Next action:** `/gsd-discuss-phase 2`

---
*State initialized: 2026-07-13 · Phase 1 completed 2026-07-13*

## Operator Next Steps

- Start the next milestone with /gsd-new-milestone
