# Phase 7: Release v1.0.0 - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-07-15
**Phase:** 7-Release v1.0.0
**Areas discussed:** Migration note home, README usage depth, Definition-of-done proof, rc → v1.0.0 gate

---

## Migration note home (DOCS-02)

| Option | Description | Selected |
|--------|-------------|----------|
| Standalone MIGRATION.md | Root-level doc with namespace/ArrayList/exception changes + Crossbow before/after snippets | ✓ |
| Section in README | Fold migration into README; one file, at the cost of bloat | |
| CHANGELOG.md | Conventional changelog format, release-indexed | |

**User's choice:** Standalone MIGRATION.md (recommended).
**Notes:** Roadmap requires the Crossbow cutover to be executable "from the document alone," so a focused standalone doc is the deliverable. Breaking-change source material already enumerated in STATE.md, including the Defect A/B correctness corrections that MUST be documented.

---

## README usage depth (DOCS-01)

| Option | Description | Selected |
|--------|-------------|----------|
| Fuller-but-tight tour | Intro + ReadDbf<T> + brief DataTable mention + throw-on-malformed contract | |
| Minimal quickstart | Intro + a single ReadDbf<T> snippet | |
| Full API tour | ReadDbf<T>, ReadDataTable, and DbfFieldReader stats path in depth | ✓ |

**User's choice:** Full API tour (upgraded from the recommended tighter option).
**Notes:** Claude folded in an additional required item without re-asking — the known `C`-field trim divergence (`ReadDbf<T>()` trims, `ReadDataTable()` does not; pinned by design in Phase 2) must be documented so consumers choosing between paths aren't surprised.

---

## Definition-of-done proof (REL-02)

| Option | Description | Selected |
|--------|-------------|----------|
| CI proof + manual README pass | CI cache-isolated net48 restore+run is structural proof; add one manual fresh-machine README walkthrough | ✓ |
| CI automated proof only | Treat green CI on the tag (AUTH-02) as sufficient | |
| Manual fresh-machine only | Genuine clean-box test as the DoD; lean less on CI | |

**User's choice:** CI proof + manual README pass (recommended).
**Notes:** Two proofs of two different claims — CI proves the *package* restores+runs (reproducible, can't rot); the manual pass proves the *README* is followable by a human (roadmap criterion 4), which CI structurally can't test since it materializes a csproj.

---

## rc → v1.0.0 gate (CI-07 / REL-01)

| Option | Description | Selected |
|--------|-------------|----------|
| rc1 + go/no-go checklist + cleanup | Written checklist before tagging; iterate rc2+ only on failure; delete 0.0.1-packtest and rc prereleases after v1.0.0 confirmed | ✓ |
| rc1 + checklist, keep prereleases | Same gate, leave throwaway/rc packages as historical record | |
| Single rc, tag immediately | If rc1 green + restore proven, cut v1.0.0 with no formal checklist | |

**User's choice:** rc1 + go/no-go checklist + cleanup (recommended).
**Notes:** GitHub Packages versions are immutable — the bare v1.0.0 tag is the one truly irreversible step, so it gets an explicit structural checklist consistent with repo doctrine. Cleanup deletes the Phase 6 `0.0.1-packtest` and the rc prereleases after v1.0.0 is confirmed.

---

## Claude's Discretion

- Exact rc tag string and MinVer's rendering of it (confirm against MinVer output).
- Precise README section ordering/prose (subject to full-API-tour coverage).
- Home of the go/no-go checklist (phase docs / PR body / issue) — content is locked, location is open.

## Deferred Ideas

- **Crossbow cutover** — different repo, out of milestone. MIGRATION.md enables it; performing it is not Phase 7.
- **GitHub Release page** (`gh release create`) — judged scope creep in Phase 6; left deferred.
