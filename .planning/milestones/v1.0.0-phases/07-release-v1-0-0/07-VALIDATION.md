---
phase: 7
slug: release-v1-0-0
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
# audit-milestone §5.5 distinguishes NOT-VALIDATED (draft) from PARTIAL (validated + nyquist_compliant: false) (#2117)
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-07-15
---

# Phase 7 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | MSTest 4.3.2 (existing) + shell/CI assertions |
| **Config file** | none new — existing `DbfToolsTests` suite covers library behavior |
| **Quick run command** | `dotnet test DbfToolsTests/DbfToolsTests.csproj -f net10.0` |
| **Full suite command** | `dotnet test DbfToolsTests/DbfToolsTests.csproj` (net48 + net10.0) |
| **Estimated runtime** | ~30 seconds |

> **Nature of this phase:** Phase 7 is a *release-driving + documentation* phase. It adds no
> library source. Most requirements are validated by **pipeline execution** (tag → CI → publish)
> and **doc-accuracy assertions**, not new unit tests. The "automated command" for release
> requirements is the CI run the tag triggers; for docs it is source-grounded grep assertions
> that the documented API matches live signatures.

---

## Sampling Rate

- **After every task commit:** Run the relevant doc-accuracy grep / `dotnet build` for touched artifacts
- **After every plan wave:** Run `dotnet test DbfToolsTests/DbfToolsTests.csproj` (both TFMs) to confirm no regression
- **Before `/gsd-verify-work`:** rc pipeline green end-to-end AND both docs complete
- **Max feedback latency:** ~60 seconds (local); pipeline proof is CI-run-bound (minutes)

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 7-01-01 | 01 | 1 | DOCS-02 | — | N/A | doc-assert | `grep -q 'DbfToolsNet' MIGRATION.md && grep -q 'DbfFormatException' MIGRATION.md` | ❌ W0 | ⬜ pending |
| 7-02-01 | 02 | 1 | DOCS-01 | — | Documented API matches live source | doc-assert | `grep -q 'ReadDbf<' README.md && grep -q 'ReadDataTable' README.md` | ❌ W0 | ⬜ pending |
| 7-03-01 | 03 | 2 | CI-07, REL-01 | — | rc pipeline green before bare tag | pipeline | CI run on `v1.0.0-rc1` tag (all jobs green) | ❌ W0 | ⬜ pending |
| 7-03-02 | 03 | 2 | REL-02 | — | net48 clean-env restore+execute | pipeline+manual | `net48-smoke` AUTH-02 job green + README walkthrough pass | ❌ W0 | ⬜ pending |
| 7-03-03 | 03 | 3 | REL-01 | — | Immutable v1.0.0 tag cut only after go/no-go all-TRUE | pipeline | CI run on `v1.0.0` tag + feed lists `1.0.0` | ❌ W0 | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

*Existing infrastructure covers all phase requirements.* Phase 7 adds no library code and therefore
no new unit-test framework or fixtures. Validation is via existing `DbfToolsTests` (regression guard),
CI pipeline execution (release requirements), and doc-accuracy grep assertions (documentation
requirements). The planner should encode the grep/CI assertions above as each task's `<verify>`.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Fresh-machine README walkthrough (empty NuGet cache, no local DLL) restores + runs + prints correct field values | REL-02 (criterion 3/4) | CI materializes a csproj programmatically; it never tests a human following the README prose. Requires a clean environment a CI runner cannot fully simulate. | Follow README install + PAT-auth + usage on a clean machine/VM; confirm a net48 console prints correct parsed DBF values. |
| Irreversible `v1.0.0` tag decision (go/no-go all-TRUE) | REL-01 | The tag is immutable and cannot be un-pushed; the final human gate is a deliberate checklist sign-off, not an automated pass. | Verify every go/no-go item (D-08) is TRUE, then cut the bare tag on `master` HEAD after the docs PR merges. |

---

## Validation Sign-Off

- [ ] All tasks have `<verify>` (automated grep/CI) or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references (none — existing infra)
- [ ] No watch-mode flags
- [ ] Feedback latency < 60s (local) / CI-bound for pipeline proofs
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
