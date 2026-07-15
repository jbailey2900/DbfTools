# Phase 7: Release v1.0.0 - Context

**Gathered:** 2026-07-15
**Status:** Ready for planning

<domain>
## Phase Boundary

Cut `v1.0.0` and prove it. Drive the full release pipeline (build → test → pack →
pack-smoke → publish) with a **prerelease `-rc` tag first**, then cut the **irreversible**
`v1.0.0` tag, and finish the two remaining docs so the Crossbow cutover can be executed from
documents alone.

Requirements: **CI-07, REL-01, REL-02, DOCS-01, DOCS-02.**

**In scope:** the prerelease dry-run tag (`v1.0.0-rc1`), the bare `v1.0.0` tag, the
definition-of-done proof (net48 clean-environment restore + execute), the README's
"what is this" + usage content, and a standalone migration note.

**Out of scope (already built in Phase 6, or belongs elsewhere):** the release pipeline
itself, MinVer versioning, the net48 pack-smoke + cache-isolated real-feed restore proof,
the README install/PAT-auth section (all Phase 6). The **Crossbow cutover** is a different
repo and NOT part of this milestone. No library source change. No GitHub Release page
(judged scope creep in Phase 6, D-14/D-17).

</domain>

<decisions>
## Implementation Decisions

### Migration note (DOCS-02)
- **D-01: Standalone `MIGRATION.md` at repo root.** Not a README section, not a CHANGELOG.
  The roadmap requires the Crossbow cutover to be executable "from the document alone," so a
  focused, linkable standalone doc is the deliverable; the README stays about install + usage.
- **D-02: Include before/after code snippets** for the cutover (not just prose).
- **D-03: Breaking-change list is already enumerated in `.planning/STATE.md`** — namespace
  `DbfToolsNet` → `DbfTools`, `ArrayList` → `List<FieldDescriptor>`, exceptions now propagate
  (parse failures throw `DbfFormatException` instead of empty-collection/silent). STATE.md
  also flags two **correctness corrections that MUST appear in the migration note**: Defect A
  (`'T'`-field case) and Defect B (unmapped-column cursor desync) — the old obfuscated DLL
  silently misread these; the new library reads them correctly. A consumer relying on the old
  (wrong) behavior needs to know the values will change.

### README usage (DOCS-01)
- **D-04: Full API tour** (user chose this over the tighter default). Cover:
  1. A "what is this library" intro paragraph (currently the README opens straight into
     install with no framing).
  2. `DbfReader.ReadDbf<T>(path)` — the primary generic-mapping path (what Crossbow calls).
  3. `DbfReader.ReadDataTable(...)` — the ADO.NET DataTable path.
  4. `DbfFieldReader` — the schema/min-max statistics path.
  5. The error contract: malformed input throws `DbfFormatException` (with `DbfFormatReason`
     + byte `Offset`); a valid zero-record file returns an empty list, not an error.
- **D-05: Document the known `C`-field trim divergence.** `ReadDbf<T>()` trims padded string
  fields; `ReadDataTable()` does not. This is pinned **by design** in Phase 2
  (`EdgeCaseTests.PaddedStringFields_*`), not a bug — but a full API tour must call it out so
  a consumer choosing between the two paths isn't surprised.

### Definition-of-done proof (REL-02)
- **D-06: CI automated proof + one manual README walkthrough.** The existing CI job proves the
  *package* works (cache-isolated net48 restore + execute from the real private feed, AUTH-02).
  That is the structural, reproducible proof and it stands. Add ONE manual fresh-machine pass
  that follows the README prose end-to-end — because CI materializes a csproj and never tests
  *a human following the docs*, which is exactly roadmap criterion 4. Two different claims:
  CI proves the package; the manual pass proves the docs.

### rc → v1.0.0 gate (CI-07 / REL-01)
- **D-07: `v1.0.0-rc1` first, gated by a written go/no-go checklist**, then the irreversible
  `v1.0.0` tag. GitHub Packages versions are immutable — a botched `v1.0.0` can never be
  re-pushed under that number, so the tag is the one truly irreversible step and gets an
  explicit checklist, consistent with this repo's structural-gate doctrine (not vibes).
  Iterate `rc2`, `rc3`… only if a prior rc fails.
- **D-08: The go/no-go checklist must assert (at minimum).** rc pipeline green end-to-end;
  rc package listed on the feed; net48 clean-environment restore + execute succeeded (CI +
  manual); README usage complete; `MIGRATION.md` complete. Only when all are TRUE is the bare
  tag cut.
- **D-09: Clean up throwaway prereleases after `v1.0.0` is confirmed** — delete the
  `0.0.1-packtest` package (from Phase 6) and the `v1.0.0-rc*` prereleases from the feed to
  keep it clean. Low-stakes; deletion is allowed even though versions are immutable.

### Claude's Discretion
- Exact rc tag string (`v1.0.0-rc1` vs `-rc.1` etc.) and MinVer's rendering of it — planner/
  researcher confirms against MinVer's actual output.
- Precise README section ordering and prose — subject to D-04's required coverage.
- Whether the go/no-go checklist lives in the phase docs, a PR body, or an issue — the planner
  picks the home; the *content* (D-08) is what's locked.

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Requirements & roadmap
- `.planning/ROADMAP.md` §"Phase 7: Release v1.0.0" — goal, the 5 success criteria (esp.
  criterion 3 = definition of done, criterion 4 = README-followable-on-fresh-machine).
- `.planning/REQUIREMENTS.md` — CI-07, REL-01, REL-02, DOCS-01, DOCS-02.

### Migration-note source material (DOCS-02)
- `.planning/STATE.md` — the authoritative, already-written enumeration of breaking changes
  and the two correctness corrections (Defect A `'T'`-field, Defect B unmapped-column desync)
  that MUST be documented. This is the primary input for `MIGRATION.md`.

### Release pipeline (already built — Phase 6)
- `.github/workflows/release.yml` — tag-triggered (`v*`), calls `ci.yml` as a reusable
  workflow, publish job gated `needs: [call-ci]`, packs by explicit project path, pre-push
  assertion, pushes to GitHub Packages. Do NOT add an `if:` to the publish job (defeats CI-05).
- `.github/workflows/ci.yml` — the `net48-smoke` job: pack-smoke (COMPAT-04) + the AUTH-02
  cache-isolated real-feed net48 restore+execute proof (~lines 945–1197). This IS the automated
  DoD proof referenced in D-06.
- `.planning/phases/06-release*/06-CONTEXT.md` — Phase 6 decisions (MinVer/D-01, `fetch-depth: 0`
  fail-open trap/D-02, reshaped REPO-04 guard/D-03, embedded-PDB/D-04, SourceLink/D-05).

### Docs being edited
- `README.md` — already has install + PAT-auth (§1–7); Phase 7 ADDS the intro + usage tour (D-04).

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- The `net48-smoke` job in `ci.yml` already restores + runs the packed nupkg as a net48
  consumer from an isolated cache and the real feed — reuse this as the REL-02 automated proof
  rather than building anything new.
- `release.yml` already handles the entire tag → pack → publish flow; Phase 7 *drives* it with
  tags, it does not modify the pipeline.

### Established Patterns
- **Structural gates over reasoning** — every irreversible/critical step in this repo has a
  positive control (regex sentinels, TRX floors, pre-push assertions). The v1.0.0 go/no-go
  checklist (D-07/D-08) is the human-facing instance of the same doctrine.
- **Fail-open is the enemy** — MinVer without `fetch-depth: 0` silently emits `0.0.0`. The
  release/CI guards already catch this; the rc dry run is what actually exercises it live.

### Integration Points
- Usage examples in the README must match the real public API in `DbfTools/DbfReader.cs`,
  `DbfTools/DtDbfReader.cs` (DataTable partial), and `DbfTools/DbfFieldReader.cs` — verify
  signatures against source, don't invent them.
- `MIGRATION.md` maps old `DbfToolsNet` symbols → new `DbfTools` symbols for the Crossbow repo.

</code_context>

<specifics>
## Specific Ideas

- README usage is a **full API tour** (D-04), explicitly broader than a minimal quickstart —
  the user upgraded this from the recommended tighter option.
- The DoD is deliberately **two proofs of two different things** (D-06): CI proves the package
  restores+runs; a manual walkthrough proves the README is followable.

</specifics>

<deferred>
## Deferred Ideas

- **Crossbow cutover** — updating Crossbow to consume `DbfTools 1.0.0` via `PackageReference`
  and executing the namespace/API migration. Different repo, explicitly out of this milestone.
  `MIGRATION.md` (D-01) is the artifact that enables it, but performing it is not Phase 7 work.
- **GitHub Release page** (`gh release create`) — judged scope creep in Phase 6 (D-14/D-17);
  the definition of done is a restorable, runnable package, not a Release page. Left deferred.

None else — discussion stayed within phase scope.

</deferred>

---

*Phase: 7-Release v1.0.0*
*Context gathered: 2026-07-15*
