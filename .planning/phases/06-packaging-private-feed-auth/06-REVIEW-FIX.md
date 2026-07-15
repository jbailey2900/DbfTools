---
phase: 06-packaging-private-feed-auth
fixed_at: 2026-07-15T18:30:00Z
review_path: .planning/phases/06-packaging-private-feed-auth/06-REVIEW.md
iteration: 1
findings_in_scope: 1
fixed: 1
skipped: 0
status: all_fixed
---

# Phase 6: Code Review Fix Report

**Fixed at:** 2026-07-15T18:30:00Z
**Source review:** .planning/phases/06-packaging-private-feed-auth/06-REVIEW.md
**Iteration:** 1

**Summary:**
- Findings in scope: 1 (WR-01 — Critical + Warning tier; the 4 Info findings were out of scope)
- Fixed: 1
- Skipped: 0

## Fixed Issues

### WR-01: `secrets: inherit` forwards every repository secret to the reusable workflow

**Files modified:** `.github/workflows/release.yml`, `.github/workflows/ci.yml`
**Commit:** 0b332c9
**Applied fix:** Replaced `secrets: inherit` on the `call-ci` job in `release.yml` with an explicit
least-privilege forward of only the consumed secret:

```yaml
call-ci:
  uses: ./.github/workflows/ci.yml
  secrets:
    DBFTOOLS_READ_PAT: ${{ secrets.DBFTOOLS_READ_PAT }}
```

Declared the matching secret input under the `workflow_call` trigger in `ci.yml` so the explicit
pass is wired correctly and a missing PAT fails loudly at call time:

```yaml
workflow_call:
  secrets:
    DBFTOOLS_READ_PAT:
      required: true
```

Also corrected the inaccurate inline comment in `release.yml` that asserted `secrets: inherit` was
"REQUIRED" — it is not; a reusable workflow can receive individually named secrets. The revised
comment explains the least-privilege rationale, notes that `GITHUB_TOKEN` is provided to called
workflows automatically (and therefore is neither forwarded nor declared), and cross-references the
new `on.workflow_call.secrets` declaration in `ci.yml`.

No unrelated steps, job ids, guards, or test-count floors were touched. Both files were validated as
well-formed YAML after the edit (`yaml.safe_load`).

---

_Fixed: 2026-07-15T18:30:00Z_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
