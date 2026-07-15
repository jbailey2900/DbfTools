---
phase: 06-packaging-private-feed-auth
reviewed: 2026-07-15T18:00:00Z
depth: standard
files_reviewed: 6
files_reviewed_list:
  - .github/workflows/ci.yml
  - .github/workflows/release.yml
  - DbfTools/DbfTools.csproj
  - DbfToolsTests/SmokeFixtureTests.cs
  - PackSmoke/PackSmoke.csproj.template
  - PackSmoke/Program.cs
findings:
  critical: 0
  warning: 1
  info: 4
  total: 5
status: issues_found
---

# Phase 6: Code Review Report

**Reviewed:** 2026-07-15T18:00:00Z
**Depth:** standard
**Files Reviewed:** 6
**Status:** issues_found

## Summary

Adversarial review of the six source files that ship DbfTools as a versioned NuGet package on
a private GitHub Packages feed: both GitHub Actions workflows, the packable library `.csproj`,
the pack-smoke consumer rig (template + `Program.cs`), and the smoke-fixture tests.

This is unusually defensive infrastructure. The workflows are saturated with self-testing guards
(bidirectional regex sentinels, tri-state `git grep` handling, independent `minver-cli`
cross-checks, anti-false-green TRX floors, an embedded-PDB `/_/` determinism probe, negative
credential controls). I actively tried to break each guard and could not find a false-green hole
in them. No BLOCKER/Critical defects were found: no injection sink takes attacker-controlled
input, no secret is written to disk or printed to logs, the packaging invariants (netstandard2.0,
zero package dependencies via `MinVer PrivateAssets="all"`, CPM with no inline `Version=`, single
packable project, embedded PDB / no `.snupkg`) all hold, and the trim/AOT ban is proven
fail-closed.

The findings below are one least-privilege hardening item (secret scope on the reusable-workflow
call) plus four INFO-level observations about credential handling ergonomics, an unexplained
test-floor divergence, and a build-provenance nuance in the release path. None block shipping.

Adversarial note on scope limits: correctness of the packaged binary rests on the *builders* this
review does not cover — `DbfFileBuilder` (drives `SmokeFixtureTests` and the `smoke.dbf`
tamper-evidence pin) and `Directory.Build.props` / `Directory.Packages.props` (which supply the
`BanPublishTrimmed` target, the `MinVer` version pin, and `ContinuousIntegrationBuild`). Those are
out of this file set. Several guards reviewed here are only as strong as those inputs; they were
taken as ground truth per the phase's own CI evidence.

## Warnings

### WR-01: `secrets: inherit` forwards every repository secret to the reusable workflow

**File:** `.github/workflows/release.yml:18-20`
**Issue:** `release.yml` calls `ci.yml` as a reusable workflow with `secrets: inherit`, which
passes the *entire* secret set of the repository into the called workflow. The called workflow
only consumes `DBFTOOLS_READ_PAT` (AUTH-01/AUTH-02) and the automatic `GITHUB_TOKEN`. `inherit`
is broader than least-privilege requires: any secret added to the repo in the future is
automatically exposed to every step of `ci.yml`, including the third-party `minver-cli` tool
invocation that the phase's own threat register (`T-06-03`) explicitly flags as running
third-party code in a required check. The inline comment asserts `inherit` is "REQUIRED," but
that is not accurate — a reusable workflow can receive individually named secrets. Blast radius
today is low (same-repo, single-maintainer, trusted callee), which is why this is a WARNING and
not a Critical, but the posture is looser than it needs to be.
**Fix:** Forward only the secret actually needed, and add the matching `secrets:` input to the
top of `ci.yml`:
```yaml
# release.yml
call-ci:
  uses: ./.github/workflows/ci.yml
  secrets:
    DBFTOOLS_READ_PAT: ${{ secrets.DBFTOOLS_READ_PAT }}
```
```yaml
# ci.yml (workflow_call trigger)
on:
  workflow_call:
    secrets:
      DBFTOOLS_READ_PAT:
        required: true
```
(`GITHUB_TOKEN` is provided automatically to called workflows and does not need forwarding.)

## Info

### IN-01: read PAT is passed on the `curl` command line via `-u`

**File:** `.github/workflows/ci.yml:77`
**Issue:** AUTH-01 authenticates with `curl -s -w '...' -u "jbailey2900:${DBFTOOLS_READ_PAT}" "$URL"`.
The token is expanded into a process argument, so it is visible to anything that can read the
process table / `/proc/<pid>/cmdline` for the lifetime of the request. On single-tenant ephemeral
GitHub-hosted runners this is low risk, and the token is correctly sourced from `env:` (not a
`${{ }}` string interpolation) and is never printed — the error branch deliberately prints only
the search-response body, not credentials. Still, argument-list exposure is avoidable.
**Fix:** Feed the credential to curl off the argument list, e.g. `--user "jbailey2900:$DBFTOOLS_READ_PAT"`
is the same exposure; prefer `-H "Authorization: Bearer $DBFTOOLS_READ_PAT"` written via a
`--config`/stdin file, or `curl --netrc-file <(printf 'machine nuget.pkg.github.com login jbailey2900 password %s\n' "$DBFTOOLS_READ_PAT")`. Optional hardening only.

### IN-02: `GITHUB_TOKEN` is string-interpolated into the push command instead of passed via `env`

**File:** `.github/workflows/release.yml:97-101`
**Issue:** The `dotnet nuget push` step embeds `--api-key ${{ secrets.GITHUB_TOKEN }}` directly in
the `run:` script. This is the canonical documented pattern and GitHub masks the value in logs, so
there is no injection risk (the value is not attacker-controlled). For consistency with AUTH-01/
AUTH-02 — which correctly route secrets through an `env:` block rather than template interpolation —
and to keep the token off the rendered command line, this could use the same convention.
**Fix:**
```yaml
- name: Push to GitHub Packages
  env:
    NUGET_AUTH_TOKEN: ${{ secrets.GITHUB_TOKEN }}
  run: >
    dotnet nuget push artifacts/release/*.nupkg
    --api-key "$NUGET_AUTH_TOKEN"
    --source https://nuget.pkg.github.com/jbailey2900/index.json
```

### IN-03: net10.0 anti-false-green floor (77) and net48 floor (71) diverge without an in-file explanation

**File:** `.github/workflows/ci.yml:132` (FLOOR=77) and `.github/workflows/ci.yml:880` ($FLOOR = 71)
**Issue:** `DbfToolsTests` multi-targets net48 + net10.0 from one source tree, yet the two
anti-false-green gates assert different floors (77 vs 71). A six-test gap implies six
framework-conditional tests (e.g. `#if NET`), which is legitimate — but neither comment states
*why* the counts differ, so a future maintainer reconciling them could "fix" the apparent
mismatch by lowering 77 to 71 (silently un-covering six net10 tests) or raising 71 to 77 (turning
the net48 gate permanently red). The WR-01 comment blocks in these steps are otherwise meticulous
about justifying every constant; this divergence is the one that most needs a one-line rationale
and does not have one.
**Fix:** Add a comment at one or both floors noting the intended delta, e.g.
`# net10.0 runs 6 framework-gated tests absent on net48 (see #if NET ... in <file>); the floors are intentionally not equal.`

### IN-04: the pushed release artifact is a different build than the one REPO-04 inspects

**File:** `.github/workflows/release.yml:62-63` vs `.github/workflows/ci.yml:590-817`
**Issue:** The 7-check REPO-04 package-correctness guard (nuspec metadata, zip layout, embedded
PDB `/_/` determinism, `minver-cli` cross-check) runs in `net48-smoke` against a *solution* pack
into `artifacts/packguard`. The artifact actually pushed to the immutable feed is a *separate*,
freshly built project pack produced by the `publish` job (`dotnet pack DbfTools/DbfTools.csproj`,
no `--no-build`), validated only by the lighter pre-push assertion (1 `.nupkg`, 0 `.snupkg`, no
`0.0.0`). The design explicitly splits detection (REPO-04, solution) from containment (release,
project path, per the D-16 comments), and deterministic builds on the same tagged commit should
make the two byte-identical — but the thorough guard never inspects the exact bytes that ship.
This is a provenance nuance, not a defect; determinism (`ContinuousIntegrationBuild`) is what
makes it safe. Worth being aware of if determinism ever regresses.
**Fix:** Optional. Either pack once and have the release job consume that same artifact, or add the
embedded-PDB/nuspec subset of the REPO-04 checks to the `publish` job's pre-push assertion so the
exact shipped bytes are validated, not a determinism-equivalent sibling.

---

_Reviewed: 2026-07-15T18:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
