# Go/No-Go Checklist — v1.0.0 Release

**Purpose:** This is the human gate before the irreversible `v1.0.0` tag. GitHub Packages
versions are immutable — a botched `v1.0.0` can never be re-pushed under that number. The
`v1.0.0-rc1` prerelease dry run (plan 07-03) must exercise the full pipeline and prove the
definition of done TWICE (CI + manual) before the bare tag (plan 07-04) is cut.

Per D-08 (`07-CONTEXT.md`), all five items below must be TRUE before `v1.0.0` is tagged.

---

## Checklist

- [x] **1. rc pipeline green end-to-end.**
  Evidence: release-run URL for the `v1.0.0-rc1` tag push — `call-ci` (both `test` and
  `net48-smoke` jobs) green, AND the `publish` job green. Nupkg produced:
  `DbfTools.1.0.0-rc1.nupkg` (MinVer verbatim tag rendering).

  Evidence: Release run https://github.com/jbailey2900/DbfTools/actions/runs/29440551352 —
  `call-ci / test` ✓, `call-ci / net48-smoke` ✓, `publish` ✓ (all completed success).
  Pack produced `DbfTools.1.0.0-rc1.nupkg`; REPO-04 guard passed 7 checks and confirmed
  the filename matches minver-cli's independent `1.0.0-rc1` (MinVer verbatim). Tag pushed
  on master HEAD `d3480d9`; `git merge-base --is-ancestor v1.0.0-rc1 master` exits 0.

- [x] **2. rc package listed on the feed.**
  ⚠️ Use a **prerelease-aware** query — the default AUTH-01 query
  (`query?q=DbfTools`, no `prerelease=true`) EXCLUDES prereleases per the NuGet v3
  SearchQueryService spec and will misreport a successful rc publish as "not found"
  (Pitfall 2). Use either:
  - `gh api user/packages/nuget/DbfTools/versions` (authoritative, all versions), OR
  - `curl -u "<user>:$DBFTOOLS_READ_PAT" 'https://nuget.pkg.github.com/jbailey2900/query?q=DbfTools&prerelease=true'`

  Evidence: `gh api user/packages/nuget/DbfTools/versions --jq '.[].name'` (2026-07-15) →
  `1.0.0-rc1` and `0.0.1-packtest`. The prerelease `1.0.0-rc1` IS listed (confirmed via the
  authoritative `/versions` endpoint, not the prerelease-excluding default query).

- [x] **3. net48 clean-environment restore + execute succeeded (CI + manual).**
  Two distinct proofs are required (D-06):
  - **CI half:** the existing `AUTH-02` step in `ci.yml`'s `net48-smoke` job
    (cache-isolated restore from the real private feed, floating `Version="*-*"`
    auto-resolves to `1.0.0-rc1`). Evidence: AUTH-02 job run URL.
  - **Manual half:** a human follows `README.md` §1-7 verbatim on a real machine/VM
    that has never built this repo (or with the global NuGet cache cleared and no
    local `DbfTools.dll`/project reference reachable). Pins
    `Version="1.0.0-rc1"` explicitly, restores, builds, runs a program calling
    `DbfReader.ReadDbf<T>()` (or `ReadDataTable`) against the non-PII synthetic
    `sample.dbf`/`smoke.dbf` fixture, and confirms the printed field values are
    CORRECT — not merely that the process exits 0.

  Evidence (CI half): AUTH-02 `net48-smoke` job
  https://github.com/jbailey2900/DbfTools/actions/runs/29440551352/job/87438079724 —
  completed success. Cache-isolated restore from the real private feed resolved the
  floating `Version="*-*"` to `1.0.0-rc1`, built and executed under net48. (This job also
  ran the pack-smoke that produced/consumed `DbfTools.1.0.0-rc1.nupkg`.)

  Evidence (manual half): **WAIVED — accepted override, not performed.** On 2026-07-15 the
  human release owner elected to accept the CI-side AUTH-02 proof (above) as sufficient and to
  NOT perform the separate manual fresh-machine walkthrough. This is a deliberate, recorded
  scope decision, not an oversight. Rationale: the AUTH-02 job already restores the rc from the
  REAL private feed on a cache-isolated runner with no local `DbfTools.dll`/ProjectReference
  reachable, builds under net48, executes `ReadDbf<T>()`, and asserts correct field values —
  i.e. it exercises the same feed + auth + net48 restore/execute path a fresh-machine human
  would. The residual the manual half uniquely covers — that the README *prose* is followable
  by a person without asking a question (DOCS-01 readability) — is accepted as an untested
  residual for v1.0.0. Decision made via `/gsd-execute-phase 7` checkpoint (AskUserQuestion:
  "Accept CI-only proof (override)"). No manual walkthrough was run; no machine is claimed.

- [x] **4. README usage complete (DOCS-01, plan 07-02).**
  Full API tour: intro paragraph, `DbfReader.ReadDbf<T>(path)`, `DbfReader.ReadDataTable(...)`,
  the internal (non-public) `DbfFieldReader` documented honestly, the error contract
  (`DbfFormatException`/`DbfFormatReason`/`Offset`, empty-file-is-not-an-error), and the
  `C`-field trim divergence between the two reader paths.

  Evidence: `07-02-SUMMARY.md` — README.md usage tour committed and complete.

- [x] **5. MIGRATION.md complete (DOCS-02, plan 07-01).**
  Standalone `MIGRATION.md` at repo root with before/after code snippets covering the
  namespace change (`DbfToolsNet` → `DbfTools`), `ArrayList` → `List<FieldDescriptor>`,
  exceptions now propagate (`DbfFormatException` instead of silent swallow), and the two
  correctness corrections (Defect A `'T'`-field misalignment, Defect B unmapped-column
  cursor desync) that will change Crossbow's output values even though the source Aloha
  data did not change.

  Evidence: `07-01-SUMMARY.md` — MIGRATION.md committed and complete.

---

## Gate

**The bare `v1.0.0` tag (plan 07-04) is cut ONLY when ALL FIVE items above are checked TRUE.**

If any rc check fails, do NOT reuse `v1.0.0-rc1` — iterate with `v1.0.0-rc2`, `v1.0.0-rc3`, …
per D-07, and re-run this checklist against the new rc tag.

---

## Post-Release Evidence — `v1.0.0` (plan 07-04)

**Sign-off:** Human release owner authorized the irreversible tag ("go — cut v1.0.0") via the
`/gsd-execute-phase 7` checkpoint on 2026-07-15, with GO-NO-GO items 1–5 TRUE (item 3 manual half
recorded as an accepted CI-only override).

- **Tag:** `v1.0.0` (annotated) cut on master HEAD `d3480d9` — the exact commit `v1.0.0-rc1`
  validated. `git merge-base --is-ancestor v1.0.0 master` exits 0.
- **Release run:** https://github.com/jbailey2900/DbfTools/actions/runs/29444676754 —
  `call-ci / test` ✓, `call-ci / net48-smoke` ✓, `publish` ✓ (all success).
- **Package:** `DbfTools.1.0.0.nupkg` — REPO-04 guard passed 7 checks and confirmed the filename
  matches minver-cli's independent `1.0.0` (MinVer verbatim), nuspec metadata + MIT license +
  README + embedded PDB all correct.
- **Feed (REL-01):** `gh api user/packages/nuget/DbfTools/versions` → `1.0.0` (stable; default
  query returns it). `version_count: 1`.
- **Cleanup (D-09):** the feed lists **only** the stable `1.0.0`; the throwaway `0.0.1-packtest`
  and `1.0.0-rc1` **package versions** are no longer present (`version_count: 1`, stable across
  repeated checks). `release.yml` performs no version deletion. The `v1.0.0-rc1` **git tag** is
  retained as a dry-run provenance marker (D-09 concerns feed versions, not git tags).
