---
phase: 06-packaging-private-feed-auth
reviewed: 2026-07-15T18:30:00Z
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
  warning: 2
  info: 4
  total: 6
status: issues_found
---

# Phase 6: Code Review Report

**Reviewed:** 2026-07-15T18:30:00Z
**Depth:** standard
**Status:** issues_found

## Summary

Fresh adversarial re-review of the six source files that ship DbfTools as a versioned NuGet
package on a private GitHub Packages feed: both GitHub Actions workflows, the packable library
`.csproj`, the pack-smoke net48 consumer rig (template + `Program.cs`), and the smoke-fixture
pin tests.

**Prior WR-01 (`secrets: inherit`) is fixed, and the fix is sound.** `release.yml` now forwards
only `DBFTOOLS_READ_PAT` explicitly (`release.yml:23-26`), and `ci.yml` declares that secret
under `on.workflow_call.secrets` with `required: true` (`ci.yml:24-27`). The wiring is
internally consistent: the reusable-workflow call names exactly the one secret the callee
consumes (least privilege), `required: true` converts a missing PAT into a loud call-time error
instead of a silent red deep inside AUTH-01/AUTH-02, and `GITHUB_TOKEN` is correctly left
undeclared (auto-provided to called workflows). That finding is resolved and is not re-raised
below.

This is unusually defensive infrastructure — bidirectional regex sentinels, tri-state `git grep`
handling, an independent `minver-cli` version cross-check, anti-false-green TRX floors, an
embedded-PDB `/_/` determinism probe, and a network negative control. I tried to break each guard
and found no false-green hole. No BLOCKER/Critical defect exists: no injection sink takes
attacker-controlled input, no secret is written to disk or printed to logs, no untrusted
`${{ github.event.* }}` value reaches a `run:` block (no script-injection surface), the packaging
invariants all hold (netstandard2.0, zero package deps via `MinVer PrivateAssets="all"`, CPM with
no inline `Version=`, single packable project, embedded PDB / no `.snupkg`), and the trim/AOT ban
is proven fail-closed. The `pull_request` (not `pull_request_target`) trigger keeps fork code from
ever seeing secrets.

The two new warnings concern operability of the *required* CI gates — not the correctness of the
shipped package. Four INFO items carry over from the prior review (still valid) and cover
credential-handling ergonomics, a test-floor divergence, and a release-path provenance nuance.

Scope limit (adversarial note): correctness of several guards rests on inputs outside this file
set — `DbfFileBuilder` (drives `SmokeFixtureTests` and the `smoke.dbf` tamper-evidence pin) and
`Directory.Build.props` / `Directory.Packages.props` (the `BanPublishTrimmed` target, the `MinVer`
pin, `ContinuousIntegrationBuild`). Those were taken as ground truth per the phase's CI evidence.

## Warnings

### WR-01: PAT-validity gates hard-fail on any PR that cannot see repo secrets (fork / Dependabot)

**File:** `.github/workflows/ci.yml:68-76` (AUTH-01, `test` job) and `.github/workflows/ci.yml:1049-1057` (AUTH-02, `net48-smoke` job)
**Issue:** Both `test` and `net48-smoke` are required status checks (header comment,
`ci.yml:10-12`) and the workflow triggers on `pull_request: branches:[master]`. On a
**fork-originated PR** — and on a **Dependabot PR** if Dependabot is ever enabled —
`${{ secrets.DBFTOOLS_READ_PAT }}` resolves to empty, and both AUTH-01 (`ci.yml:73-76`) and
AUTH-02 (`ci.yml:1054-1057`) treat an empty PAT as a hard `exit 1`. Such a PR can then never turn
its required checks green and can never be merged, for a reason unrelated to the change under
review. This is a *different* failure than the PAT-*expiry* redness the D-19 comment accepts:
expiry is a real config problem the maintainer wants surfaced; a fork/Dependabot PR simply has no
access to the secret by GitHub's design, so the gate blocks it silently and permanently. (There is
no `.github/dependabot.yml` today, so the Dependabot path is latent; the fork path is live for any
collaborator PR raised from a fork.)
**Fix:** Guard the credential-dependent steps to contexts where the secret can exist — skip
(don't fail) on fork/Dependabot PRs, while still failing hard on same-repo pushes/PRs where an
empty secret is a genuine misconfiguration:
```yaml
- name: Verify the read PAT is actually valid (AUTH-01)
  if: >-
    github.actor != 'dependabot[bot]' &&
    (github.event_name != 'pull_request' ||
     github.event.pull_request.head.repo.full_name == github.repository)
```
Apply the same condition to AUTH-02. If Dependabot is intended, also register the PAT under
Dependabot secrets so its PRs can pass rather than be skipped.

### WR-02: PAT-validity `curl` calls have no timeout or retry — a network blip can hang or redden a required check

**File:** `.github/workflows/ci.yml:85` and `.github/workflows/ci.yml:105`
**Issue:** AUTH-01 issues `curl -s ...` against `nuget.pkg.github.com` twice (the real-token probe
at line 85 and the bogus-credential negative control at line 105) with no `--max-time` and no
`--retry`. Because `test` is a required check, two avoidable failure modes land on the merge gate:
(1) a hung TCP connection has no ceiling and can stall the step until the job/GitHub default
timeout, burning runner minutes; (2) a transient `429`/`5xx` from GitHub makes `REAL_CODE != 200`
and reddens the gate (line 89), and a transient non-`401` on the negative control reddens it too
(line 106). The design intentionally accepts PAT-expiry redness, but transient-network flakiness
on a required gate is a separate, fixable robustness gap.
**Fix:** Add a bounded timeout and a small retry budget to both invocations, e.g.
`curl -sS --max-time 20 --retry 3 --retry-connrefused ...`, so only a genuine, retried failure is
fatal. Leave the 200/`totalHits` and 401 assertions unchanged.

## Info

### IN-01: read PAT is passed on the `curl` command line via `-u`

**File:** `.github/workflows/ci.yml:85`
**Issue:** AUTH-01 authenticates with `curl -s -w '...' -u "jbailey2900:${DBFTOOLS_READ_PAT}" "$URL"`.
The token is expanded into a process argument, visible to anything that can read the process table
/ `/proc/<pid>/cmdline` for the request's lifetime. On single-tenant ephemeral GitHub-hosted
runners this is low risk, the token is correctly sourced from `env:` (not a `${{ }}` interpolation),
and it is never printed — the error branch prints only the search-response body. Argument-list
exposure is nonetheless avoidable.
**Fix:** Keep the credential off the argument list, e.g. `-H "Authorization: Bearer $DBFTOOLS_READ_PAT"`
supplied via `--config`/stdin, or a `--netrc-file`. Optional hardening only.

### IN-02: `GITHUB_TOKEN` is string-interpolated into the push command rather than passed via `env`

**File:** `.github/workflows/release.yml:103-107`
**Issue:** The `dotnet nuget push` step embeds `--api-key ${{ secrets.GITHUB_TOKEN }}` directly in
the `run:` script. This is the canonical documented pattern and GitHub masks the value in logs, so
there is no injection risk (the value is not attacker-controlled). For consistency with
AUTH-01/AUTH-02 — which route secrets through `env:` rather than template interpolation — and to
keep the token off the rendered command line, it could adopt the same convention.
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

**File:** `.github/workflows/ci.yml:140` (`FLOOR=77`) and `.github/workflows/ci.yml:888` (`$FLOOR = 71`)
**Issue:** `DbfToolsTests` multi-targets net48 + net10.0 from one source tree, yet the two
anti-false-green gates assert different floors (77 vs 71). A six-test gap implies six
framework-conditional tests (e.g. `#if NET`), which is legitimate — but neither comment states
*why* the counts differ. The net10 leg also runs `DbfTools.CI.slnf` while net48 runs
`DbfToolsTests.csproj` directly, which could equally explain the delta; the ambiguity is the point.
A future maintainer reconciling the two could "fix" the apparent mismatch by lowering 77 to 71
(silently un-covering six tests) or raising 71 to 77 (turning the net48 gate permanently red). The
surrounding WR-comment blocks are otherwise meticulous about justifying every constant; this is the
one that most needs a one-line rationale and lacks it.
**Fix:** Add a comment at one or both floors noting the intended delta and its cause (framework-gated
tests and/or the slnf-vs-csproj scope difference), so the two floors are understood to be
intentionally unequal.

### IN-04: the pushed release artifact is a different build than the one REPO-04 inspects

**File:** `.github/workflows/release.yml:68-69` vs `.github/workflows/ci.yml:598-825`
**Issue:** The 7-check REPO-04 package-correctness guard (nuspec metadata, zip layout, embedded-PDB
`/_/` determinism, `minver-cli` cross-check) runs in `net48-smoke` against a *solution* pack into
`artifacts/packguard`. The artifact actually pushed to the immutable feed is a *separate*, freshly
built project pack produced by the `publish` job (`dotnet pack DbfTools/DbfTools.csproj`, no
`--no-build`), validated only by the lighter pre-push assertion (1 `.nupkg`, 0 `.snupkg`, no
`0.0.0`). The split of detection (REPO-04, solution) from containment (release, project path) is
deliberate per the D-16 comments, and deterministic builds on the same tagged commit should make
the two byte-identical — but the thorough guard never inspects the exact bytes that ship. This is a
provenance nuance, not a defect; `ContinuousIntegrationBuild` determinism is what makes it safe.
Worth awareness if determinism ever regresses.
**Fix:** Optional — either pack once and have the `publish` job consume that same artifact, or add
the embedded-PDB/nuspec subset of the REPO-04 checks to the pre-push assertion so the exact shipped
bytes are validated rather than a determinism-equivalent sibling.

---

_Reviewed: 2026-07-15T18:30:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
