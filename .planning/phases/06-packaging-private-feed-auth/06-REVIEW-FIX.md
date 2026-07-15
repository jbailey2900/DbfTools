---
phase: 06-packaging-private-feed-auth
fixed_at: 2026-07-15T19:15:00Z
review_path: .planning/phases/06-packaging-private-feed-auth/06-REVIEW.md
iteration: 1
findings_in_scope: 6
fixed: 6
skipped: 0
status: all_fixed
---

# Phase 6: Code Review Fix Report

**Fixed at:** 2026-07-15T19:15:00Z
**Source review:** .planning/phases/06-packaging-private-feed-auth/06-REVIEW.md
**Iteration:** 1

**Summary:**
- Findings in scope: 6 (fix_scope = all — Critical + Warning + Info)
- Fixed: 6
- Skipped: 0

All work was done in an isolated git worktree and each fix committed atomically. No CI
guard was weakened and no test-count floor was changed (IN-03 was addressed with comments
only, per the hard constraint). Every workflow edit was validated for YAML well-formedness.

## Fixed Issues

### WR-01: PAT-validity gates hard-fail on any PR that cannot see repo secrets (fork / Dependabot)

**Files modified:** `.github/workflows/ci.yml`
**Commit:** 0a60d3f
**Applied fix:** Added an `if:` guard to both the AUTH-01 step (`test` job) and the AUTH-02
step (`net48-smoke` job) so the credential-dependent steps are skipped — not hard-failed — on
PRs that structurally cannot see repo secrets:
```yaml
if: >-
  github.actor != 'dependabot[bot]' &&
  (github.event_name != 'pull_request' ||
   github.event.pull_request.head.repo.full_name == github.repository)
```
Same-repo pushes/PRs still hit the existing empty-secret hard-fail in the `run:` body, so the
D-19 PAT-expiry redness doctrine is preserved for the case where an empty secret is a genuine
misconfiguration. The guard for same-repo runs was NOT removed.

**Note — requires human verification:** This changes CI gating logic. YAML is well-formed and
the expression is the standard fork-PR detection pattern, but its runtime behavior can only be
confirmed by an actual fork PR (should skip) and a same-repo push/PR (should still run) in CI.

### WR-02: PAT-validity `curl` calls have no timeout or retry

**Files modified:** `.github/workflows/ci.yml`
**Commit:** 60f33ac
**Applied fix:** Added `--max-time 20 --retry 3 --retry-connrefused` (and switched `-s` to
`-sS`) to both AUTH-01 curl invocations — the real-token probe and the bogus-credential
negative control. `--retry` only retries transient failures (connection errors + 408/429/5xx),
so a 200 (pass) or a 401 (expiry redness deliberately kept per D-19) is never retried. The
200/`totalHits` and 401 assertions were left unchanged.

### IN-01: read PAT is passed on the `curl` command line via `-u`

**Files modified:** `.github/workflows/ci.yml`
**Commit:** f3e4ff7
**Applied fix:** The real-token probe now feeds the credential to curl through a `--config -`
directive on stdin (`printf 'user = "jbailey2900:%s"\n' "$DBFTOOLS_READ_PAT" | curl ... --config -`)
instead of `-u` on the command line, so the token no longer appears in the process argument
list / `/proc/<pid>/cmdline`. `printf` is a bash builtin (no child process, no argv exposure).
The token remains sourced from `env:` (never a `${{ }}` interpolation). Basic-auth semantics are
preserved (the `user` config directive is equivalent to `-u`), avoiding a switch to Bearer that
could change endpoint behavior. Verified locally that curl parses the stdin `user` directive
and completes the request. The bogus-credential negative control keeps `-u 'bogus:alsobogus'`
on argv since those credentials are non-sensitive.

### IN-02: `GITHUB_TOKEN` is string-interpolated into the push command rather than passed via `env`

**Files modified:** `.github/workflows/release.yml`
**Commit:** 54dfdbe
**Applied fix:** The `dotnet nuget push` step now routes the token through
`env: NUGET_AUTH_TOKEN: ${{ secrets.GITHUB_TOKEN }}` and references `--api-key "$NUGET_AUTH_TOKEN"`,
matching the AUTH-01/AUTH-02 convention and keeping the token off the rendered command line.
No functional change.

### IN-03: net10.0 floor (77) and net48 floor (71) diverge without an in-file explanation

**Files modified:** `.github/workflows/ci.yml`
**Commit:** 58836b7
**Applied fix:** Added an explanatory comment at BOTH floors documenting that the two numbers
are intentionally per-TFM counts (different scopes — net10.0 runs `DbfTools.CI.slnf`, net48 runs
`DbfToolsTests.csproj` — plus framework-gated `#if NET` tests), that they must NOT be reconciled
to a single value, and that a future maintainer should re-count the affected leg against a
Release TRX rather than equalizing them. **Neither floor number was changed** (`FLOOR=77` and
`$FLOOR = 71` remain exactly as before — verified post-edit), per the hard constraint.

### IN-04: the pushed release artifact is a different build than the one REPO-04 inspects

**Files modified:** `.github/workflows/release.yml`
**Commit:** 687b5a6
**Applied fix:** Added a comment at the `dotnet pack` step documenting that the pushed artifact
is a separate build from the one REPO-04's 7-check guard inspects, that this split is safe only
because `ContinuousIntegrationBuild` makes the two builds byte-identical for the same tagged
commit, and what to do if build determinism ever regresses. No logic change.

---

_Fixed: 2026-07-15T19:15:00Z_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
